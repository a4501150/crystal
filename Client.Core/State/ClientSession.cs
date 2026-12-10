using Client.Core.Commands;
using Client.Core.Net;
using Client.Core.Services;

namespace Client.Core.State;

/// <summary>
/// Render-engine-agnostic game session: owns connection, world/player/catalog state and
/// drives the packet dispatcher. All engine-facing behavior is exposed through
/// <see cref="IClientSession"/>; UI layers and the auto-pilot hook in via the callbacks below.
/// </summary>
public sealed class ClientSession : IClientSession, IDisposable
{
    private const int MaxChatHistory = 300;
    private const int MaxRecentDamage = 64;

    private static readonly AutoPilotStatus IdleAutoPilot =
        new(AutoPilotState.Idle, string.Empty, null, null, null, 0, 0);

    private readonly List<ChatEntry> _chatHistory = new();
    private readonly List<DamagePopEvent> _recentDamage = new();
    private readonly PacketDispatcher _dispatcher;
    private bool _transportHooked;
    private bool _disposed;

    public ClientSession(
        IGameTransport transport,
        ILocalPathFinder pathFinder,
        IWorldNavigator navigator,
        ITargetSelector targets,
        ILocalizationService localization)
    {
        Transport = transport ?? throw new ArgumentNullException(nameof(transport));
        PathFinder = pathFinder ?? throw new ArgumentNullException(nameof(pathFinder));
        Navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
        Targets = targets ?? throw new ArgumentNullException(nameof(targets));
        Localization = localization ?? throw new ArgumentNullException(nameof(localization));

        Commands = new ClientCommands(Transport);
        _dispatcher = new PacketDispatcher(this);

        Stage = SessionStage.Disconnected;
        StatusMessage = string.Empty;
        AutoPilot = IdleAutoPilot;
    }

    // ---------------------------------------------------------------- state

    public SessionStage Stage { get; private set; }
    public long NowMs { get; private set; }
    public string StatusMessage { get; private set; }
    public IGameTransport Transport { get; }
    public WorldState World { get; } = new();
    public PlayerState Player { get; } = new();
    public CatalogState Catalog { get; } = new();

    public IReadOnlyList<ChatEntry> ChatHistory => _chatHistory;
    public IReadOnlyList<DamagePopEvent> RecentDamage => _recentDamage;

    public ITargetSelector Targets { get; }
    public ILocalizationService Localization { get; }
    public IWorldNavigator Navigator { get; }
    public ILocalPathFinder PathFinder { get; }

    public AutoPilotStatus AutoPilot { get; private set; }

    /// <summary>Send helpers shared with the dispatcher (kept in sync on LocalObjectId).</summary>
    public ClientCommands Commands { get; }

    // Auto-pilot wiring hooks (filled by a ClientSessionFactory once TaskAutoPilot exists).
    public Func<long, AutoPilotStatus>? AutoPilotTickCallback { get; set; }
    public Func<int, CorePoint, bool>? StartAutoPathCallback { get; set; }
    public Func<int, bool>? StartQuestAutoPilotCallback { get; set; }
    public Action? CancelAutoPilotCallback { get; set; }

    public event Action<SessionStage>? StageChanged;
    public event Action<ChatEntry>? ChatReceived;
    public event Action<DamagePopEvent>? DamageReceived;
    public event Action<string>? SystemNotice;
    public event Action? StateChanged;
    public event Action<int, string>? MapChanged;

    // ---------------------------------------------------------------- connection lifecycle

    public void Connect(string host, int port)
    {
        HookTransport();
        SetStatus($"Connecting to {host}:{port}...");
        SetStage(SessionStage.Connecting);
        Transport.Connect(host, port);
    }

    public void Disconnect(string reason = "client requested")
    {
        Transport.Disconnect(reason);
    }

    private void HookTransport()
    {
        if (_transportHooked) return;
        _transportHooked = true;
        Transport.Connected += OnTransportConnected;
        Transport.Disconnected += OnTransportDisconnected;
        Transport.Error += OnTransportError;
    }

    private void OnTransportConnected()
    {
        SetStatus(Localization.T("ui.login.connected", "Connected"));
        FireStateChanged();
    }

    private void OnTransportDisconnected(string reason)
    {
        SetStatus($"Disconnected: {reason}");
        SetStage(SessionStage.Disconnected);
    }

    private void OnTransportError(string message)
    {
        SetStatus($"Connection error: {message}");
        FireStateChanged();
    }

    private const int MoveStepDurationMs = 600; // matches server HumanObject.MoveDelay & 6x100ms animation frames
    private const int MoveAckTimeoutMs = 1500;

    private long _nextCombatAttackMs;
    private uint? _pendingNpcInteractId;
    private CorePoint? _pendingPickupLocation;
    private bool _awaitingMoveAck;
    private long _moveAckDeadlineMs;
    private long _moveBackoffUntilMs;
    private MirDirection? _queuedMoveDir;
    private bool _queuedMoveRun;
    private long _queuedMoveExpiresMs;

    public uint? EngagedTargetId { get; private set; }

    public bool IsLocalMoveBusy =>
        Player.Dead ||
        NowMs < _moveBackoffUntilMs ||
        (_awaitingMoveAck && NowMs < _moveAckDeadlineMs) ||
        (IsMovingAction(Player.CurrentAction) && NowMs < Player.ActionStartMs + Player.ActionDurationMs);

    private static bool IsMovingAction(MirAction action) =>
        action is MirAction.Walking or MirAction.Running
            or MirAction.MountWalking or MirAction.MountRunning
            or MirAction.DashL or MirAction.DashR or MirAction.DashAttack
            or MirAction.Pushed;

    public void TownRevive()
    {
        if (!Player.Dead) return;
        CancelAutoPilot();
        CancelCombat();
        ClearQueuedMove();
        Commands.SendTownRevive();
    }

    public void EngageTarget(uint objectId)
    {
        if (objectId == 0 || objectId == Player.ObjectId) return;
        CancelAutoPilot();
        _pendingNpcInteractId = null;
        _pendingPickupLocation = null;
        Targets.SelectTarget(World, Player, objectId, lockIn: Targets.IsLocked);
        EngagedTargetId = objectId;
        StepCombatChase(NowMs);
    }

    public void EngageNpc(uint npcObjectId)
    {
        if (npcObjectId == 0 || Player.Dead) return;
        CancelAutoPilot();
        EngagedTargetId = null;
        _pendingPickupLocation = null;

        if (!World.TryGetEntity(npcObjectId, out var npc) || npc == null)
        {
            InteractNpc(npcObjectId);
            return;
        }

        if (Player.Location.ChebyshevDistanceTo(npc.Location) <= 5)
        {
            _pendingNpcInteractId = null;
            InteractNpc(npcObjectId);
            return;
        }

        _pendingNpcInteractId = npcObjectId;
        StepPendingInteractions(NowMs);
    }

    public void EngageItem(CorePoint itemLocation)
    {
        if (Player.Dead) return;
        CancelAutoPilot();
        EngagedTargetId = null;
        _pendingNpcInteractId = null;

        if (Player.Location.ChebyshevDistanceTo(itemLocation) == 0)
        {
            _pendingPickupLocation = null;
            PickUp();
            return;
        }

        _pendingPickupLocation = itemLocation;
        StepPendingInteractions(NowMs);
    }

    public void CancelCombat()
    {
        EngagedTargetId = null;
        _pendingNpcInteractId = null;
        _pendingPickupLocation = null;
    }

    private void StepPendingInteractions(long nowMs)
    {
        if (Stage != SessionStage.InGame || Player.Dead)
        {
            _pendingNpcInteractId = null;
            _pendingPickupLocation = null;
            return;
        }

        if (_pendingNpcInteractId is uint npcId)
        {
            if (!World.TryGetEntity(npcId, out var npc) || npc == null || npc.Hidden)
            {
                _pendingNpcInteractId = null;
                return;
            }

            int dist = Player.Location.ChebyshevDistanceTo(npc.Location);
            if (dist <= 4)
            {
                _pendingNpcInteractId = null;
                InteractNpc(npcId);
                return;
            }
            if (dist > 28)
            {
                _pendingNpcInteractId = null;
                return;
            }

            if (!IsLocalMoveBusy)
                StepTowardPoint(npc.Location, allowRun: dist >= 3);
            return;
        }

        if (_pendingPickupLocation is CorePoint itemLoc)
        {
            int dist = Player.Location.ChebyshevDistanceTo(itemLoc);
            if (dist == 0)
            {
                _pendingPickupLocation = null;
                PickUp();
                return;
            }
            if (dist > 24)
            {
                _pendingPickupLocation = null;
                return;
            }

            if (!IsLocalMoveBusy)
                StepTowardPoint(itemLoc, allowRun: dist >= 3);
        }
    }

    private void StepTowardPoint(CorePoint target, bool allowRun)
    {
        MirDirection dir = DirectionToward(Player.Location, target);
        bool preferRun = allowRun && Player.HP >= 10;
        if (TryExecuteLocalStep(dir, preferRun, allowFallbackWalk: true))
            return;

        var path = PathFinder.FindPath(World.Grid, Player.Location, target, 256,
            (x, y) => !(x == target.X && y == target.Y) && World.IsCellBlockedByEntity(x, y, Player.ObjectId));
        if (path.Count > 0)
        {
            MirDirection detour = DirectionToward(Player.Location, path[0]);
            TryExecuteLocalStep(detour, run: false, allowFallbackWalk: true);
        }
        else
        {
            _pendingNpcInteractId = null;
            _pendingPickupLocation = null;
        }
    }

    private void StepCombatChase(long nowMs)
    {
        if (EngagedTargetId is not uint targetId || Stage != SessionStage.InGame || Player.Dead)
        {
            EngagedTargetId = null;
            return;
        }

        if (!World.TryGetEntity(targetId, out var target) || target == null || target.Dead || target.Hidden)
        {
            EngagedTargetId = null;
            return;
        }

        int dist = Player.Location.ChebyshevDistanceTo(target.Location);
        if (dist > 22)
        {
            EngagedTargetId = null;
            return;
        }

        MirDirection dir = DirectionToward(Player.Location, target.Location);
        if (dist <= 1)
        {
            // Match server AttackSpeed (1400 - ASpeed * 60 ms) so swings stay steady
            // and never stutter or trigger server cooldown rejections (抖动).
            int attackDelay = Math.Max(650, 1400 - Player.Stats[Stat.AttackSpeed] * 60);
            if (nowMs >= _nextCombatAttackMs && !IsLocalMoveBusy && Player.CurrentAction != MirAction.Attack1)
            {
                _nextCombatAttackMs = nowMs + attackDelay;
                Attack(dir);
            }
            else if (Player.Direction != dir && Player.CurrentAction != MirAction.Attack1 && !IsLocalMoveBusy)
            {
                Player.Direction = dir;
            }
            return;
        }

        if (IsLocalMoveBusy)
            return;

        bool preferRun = dist >= 3 && Player.HP >= 10;
        if (TryExecuteLocalStep(dir, preferRun, allowFallbackWalk: true))
            return;

        // Obstacle in the way — compute short A* detour around it (never treat the target's own tile as blocked!)
        var path = PathFinder.FindPath(World.Grid, Player.Location, target.Location, 256,
            (x, y) => !(x == target.Location.X && y == target.Location.Y) &&
                      World.IsCellBlockedByEntity(x, y, Player.ObjectId));
        if (path.Count > 0)
        {
            MirDirection detour = DirectionToward(Player.Location, path[0]);
            TryExecuteLocalStep(detour, run: false, allowFallbackWalk: true);
        }
        else
        {
            EngagedTargetId = null;
        }
    }

    private static MirDirection DirectionToward(CorePoint from, CorePoint to)
    {
        int dx = Math.Sign(to.X - from.X);
        int dy = Math.Sign(to.Y - from.Y);
        return (dx, dy) switch
        {
            (0, -1) => MirDirection.Up,
            (1, -1) => MirDirection.UpRight,
            (1, 0) => MirDirection.Right,
            (1, 1) => MirDirection.DownRight,
            (0, 1) => MirDirection.Down,
            (-1, 1) => MirDirection.DownLeft,
            (-1, 0) => MirDirection.Left,
            (-1, -1) => MirDirection.UpLeft,
            _ => MirDirection.Down,
        };
    }

    public void Tick(long nowMs)
    {
        NowMs = nowMs;
        Transport.DrainReceived(p => _dispatcher.Dispatch(p, nowMs), nowMs);
        AdvanceActionTimers(nowMs);
        Targets.Tick(World, Player);
        StepCombatChase(nowMs);
        StepPendingInteractions(nowMs);

        var tickCallback = AutoPilotTickCallback;
        if (tickCallback != null)
        {
            var status = tickCallback(nowMs);
            if (status != null)
                AutoPilot = status;
        }
    }

    private void AdvanceActionTimers(long nowMs)
    {
        if (_awaitingMoveAck && nowMs >= _moveAckDeadlineMs)
            _awaitingMoveAck = false;

        if (Player.CurrentAction != MirAction.Standing &&
            Player.CurrentAction != MirAction.Dead &&
            nowMs - Player.ActionStartMs >= Player.ActionDurationMs)
        {
            // Seamlessly chain a buffered step BEFORE resetting to Standing so held right-click
            // or mobile joystick strides never stutter for 1 frame between steps.
            if (!Player.Dead &&
                _queuedMoveDir is MirDirection qDir &&
                nowMs <= _queuedMoveExpiresMs &&
                nowMs >= _moveBackoffUntilMs &&
                !_awaitingMoveAck)
            {
                bool qRun = _queuedMoveRun;
                ClearQueuedMove();
                if (TryExecuteLocalStep(qDir, qRun, allowFallbackWalk: true))
                    goto AdvanceEntities;
            }

            bool holdCombatStance = !Player.Dead &&
                Player.CurrentAction == MirAction.Attack1 &&
                EngagedTargetId != null;
            Player.CurrentAction = Player.Dead
                ? MirAction.Dead
                : holdCombatStance ? MirAction.Stance : MirAction.Standing;
            Player.PreviousLocation = Player.Location;
            Player.ActionStartMs = nowMs;
            Player.ActionDurationMs = holdCombatStance ? 1000 : 500;
        }

    AdvanceEntities:
        foreach (var entity in World.Entities.Values)
        {
            if (entity.CurrentAction != MirAction.Standing &&
                entity.CurrentAction != MirAction.Dead &&
                nowMs - entity.ActionStartMs >= entity.ActionDurationMs)
            {
                entity.CurrentAction = entity.Dead ? MirAction.Dead : MirAction.Standing;
                entity.PreviousLocation = entity.Location;
                entity.ActionStartMs = nowMs;
            }
        }
    }

    // ---------------------------------------------------------------- account / character flow

    public void Login(string accountId, string password)
    {
        SetStatus($"Logging in as {accountId}...");
        Commands.SendLogin(accountId, password);
    }

    public void CreateAccount(string accountId, string password, string email, string userName, string secretQuestion, string secretAnswer)
    {
        SetStatus("Creating account...");
        Commands.SendNewAccount(accountId, password, email, userName, secretQuestion, secretAnswer);
    }

    public void CreateCharacter(string name, MirGender gender, MirClass mirClass)
    {
        SetStatus($"Creating character {name}...");
        Commands.SendNewCharacter(name, gender, mirClass);
    }

    public void DeleteCharacter(int characterIndex)
    {
        SetStatus("Deleting character...");
        Commands.SendDeleteCharacter(characterIndex);
    }

    public void StartGame(int characterIndex)
    {
        Player.ResetForCharacterEntry();
        World.ClearEntities();
        SetStatus("Entering game...");
        Commands.SendStartGame(characterIndex);
    }

    public void LogOut()
    {
        SetStatus("Logging out...");
        Commands.SendLogOut();
    }

    // ---------------------------------------------------------------- actions

    public void Turn(MirDirection dir)
    {
        if (Player.Dead) return;
        CancelAutoPilot();
        ClearQueuedMove();
        if (IsLocalMoveBusy) return;
        Player.Direction = dir;
        Player.PreviousLocation = Player.Location;
        Player.CurrentAction = MirAction.Standing;
        Player.ActionStartMs = NowMs;
        Commands.SendTurn(dir);
    }

    public void Walk(MirDirection dir)
    {
        if (Player.Dead) return;
        CancelAutoPilot();
        CancelCombat();
        RequestStep(dir, run: false);
    }

    public void Run(MirDirection dir)
    {
        if (Player.Dead) return;
        CancelAutoPilot();
        CancelCombat();
        RequestStep(dir, run: true);
    }

    internal void ExecuteAutoPilotStep(MirDirection dir, bool run)
    {
        if (Player.Dead || IsLocalMoveBusy) return;
        TryExecuteLocalStep(dir, run, allowFallbackWalk: true);
    }

    private void RequestStep(MirDirection dir, bool run)
    {
        if (NowMs < _moveBackoffUntilMs) return;

        if (IsLocalMoveBusy)
        {
            // Buffer the next step when the current stride is past halfway so continuous
            // right-click/joystick movement flows seamlessly without snapping.
            long remaining = (Player.ActionStartMs + Player.ActionDurationMs) - NowMs;
            if (remaining <= 260)
            {
                _queuedMoveDir = dir;
                _queuedMoveRun = run;
                _queuedMoveExpiresMs = NowMs + 320;
            }
            return;
        }

        ClearQueuedMove();
        if (!TryExecuteLocalStep(dir, run, allowFallbackWalk: true))
        {
            // Blocked tile: turn toward it without optimistically teleporting into the wall
            if (Player.Direction != dir)
            {
                Player.Direction = dir;
                Player.PreviousLocation = Player.Location;
                Player.CurrentAction = MirAction.Standing;
                Player.ActionStartMs = NowMs;
                Commands.SendTurn(dir);
            }
        }
    }

    private bool TryExecuteLocalStep(MirDirection dir, bool run, bool allowFallbackWalk)
    {
        CorePoint step1 = OffsetByDirection(Player.Location, dir, 1);
        bool step1Open = World.Grid.IsWalkable(step1.X, step1.Y) &&
                         !World.IsCellBlockedByEntity(step1.X, step1.Y, Player.ObjectId);
        if (!step1Open)
            return false;

        if (run)
        {
            CorePoint step2 = OffsetByDirection(Player.Location, dir, 2);
            bool step2Open = World.Grid.IsWalkable(step2.X, step2.Y) &&
                             !World.IsCellBlockedByEntity(step2.X, step2.Y, Player.ObjectId);
            if (step2Open)
            {
                BeginLocalStep(dir, 2, MirAction.Running, MoveStepDurationMs);
                Commands.SendRun(dir);
                return true;
            }

            if (!allowFallbackWalk)
                return false;
        }

        BeginLocalStep(dir, 1, MirAction.Walking, MoveStepDurationMs);
        Commands.SendWalk(dir);
        return true;
    }

    internal void OnServerUserLocation(CorePoint next, MirDirection dir, long nowMs)
    {
        bool wasAwaiting = _awaitingMoveAck;
        _awaitingMoveAck = false;

        int dist = Player.Location.ChebyshevDistanceTo(next);
        if (wasAwaiting)
        {
            if (dist == 0)
            {
                // Server confirmed our predicted destination — keep the smooth ongoing glide untouched.
                Player.Direction = dir;
                return;
            }

            // Server rejected or redirected our step: snap cleanly to the authoritative cell
            // without walking backwards, and pause briefly so we don't spam blocked moves.
            ClearQueuedMove();
            Player.PreviousLocation = next;
            Player.Location = next;
            Player.Direction = dir;
            Player.CurrentAction = Player.Dead ? MirAction.Dead : MirAction.Standing;
            Player.ActionStartMs = nowMs;
            _moveBackoffUntilMs = nowMs + 220;
            FireStateChanged();
            return;
        }

        // Unsolicited server movement (knockback, push, script move, or headless step)
        if (dist == 1 || dist == 2)
        {
            Player.PreviousLocation = Player.Location;
            Player.Location = next;
            Player.Direction = dir;
            Player.CurrentAction = dist == 2 ? MirAction.Running : MirAction.Walking;
            Player.ActionStartMs = nowMs;
            Player.ActionDurationMs = MoveStepDurationMs;
        }
        else if (dist > 2)
        {
            ClearQueuedMove();
            Player.PreviousLocation = next;
            Player.Location = next;
            Player.Direction = dir;
            Player.CurrentAction = Player.Dead ? MirAction.Dead : MirAction.Standing;
            Player.ActionStartMs = nowMs;
        }
        else
        {
            Player.Direction = dir;
        }
        FireStateChanged();
    }

    private void ClearQueuedMove()
    {
        _queuedMoveDir = null;
        _queuedMoveExpiresMs = 0;
    }

    public void Attack(MirDirection dir, Spell spell = Spell.None)
    {
        if (Player.Dead) return;
        ClearQueuedMove();
        Player.Direction = dir;
        Player.PreviousLocation = Player.Location;
        Player.CurrentAction = MirAction.Attack1;
        Player.ActionStartMs = NowMs;
        Player.ActionDurationMs = 600; // exact 6 x 100ms Player.Attack1 frames
        Commands.SendAttack(dir, spell);
    }

    public void CastSpell(Spell spell, MirDirection dir, CorePoint targetLocation, uint targetObjectId, bool lockTarget = false)
    {
        if (Player.Dead) return;
        ClearQueuedMove();
        Player.Direction = dir;
        Player.PreviousLocation = Player.Location;
        Player.CurrentAction = MirAction.Spell;
        Player.ActionStartMs = NowMs;
        Player.ActionDurationMs = 600;
        Commands.SendMagic(spell, dir, targetLocation, targetObjectId, lockTarget);
    }

    internal void BeginLocalStep(MirDirection dir, int steps, MirAction action, int durationMs)
    {
        Player.Direction = dir;
        CorePoint target = OffsetByDirection(Player.Location, dir, steps);
        if (World.Grid.IsWalkable(target.X, target.Y))
        {
            Player.PreviousLocation = Player.Location;
            Player.Location = target;
            Player.CurrentAction = action;
            Player.ActionStartMs = NowMs;
            Player.ActionDurationMs = durationMs;
            _awaitingMoveAck = true;
            _moveAckDeadlineMs = NowMs + MoveAckTimeoutMs;
        }
    }

    private static CorePoint OffsetByDirection(CorePoint origin, MirDirection dir, int steps) => dir switch
    {
        MirDirection.Up => new CorePoint(origin.X, origin.Y - steps),
        MirDirection.UpRight => new CorePoint(origin.X + steps, origin.Y - steps),
        MirDirection.Right => new CorePoint(origin.X + steps, origin.Y),
        MirDirection.DownRight => new CorePoint(origin.X + steps, origin.Y + steps),
        MirDirection.Down => new CorePoint(origin.X, origin.Y + steps),
        MirDirection.DownLeft => new CorePoint(origin.X - steps, origin.Y + steps),
        MirDirection.Left => new CorePoint(origin.X - steps, origin.Y),
        MirDirection.UpLeft => new CorePoint(origin.X - steps, origin.Y - steps),
        _ => origin,
    };

    public void PickUp() => Commands.SendPickUp();

    public void SendChat(string message) => Commands.SendChat(message);

    public void ChangeAttackMode(AttackMode mode)
    {
        Commands.SendChangeAMode(mode);
    }

    public void CycleAttackMode()
    {
        var next = (AttackMode)(((int)Player.AttackMode + 1) % ((int)AttackMode.All + 1));
        ChangeAttackMode(next);
    }

    public void MoveItem(MirGridType grid, int from, int to) => Commands.SendMoveItem(grid, from, to);

    public void EquipItem(MirGridType grid, ulong uniqueId, int to) => Commands.SendEquipItem(grid, uniqueId, to);

    public void UseItem(ulong uniqueId)
    {
        var item = Player.FindItemByUniqueId(uniqueId, out var foundGrid, out _);
        var grid = item != null ? foundGrid : MirGridType.Inventory;
        Commands.SendUseItem(uniqueId, grid);
    }

    public void DropItem(ulong uniqueId, ushort count) => Commands.SendDropItem(uniqueId, count);

    public void InteractNpc(uint npcObjectId)
    {
        Player.NpcDialog.NpcObjectId = npcObjectId;
        Commands.SendClickNpc(npcObjectId);
    }

    public void CallNpc(uint npcObjectId, string key)
    {
        Player.NpcDialog.NpcObjectId = npcObjectId;
        Commands.SendCallNpc(npcObjectId, key);
    }

    public void BuyNpcItem(ulong uniqueId, ushort count = 1)
    {
        var panel = Player.NpcDialog.Open ? Player.NpcDialog.ActivePanel : PanelType.Buy;
        Commands.SendBuyItem(uniqueId, count, panel);
    }

    public void SetLanguage(string language)
    {
        Commands.SendSetLanguage(language);
        Localization.SetLanguage(language, notifyServer: false);
        FireStateChanged();
    }

    public bool StartAutoPath(int targetMapIndex, CorePoint destination)
    {
        var callback = StartAutoPathCallback;
        if (callback == null)
        {
            Notify("Auto-path is not available.");
            return false;
        }

        bool started = callback(targetMapIndex, destination);
        if (started)
        {
            AutoPilot = new AutoPilotStatus(
                AutoPilotState.NavigatingMap,
                $"Routing to map {targetMapIndex}",
                targetMapIndex,
                destination,
                null,
                0,
                0);
            FireStateChanged();
        }
        return started;
    }

    public bool StartQuestAutoPilot(int questIndex)
    {
        var callback = StartQuestAutoPilotCallback;
        if (callback == null)
        {
            Notify("Quest auto-pilot is not available.");
            return false;
        }

        bool started = callback(questIndex);
        if (started)
        {
            AutoPilot = new AutoPilotStatus(
                AutoPilotState.InteractingNpc,
                $"Quest auto-pilot for quest {questIndex}",
                null,
                null,
                questIndex,
                0,
                0);
            FireStateChanged();
        }
        return started;
    }

    public void CancelAutoPilot()
    {
        if (AutoPilot.State == AutoPilotState.Idle) return;
        CancelAutoPilotCallback?.Invoke();
        AutoPilot = IdleAutoPilot;
        FireStateChanged();
    }

    // ---------------------------------------------------------------- internal events (used by PacketDispatcher)

    internal void SetStage(SessionStage stage)
    {
        if (Stage == stage) return;
        Stage = stage;
        StageChanged?.Invoke(stage);
        FireStateChanged();
    }

    internal void SetStatus(string message)
    {
        if (string.Equals(StatusMessage, message, StringComparison.Ordinal)) return;
        StatusMessage = message;
        FireStateChanged();
    }

    internal void Notify(string message)
    {
        SystemNotice?.Invoke(message);
    }

    internal void AddChat(ChatEntry entry)
    {
        _chatHistory.Add(entry);
        if (_chatHistory.Count > MaxChatHistory)
            _chatHistory.RemoveAt(0);
        ChatReceived?.Invoke(entry);
    }

    internal void AddDamage(DamagePopEvent entry)
    {
        _recentDamage.Add(entry);
        if (_recentDamage.Count > MaxRecentDamage)
            _recentDamage.RemoveAt(0);
        DamageReceived?.Invoke(entry);
    }

    internal void FireStateChanged() => StateChanged?.Invoke();

    internal void FireMapChanged(int mapIndex, string title) => MapChanged?.Invoke(mapIndex, title);

    // ---------------------------------------------------------------- dispose

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_transportHooked)
        {
            Transport.Connected -= OnTransportConnected;
            Transport.Disconnected -= OnTransportDisconnected;
            Transport.Error -= OnTransportError;
        }

        Transport.Dispose();
    }
}
