using Client.MirControls;
using Client.MirGraphics;
using Client.MirObjects;
using Font = System.Drawing.Font;

using Client.MirUi;
namespace Client.MirScenes.Dialogs
{
    public enum TargetTabKind
    {
        Monsters,
        Players,
    }

    public sealed class TargetEntrySnapshot
    {
        public uint ObjectId;
        public string Name;
        public int Distance;
        public byte PercentHealth;
        public bool IsMonster;
        public bool IsBoss;
        public bool IsHostilePlayer;
    }

    /// <summary>
    /// Compact Obsidian &amp; Smoked-Gold target selector docked cleanly under the minimap:
    /// tabbed Monsters / Players live lists, Lock-In Mode (synced with <see cref="CMain.SpellTargetLock"/>
    /// and a crisp ground corner-bracket reticle), collapsible body, and live EN/ZH language toggle.
    /// </summary>
    public sealed class TargetSelectorDialog : MirControl
    {
        private const int PanelWidth = 176;
        private const int HeaderHeight = 24;
        private const int TabBarHeight = 24;
        private const int RowHeight = 24;
        private const int MaxRows = 6;
        private const int FooterHeight = 28;
        private const int ExpandedHeight = HeaderHeight + TabBarHeight + (RowHeight * MaxRows) + FooterHeight + 8;

        private readonly MirLabel _titleLabel;
        private readonly MirLabel _langButton;
        private readonly MirLabel _collapseButton;
        private readonly MirLabel _monsterTab;
        private readonly MirLabel _playerTab;
        private readonly MirLabel _emptyLabel;
        private readonly MirLabel _lockButton;
        private readonly MirLabel _atkButton;

        /// <summary>自动攻击 auto-attack mode: auto-attack nearby monsters nearest-first until cancelled.</summary>
        public bool AutoAttackActive { get; private set; }
        private uint _atkTargetId;
        private long _nextAtkCheck;
        private long _nextAtkRepath;
        private uint _atkSkipId;
        private long _atkSkipUntil;
        private int _atkPathFails;
        private bool _atkReviveWait;
        private bool _atkLowHP;
        private int _atkHomeMap;
        private Point _atkHomeLoc;
        private readonly RowSlot[] _rows = new RowSlot[MaxRows];

        private readonly List<TargetEntrySnapshot> _monsters = new List<TargetEntrySnapshot>();
        private readonly List<TargetEntrySnapshot> _players = new List<TargetEntrySnapshot>();

        private long _nextRefreshTime;
        private bool _collapsed;
        private int _hoveredRow = -1;
        private uint _lastClickedRowId;
        private long _lastClickedRowTime;

        public TargetTabKind ActiveTab { get; private set; } = TargetTabKind.Monsters;
        public uint SelectedTargetId { get; private set; }
        public uint LockedTargetId { get; private set; }
        public bool IsLocked => LockedTargetId != 0;

        public IReadOnlyList<TargetEntrySnapshot> Monsters => _monsters;
        public IReadOnlyList<TargetEntrySnapshot> Players => _players;

        private sealed class RowSlot
        {
            public MirControl HitBox;
            public MirLabel NameLabel;
            public MirLabel DistLabel;
            public TargetEntrySnapshot Bound;
        }

        public TargetSelectorDialog()
        {
            Size = new Size(PanelWidth, ExpandedHeight);
            Location = new Point(Settings.ScreenWidth - PanelWidth - 4, Settings.ScreenHeight - ExpandedHeight - 140);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            Movable = true;
            Sort = true;

            _titleLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(8, 3),
                Size = new Size(92, 18),
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(236, 204, 126),
                BackColour = Color.Transparent,
                OutLine = true,
                NotControl = true,
            };

            _langButton = new MirLabel
            {
                Parent = this,
                Location = new Point(PanelWidth - 62, 3),
                Size = new Size(34, 18),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(245, 224, 172),
                BackColour = Color.Transparent,
                OutLine = true,
            };
            _langButton.Click += (o, e) =>
            {
                string next = IsChinese() ? "English" : "Chinese";
                GameScene.Scene?.SwitchLanguage(next);
            };
            _langButton.MouseEnter += (o, e) => _langButton.ForeColour = Color.White;
            _langButton.MouseLeave += (o, e) => _langButton.ForeColour = Color.FromArgb(245, 224, 172);

            _collapseButton = new MirLabel
            {
                Parent = this,
                Location = new Point(PanelWidth - 24, 3),
                Size = new Size(20, 18),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                ForeColour = Color.FromArgb(215, 198, 156),
                BackColour = Color.Transparent,
                OutLine = true,
                Text = "−",
            };
            _collapseButton.Click += (o, e) => SetCollapsed(!_collapsed);

            int tabW = (PanelWidth - 12) / 2;
            _monsterTab = new MirLabel
            {
                Parent = this,
                Location = new Point(4, HeaderHeight + 2),
                Size = new Size(tabW, 20),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = Color.White,
                BackColour = Color.Transparent,
                OutLine = true,
            };
            _monsterTab.Click += (o, e) => SetActiveTab(TargetTabKind.Monsters);

            _playerTab = new MirLabel
            {
                Parent = this,
                Location = new Point(8 + tabW, HeaderHeight + 2),
                Size = new Size(tabW, 20),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = Color.FromArgb(182, 186, 198),
                BackColour = Color.Transparent,
                OutLine = true,
            };
            _playerTab.Click += (o, e) => SetActiveTab(TargetTabKind.Players);

            int listTop = HeaderHeight + TabBarHeight + 2;
            for (int i = 0; i < MaxRows; i++)
            {
                int rowIndex = i;
                var hit = new MirControl
                {
                    Parent = this,
                    Location = new Point(4, listTop + i * RowHeight),
                    Size = new Size(PanelWidth - 8, RowHeight - 2),
                    BackColour = Color.Transparent,
                    DrawControlTexture = false,
                    Visible = false,
                };
                hit.Click += (o, e) => OnRowClicked(rowIndex);
                hit.MouseEnter += (o, e) => _hoveredRow = rowIndex;
                hit.MouseLeave += (o, e) => { if (_hoveredRow == rowIndex) _hoveredRow = -1; };

                var nameLbl = new MirLabel
                {
                    Parent = hit,
                    Location = new Point(12, 1),
                    Size = new Size(PanelWidth - 54, 17),
                    DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                    Font = new Font(Settings.FontName, 8F),
                    ForeColour = Color.White,
                    BackColour = Color.Transparent,
                    OutLine = true,
                    NotControl = true,
                };

                var distLbl = new MirLabel
                {
                    Parent = hit,
                    Location = new Point(PanelWidth - 44, 1),
                    Size = new Size(34, 17),
                    DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Right,
                    Font = new Font(Settings.FontName, 7.5F),
                    ForeColour = Color.FromArgb(196, 198, 206),
                    BackColour = Color.Transparent,
                    OutLine = true,
                    NotControl = true,
                };

                _rows[i] = new RowSlot { HitBox = hit, NameLabel = nameLbl, DistLabel = distLbl };
            }

            _emptyLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(8, listTop + 48),
                Size = new Size(PanelWidth - 16, 22),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(148, 152, 164),
                BackColour = Color.Transparent,
                OutLine = true,
                NotControl = true,
            };

            int footerY = listTop + MaxRows * RowHeight + 3;
            int halfW = (PanelWidth - 16) / 2;
            _lockButton = new MirLabel
            {
                Parent = this,
                Location = new Point(6, footerY),
                Size = new Size(halfW, FooterHeight - 5),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(245, 222, 162),
                BackColour = Color.Transparent,
                OutLine = true,
            };
            _lockButton.Click += (o, e) => ToggleLock();

            _atkButton = new MirLabel
            {
                Parent = this,
                Location = new Point(6 + halfW + 4, footerY),
                Size = new Size(halfW, FooterHeight - 5),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(232, 206, 146),
                BackColour = Color.Transparent,
                OutLine = true,
            };
            _atkButton.Click += (o, e) => ToggleAutoAttack();

            RefreshLocalizedChrome();
        }

        private static bool IsChinese() =>
            string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);

        public void SetCollapsed(bool collapsed)
        {
            _collapsed = collapsed;
            Size = new Size(PanelWidth, _collapsed ? HeaderHeight : ExpandedHeight);
            _collapseButton.Text = _collapsed ? "+" : "−";
            _monsterTab.Visible = !_collapsed;
            _playerTab.Visible = !_collapsed;
            _lockButton.Visible = !_collapsed;
            _atkButton.Visible = !_collapsed;
            if (_collapsed)
            {
                _emptyLabel.Visible = false;
                for (int i = 0; i < MaxRows; i++)
                    _rows[i].HitBox.Visible = false;
            }
            else
            {
                ForceRefresh();
            }
        }

        public void SetActiveTab(TargetTabKind tab)
        {
            if (ActiveTab == tab) return;
            ActiveTab = tab;
            ForceRefresh();
        }

        /// <summary>
        /// Panel selection only: marks the row as the current selection without
        /// engaging or attacking it (per the new target model).
        /// </summary>
        public void SelectTarget(uint objectId)
        {
            if (objectId == 0 || !MapControl.Objects.TryGetValue(objectId, out MapObject ob) || ob.Dead)
                return;

            SelectedTargetId = objectId;
            ForceRefresh();
        }

        /// <summary>
        /// Engages a target as the current attack target (sets MapObject.TargetObjectID
        /// so CheckInput auto-attacks it in range) without pinning it. Used by
        /// double-click and by 自动攻击 mode.
        /// </summary>
        public void EngageTarget(uint objectId)
        {
            if (objectId == 0 || !MapControl.Objects.TryGetValue(objectId, out MapObject ob) || ob.Dead)
                return;

            SelectedTargetId = objectId;
            MapObject.TargetObjectID = objectId;
            if (ob is MonsterObject mob && mob.AI != 6)
                MapObject.MagicObjectID = objectId;
            ForceRefresh();
        }

        public void LockTarget(uint objectId)
        {
            if (objectId == 0 || !MapControl.Objects.TryGetValue(objectId, out MapObject ob) || ob.Dead)
                return;

            SelectedTargetId = objectId;
            LockedTargetId = objectId;
            MapObject.TargetObjectID = objectId;
            MapObject.MagicObjectID = objectId;
            CMain.SpellTargetLock = true;
            ForceRefresh();
        }

        public void ClearLock()
        {
            LockedTargetId = 0;
            CMain.SpellTargetLock = false;
            ForceRefresh();
        }

        public void ToggleLock()
        {
            if (LockedTargetId != 0)
            {
                ClearLock();
                return;
            }

            // Prefer current selected target, then MapObject.TargetObject, then closest target in active tab.
            uint candidate = SelectedTargetId;
            if (candidate == 0 || !IsTargetValid(candidate))
                candidate = MapObject.TargetObjectID;

            if (candidate == 0 || !IsTargetValid(candidate))
            {
                var list = ActiveTab == TargetTabKind.Monsters ? _monsters : _players;
                if (list.Count > 0)
                    candidate = list[0].ObjectId;
                else
                {
                    var other = ActiveTab == TargetTabKind.Monsters ? _players : _monsters;
                    if (other.Count > 0)
                        candidate = other[0].ObjectId;
                }
            }

            if (candidate != 0 && IsTargetValid(candidate))
            {
                LockTarget(candidate);
            }
            else
            {
                GameScene.Scene?.ChatDialog?.ReceiveChat(
                    IsChinese() ? "附近没有可锁定的目标。" : "No valid nearby target to lock.",
                    ChatType.System);
            }
        }

        public void RefreshLocalizedChrome()
        {
            bool zh = IsChinese();
            _titleLabel.Text = zh ? "附近目标" : "Targets";
            _langButton.Text = zh ? "EN" : "中文";
            _monsterTab.Text = zh ? $"怪物({_monsters.Count})" : $"Mobs({_monsters.Count})";
            _playerTab.Text = zh ? $"玩家({_players.Count})" : $"Plyr({_players.Count})";
            _emptyLabel.Text = ActiveTab == TargetTabKind.Monsters
                ? (zh ? "附近无怪物" : "No nearby mobs")
                : (zh ? "附近无玩家" : "No nearby players");
            UpdateLockButtonText();
            UpdateAutoAttackButtonText();
        }

        public void ForceRefresh()
        {
            _nextRefreshTime = 0;
            Tick();
        }

        public void Tick()
        {
            // 自动攻击 auto-attack mode drives targeting/walking before anything else.
            TickAutoAttack();

            // Enforce active Lock-In Mode every tick so targeting never slips during
            // combat. Low-HP disengage wins over the pin: no re-forcing while low.
            if (LockedTargetId != 0)
            {
                if (!IsTargetValid(LockedTargetId))
                {
                    LockedTargetId = 0;
                    CMain.SpellTargetLock = false;
                    UpdateLockButtonText();
                }
                else if (!_atkLowHP)
                {
                    if (MapObject.TargetObjectID != LockedTargetId)
                        MapObject.TargetObjectID = LockedTargetId;
                    if (MapObject.MagicObjectID != LockedTargetId)
                        MapObject.MagicObjectID = LockedTargetId;
                    CMain.SpellTargetLock = true;
                }
            }

            if (CMain.Time < _nextRefreshTime)
                return;
            _nextRefreshTime = CMain.Time + 200;

            RebuildTargetLists();
            RefreshRows();
            RefreshLocalizedChrome();
        }

        private static bool IsTargetValid(uint objectId)
        {
            var user = MapObject.User;
            if (user == null || objectId == 0 || objectId == user.ObjectID)
                return false;

            if (!MapControl.Objects.TryGetValue(objectId, out MapObject ob) || ob == null || ob.Dead)
                return false;

            if (ob.Race != ObjectType.Monster && ob.Race != ObjectType.Player && ob.Race != ObjectType.Hero)
                return false;

            return Functions.MaxDistance(user.CurrentLocation, ob.CurrentLocation) <= 22;
        }

        private void RebuildTargetLists()
        {
            _monsters.Clear();
            _players.Clear();

            var user = MapObject.User;
            if (user == null) return;

            var amode = GameScene.Scene?.AMode ?? AttackMode.Peace;

            foreach (var ob in MapControl.Objects.Values)
            {
                if (ob == null || ob.Dead || ob.ObjectID == user.ObjectID)
                    continue;

                int dist = Functions.MaxDistance(user.CurrentLocation, ob.CurrentLocation);
                if (dist > 20)
                    continue;

                if (ob is MonsterObject mob)
                {
                    // Skip friendly pets ("Name(Owner)") and friendly town guards/non-combat props.
                    if (!string.IsNullOrEmpty(mob.Name) && mob.Name.EndsWith(")", StringComparison.Ordinal))
                        continue;
                    if (IsFriendlyGuardOrProp(mob))
                        continue;

                    bool isBoss = mob.AI >= 20 && mob.AI != 57 && mob.AI != 58 && mob.AI != 64 && mob.AI != 65 && mob.AI != 66 && mob.AI != 113;
                    _monsters.Add(new TargetEntrySnapshot
                    {
                        ObjectId = mob.ObjectID,
                        Name = string.IsNullOrEmpty(mob.Name) ? $"Mob#{mob.ObjectID}" : mob.Name,
                        Distance = dist,
                        PercentHealth = mob.PercentHealth > 0 ? mob.PercentHealth : (byte)100,
                        IsMonster = true,
                        IsBoss = isBoss,
                    });
                }
                else if (ob is PlayerObject player)
                {
                    bool hostile = amode == AttackMode.All || amode == AttackMode.RedBrown;
                    _players.Add(new TargetEntrySnapshot
                    {
                        ObjectId = player.ObjectID,
                        Name = string.IsNullOrEmpty(player.Name) ? $"Player#{player.ObjectID}" : player.Name,
                        Distance = dist,
                        PercentHealth = player.PercentHealth > 0 ? player.PercentHealth : (byte)100,
                        IsMonster = false,
                        IsHostilePlayer = hostile,
                    });
                }
            }

            _monsters.Sort((a, b) =>
            {
                int bossCmp = b.IsBoss.CompareTo(a.IsBoss);
                if (bossCmp != 0) return bossCmp;
                int distCmp = a.Distance.CompareTo(b.Distance);
                return distCmp != 0 ? distCmp : a.ObjectId.CompareTo(b.ObjectId);
            });

            _players.Sort((a, b) =>
            {
                int distCmp = a.Distance.CompareTo(b.Distance);
                return distCmp != 0 ? distCmp : a.ObjectId.CompareTo(b.ObjectId);
            });

            if (SelectedTargetId != 0 && !IsTargetValid(SelectedTargetId))
                SelectedTargetId = 0;
            if (SelectedTargetId == 0 && MapObject.TargetObjectID != 0 && IsTargetValid(MapObject.TargetObjectID))
                SelectedTargetId = MapObject.TargetObjectID;
        }

        private void RefreshRows()
        {
            if (_collapsed) return;

            var activeList = ActiveTab == TargetTabKind.Monsters ? _monsters : _players;
            _emptyLabel.Visible = activeList.Count == 0;

            for (int i = 0; i < MaxRows; i++)
            {
                RowSlot slot = _rows[i];
                if (i < activeList.Count)
                {
                    TargetEntrySnapshot item = activeList[i];
                    slot.Bound = item;
                    slot.HitBox.Visible = true;

                    bool isLocked = item.ObjectId == LockedTargetId;
                    string prefix = item.IsBoss ? "◆ " : string.Empty;
                    string displayName = isLocked
                        ? $">>{prefix}{TruncateName(item.Name, 8)}<<"
                        : prefix + TruncateName(item.Name, 9);
                    if (slot.NameLabel.Text != displayName)
                        slot.NameLabel.Text = displayName;

                    slot.NameLabel.ForeColour = isLocked
                        ? Color.FromArgb(255, 224, 112)
                        : item.IsBoss ? Color.FromArgb(255, 148, 92) : Color.FromArgb(236, 236, 240);

                    string distText = $"{item.Distance}m";
                    if (slot.DistLabel.Text != distText)
                        slot.DistLabel.Text = distText;
                }
                else
                {
                    slot.Bound = null;
                    slot.HitBox.Visible = false;
                }
            }

            _monsterTab.ForeColour = ActiveTab == TargetTabKind.Monsters
                ? Color.FromArgb(255, 226, 148)
                : Color.FromArgb(164, 168, 180);
            _playerTab.ForeColour = ActiveTab == TargetTabKind.Players
                ? Color.FromArgb(255, 226, 148)
                : Color.FromArgb(164, 168, 180);
        }

        private void UpdateLockButtonText()
        {
            bool zh = IsChinese();
            if (LockedTargetId != 0)
            {
                _lockButton.Text = zh ? "★ 已锁定 (解除)" : "★ LOCKED (Clear)";
                _lockButton.ForeColour = Color.FromArgb(255, 236, 162);
            }
            else
            {
                _lockButton.Text = zh ? "锁定当前目标" : "Lock Target";
                _lockButton.ForeColour = Color.FromArgb(232, 206, 146);
            }
        }

        private void UpdateAutoAttackButtonText()
        {
            bool zh = IsChinese();
            if (AutoAttackActive)
            {
                _atkButton.Text = zh ? "攻击中 (停止)" : "Auto (Stop)";
                _atkButton.ForeColour = Color.FromArgb(255, 120, 96);
            }
            else
            {
                _atkButton.Text = zh ? "自动攻击" : "Auto-Atk";
                _atkButton.ForeColour = Color.FromArgb(232, 206, 146);
            }
        }

        /// <summary>
        /// 自动攻击 auto-hunt: keeps <see cref="MapObject.TargetObjectID"/> on the nearest
        /// live monster (GameScene's input loop auto-attacks any valid monster target
        /// in range), walks into attack range, and re-picks the next-nearest the
        /// moment it dies. Runs until the user presses the button again or dies.
        /// </summary>
        private void ToggleAutoAttack()
        {
            if (AutoAttackActive)
                StopAutoAttack(true);
            else
                StartAutoAttack();
        }

        private void StartAutoAttack()
        {
            var scene = GameScene.Scene;
            if (scene?.MapControl == null || MapObject.User == null || MapObject.User.Dead)
                return;

            scene.AutoPilot?.Cancel();
            AutoAttackActive = true;
            _atkTargetId = 0;
            _nextAtkCheck = 0;
            _nextAtkRepath = 0;
            _atkSkipId = 0;
            _atkSkipUntil = 0;
            _atkPathFails = 0;
            _atkReviveWait = false;
            _atkHomeMap = scene.MapControl.Index;
            _atkHomeLoc = new Point(MapObject.User.CurrentLocation.X, MapObject.User.CurrentLocation.Y);
            UpdateAutoAttackButtonText();
            ForceRefresh();
            scene.ChatDialog?.ReceiveChat(
                IsChinese() ? "自动攻击已开启（再次点击停止）。" : "Auto-attack ON (press again to stop).",
                ChatType.Hint);
        }

        public void StopAutoAttack(bool notify = false)
        {
            if (!AutoAttackActive) return;

            AutoAttackActive = false;
            _atkTargetId = 0;
            MapObject.TargetObjectID = 0;
            MapObject.MagicObjectID = 0;
            // A user lock pin (锁定) is independent and survives mode changes.

            var map = GameScene.Scene?.MapControl;
            if (map != null && map.AutoPath)
            {
                map.AutoPath = false;
                map.CurrentPath = null;
            }

            UpdateAutoAttackButtonText();
            ForceRefresh();

            if (notify)
                GameScene.Scene?.ChatDialog?.ReceiveChat(
                    IsChinese() ? "自动攻击已关闭。" : "Auto-attack OFF.",
                    ChatType.Hint);
        }

        private void TickAutoAttack()
        {
            if (!AutoAttackActive) return;

            var scene = GameScene.Scene;
            var map = scene?.MapControl;
            var user = MapObject.User;
            if (map == null || user == null)
            {
                StopAutoAttack();
                return;
            }

            // Dead: auto-revive (GameScene sends TownRevive) keeps the mode on;
            // wait it out, then drift back to the hunt area below.
            if (user.Dead)
            {
                _atkReviveWait = true;
                return;
            }
            _atkReviveWait = false;

            // Low-HP disengage with hysteresis: stop attacking below 30%, resume at 60%.
            int hpPct = user.HP * 100 / Math.Max(1, user.Stats[Stat.HP]);
            if (!_atkLowHP && hpPct < 30) _atkLowHP = true;
            else if (_atkLowHP && hpPct >= 60) _atkLowHP = false;

            if (CMain.Time < _nextAtkCheck)
                return;
            _nextAtkCheck = CMain.Time + 250;

            if (_atkLowHP)
            {
                // Disengage: stop attacking and recover; walk back toward the hunt
                // area start when it is safe to move. The lock pin survives.
                if (_atkTargetId != 0)
                {
                    _atkTargetId = 0;
                    MapObject.TargetObjectID = 0;
                    MapObject.MagicObjectID = 0;
                }
                if (TryWalkAttackHome(map, user))
                    return;
                if (map.AutoPath)
                {
                    map.AutoPath = false;
                    map.CurrentPath = null;
                }
                return;
            }

            // Keep the current target until it dies or vanishes; then take the
            // nearest one (nearest-to-farthest turnover). A user lock pin always
            // wins: while a locked target is alive, auto-attack stays on it.
            MonsterObject target = null;
            if (LockedTargetId != 0 &&
                MapControl.Objects.TryGetValue(LockedTargetId, out MapObject pinned) &&
                pinned is MonsterObject pinnedMob && !pinnedMob.Dead && !pinnedMob.Name.EndsWith(")"))
            {
                target = pinnedMob;
                _atkTargetId = pinned.ObjectID;
            }
            else if (_atkTargetId != 0 &&
                MapControl.Objects.TryGetValue(_atkTargetId, out MapObject obj) &&
                obj is MonsterObject alive && !alive.Dead && !alive.Name.EndsWith(")"))
                target = alive;

            if (target == null)
            {
                // Start with the row the user had selected, if still valid.
                if (_atkTargetId == 0 && SelectedTargetId != 0 &&
                    MapControl.Objects.TryGetValue(SelectedTargetId, out MapObject sel) &&
                    sel is MonsterObject selMob && !selMob.Dead && !selMob.Name.EndsWith(")"))
                {
                    target = selMob;
                    _atkTargetId = sel.ObjectID;
                }
                else
                {
                    target = FindNearestAttackMob();
                    if (target == null)
                    {
                        // Nothing in view: nothing to engage.
                        if (_atkTargetId != 0)
                        {
                            _atkTargetId = 0;
                            MapObject.TargetObjectID = 0;
                            MapObject.MagicObjectID = 0;
                        }

                        // After a town revive (or wandering off), walk back toward the
                        // hunt start point so the hunt resumes where mobs live.
                        if (TryWalkAttackHome(map, user))
                            return;

                        // Hold position and wait for spawns.
                        if (map.AutoPath)
                        {
                            map.AutoPath = false;
                            map.CurrentPath = null;
                        }
                        return;
                    }
                }

                _atkPathFails = 0;
                EngageTarget(target.ObjectID);
            }

            // Walk into attack range; CheckInput auto-attacks once the target is
            // adjacent (melee) or within MaxAttackRange (archer).
            bool archer = user.Class == MirClass.Archer && user.HasClassWeapon;
            int range = archer ? Globals.MaxAttackRange : 1;
            int dist = Functions.MaxDistance(user.CurrentLocation, target.CurrentLocation);

            if (dist <= range)
            {
                if (map.AutoPath)
                {
                    map.AutoPath = false;
                    map.CurrentPath = null;
                }
                _nextAtkRepath = 0;
                _atkPathFails = 0;
                return;
            }

            // Re-issue the path from the player's CURRENT position on every repath
            // tick. The built-in chase-walk (CheckInput) can pull the player off the
            // path; a stale path whose head node lies behind the player then drags
            // it backward, producing the left-right ping-pong. Fresh paths keep both
            // systems pointing the same way.
            if (CMain.Time < _nextAtkRepath)
                return;
            _nextAtkRepath = CMain.Time + 600;
            {
                // NEVER path onto the mob's own tile: if it is blocked/unreachable
                // the A* search degenerates into a full-map exploration. Always aim
                // at a verified walkable cell beside it, and cap the search.
                Point walkGoal = CrossMapAutoPilot.FindBestWalkableGoal(map,
                    new Point(target.CurrentLocation.X, target.CurrentLocation.Y), 3, fallbackToTarget: false);
                if (walkGoal.IsEmpty)
                {
                    _atkPathFails++;
                }
                else
                {
                    var path = map.PathFinder?.FindPath(user.CurrentLocation, walkGoal, 0, 25000);
                    if (path != null && path.Count > 1)
                    {
                        map.CurrentPath = path;
                        map.AutoPath = true;
                        _atkPathFails = 0;
                    }
                    else
                    {
                        _atkPathFails++;
                    }
                }

                if (_atkPathFails >= 3)
                {
                    // Mob unreachable (blocked pocket / walled off): skip it for a
                    // while so the next-nearest reachable mob gets attacked.
                    _atkSkipId = _atkTargetId;
                    _atkSkipUntil = CMain.Time + 8000;
                    _atkTargetId = 0;
                    _atkPathFails = 0;
                    MapObject.TargetObjectID = 0;
                    MapObject.MagicObjectID = 0;
                    if (map.AutoPath)
                    {
                        map.AutoPath = false;
                        map.CurrentPath = null;
                    }
                }
            }
        }

        /// <summary>
        /// Walks back toward the hunt start point (same map, >8 tiles away).
        /// Returns false when already home or on a different map.
        /// </summary>
        private bool TryWalkAttackHome(MapControl map, UserObject user)
        {
            if (map.Index != _atkHomeMap ||
                Functions.MaxDistance(user.CurrentLocation, _atkHomeLoc) <= 8)
                return false;

            if (CMain.Time < _nextAtkRepath)
                return true;

            _nextAtkRepath = CMain.Time + 800;
            Point homeGoal = CrossMapAutoPilot.FindBestWalkableGoal(map, _atkHomeLoc, 3, fallbackToTarget: false);
            if (homeGoal.IsEmpty)
                return true;

            var path = map.PathFinder?.FindPath(user.CurrentLocation, homeGoal, 0, 25000);
            if (path != null && path.Count > 1)
            {
                map.CurrentPath = path;
                map.AutoPath = true;
            }
            return true;
        }

        private MonsterObject FindNearestAttackMob()
        {
            var user = MapObject.User;
            if (user == null) return null;

            MonsterObject best = null;
            int bestDist = int.MaxValue;
            foreach (var ob in MapControl.Objects.Values)
            {
                if (ob is MonsterObject mob && !mob.Dead && !mob.Name.EndsWith(")") && mob.AI != 6)
                {
                    if (mob.ObjectID == _atkSkipId && CMain.Time < _atkSkipUntil)
                        continue;

                    int d = Functions.MaxDistance(user.CurrentLocation, mob.CurrentLocation);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = mob;
                    }
                }
            }
            return best;
        }

        private void OnRowClicked(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= MaxRows) return;
            var item = _rows[rowIndex].Bound;
            if (item == null) return;

            // First click = select only. A second click on the same row within
            // 500ms = double-click → engage (auto-attack that target).
            long now = CMain.Time;
            if (item.ObjectId == _lastClickedRowId && now - _lastClickedRowTime < 500)
            {
                _lastClickedRowId = 0;
                EngageTarget(item.ObjectId);
                return;
            }
            _lastClickedRowId = item.ObjectId;
            _lastClickedRowTime = now;

            SelectTarget(item.ObjectId);
        }

        private static bool IsFriendlyGuardOrProp(MonsterObject mob)
        {
            if (mob.AI == 6 || mob.AI == 57 || mob.AI == 58 || mob.AI == 64 || mob.AI == 65 || mob.AI == 66 || mob.AI == 113)
                return true;
            if (!string.IsNullOrEmpty(mob.Name) &&
                (mob.Name.Contains("守卫", StringComparison.Ordinal) ||
                 mob.Name.Contains("护卫", StringComparison.Ordinal) ||
                 mob.Name.Contains("Guard", StringComparison.OrdinalIgnoreCase)))
                return true;
            return false;
        }

        private static string TruncateName(string name, int maxChars)
        {
            if (string.IsNullOrEmpty(name) || name.Length <= maxChars)
                return name ?? string.Empty;
            return name.Substring(0, maxChars - 1) + "…";
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;

            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;

            // Main Obsidian backdrop + Smoked-Gold 1px border
            DXManager.FillRect(new Rectangle(x, y, Size.Width, Size.Height), Color.FromArgb(204, 13, 15, 21));
            DXManager.StrokeRect(new Rectangle(x, y, Size.Width, Size.Height), Color.FromArgb(220, 166, 132, 68), 1);

            // Header band
            DXManager.FillRect(new Rectangle(x + 1, y + 1, Size.Width - 2, HeaderHeight - 1), Color.FromArgb(225, 24, 21, 18));
            DXManager.FillRect(new Rectangle(x + 1, y + HeaderHeight - 1, Size.Width - 2, 1), Color.FromArgb(180, 140, 108, 54));

            // Language toggle pill
            var langRect = new Rectangle(x + PanelWidth - 62, y + 3, 34, 18);
            DXManager.FillRect(langRect, Color.FromArgb(220, 44, 36, 22));
            DXManager.StrokeRect(langRect, Color.FromArgb(210, 184, 144, 72), 1);

            // Collapse pill
            var colRect = new Rectangle(x + PanelWidth - 24, y + 3, 20, 18);
            DXManager.FillRect(colRect, Color.FromArgb(200, 32, 34, 42));
            DXManager.StrokeRect(colRect, Color.FromArgb(160, 128, 112, 82), 1);

            if (!_collapsed)
            {
                int tabW = (PanelWidth - 12) / 2;
                var mRect = new Rectangle(x + 4, y + HeaderHeight + 2, tabW, 20);
                var pRect = new Rectangle(x + 8 + tabW, y + HeaderHeight + 2, tabW, 20);

                bool mActive = ActiveTab == TargetTabKind.Monsters;
                DXManager.FillRect(mRect, mActive ? Color.FromArgb(230, 58, 42, 22) : Color.FromArgb(170, 22, 24, 32));
                DXManager.StrokeRect(mRect, mActive ? Color.FromArgb(235, 208, 164, 82) : Color.FromArgb(120, 92, 84, 68), 1);

                DXManager.FillRect(pRect, !mActive ? Color.FromArgb(230, 58, 42, 22) : Color.FromArgb(170, 22, 24, 32));
                DXManager.StrokeRect(pRect, !mActive ? Color.FromArgb(235, 208, 164, 82) : Color.FromArgb(120, 92, 84, 68), 1);

                // Row backgrounds, pips, and live HP bars
                int listTop = HeaderHeight + TabBarHeight + 2;
                for (int i = 0; i < MaxRows; i++)
                {
                    var item = _rows[i].Bound;
                    if (item == null) continue;

                    int ry = y + listTop + i * RowHeight;
                    var rRect = new Rectangle(x + 4, ry, PanelWidth - 8, RowHeight - 2);
                    bool locked = item.ObjectId == LockedTargetId;
                    bool selected = item.ObjectId == SelectedTargetId || item.ObjectId == MapObject.TargetObjectID;
                    bool hovered = i == _hoveredRow;

                    Color bg = selected
                        ? Color.FromArgb(200, 46, 38, 24)
                        : hovered
                            ? Color.FromArgb(190, 34, 38, 50)
                            : Color.FromArgb(150, 18, 21, 29);
                    DXManager.FillRect(rRect, bg);

                    if (selected)
                        DXManager.StrokeRect(rRect, Color.FromArgb(210, 186, 146, 74), 1);

                    // Left hostility/type dot
                    Color dotColor = item.IsMonster
                        ? (item.IsBoss ? Color.FromArgb(255, 232, 74, 48) : Color.FromArgb(255, 228, 182, 68))
                        : (item.IsHostilePlayer ? Color.FromArgb(255, 226, 68, 68) : Color.FromArgb(255, 96, 178, 248));
                    DXManager.FillRect(new Rectangle(x + 8, ry + 7, 5, 5), dotColor);

                    // Slim live HP bar at bottom of row
                    int barW = PanelWidth - 16;
                    int fillW = Math.Clamp((int)MathF.Round(barW * (item.PercentHealth / 100f)), 0, barW);
                    DXManager.FillRect(new Rectangle(x + 8, ry + RowHeight - 5, barW, 2), Color.FromArgb(180, 42, 18, 18));
                    if (fillW > 0)
                    {
                        Color barColor = item.IsMonster ? Color.FromArgb(235, 214, 62, 54) : Color.FromArgb(235, 72, 198, 114);
                        DXManager.FillRect(new Rectangle(x + 8, ry + RowHeight - 5, fillW, 2), barColor);
                    }
                }

                // Footer Lock-In + 挂机 Grind buttons
                int footerY = y + listTop + MaxRows * RowHeight + 3;
                int halfW = (PanelWidth - 16) / 2;
                var lockRect = new Rectangle(x + 6, footerY, halfW, FooterHeight - 5);
                if (LockedTargetId != 0)
                {
                    DXManager.FillRect(lockRect, Color.FromArgb(235, 134, 36, 26));
                    DXManager.StrokeRect(lockRect, Color.FromArgb(255, 244, 196, 94), 1);
                }
                else
                {
                    DXManager.FillRect(lockRect, Color.FromArgb(215, 42, 34, 22));
                    DXManager.StrokeRect(lockRect, Color.FromArgb(210, 176, 140, 72), 1);
                }

                var grindRect = new Rectangle(x + 6 + halfW + 4, footerY, halfW, FooterHeight - 5);
                if (AutoAttackActive)
                {
                    DXManager.FillRect(grindRect, Color.FromArgb(235, 96, 22, 18));
                    DXManager.StrokeRect(grindRect, Color.FromArgb(255, 244, 120, 90), 1);
                }
                else
                {
                    DXManager.FillRect(grindRect, Color.FromArgb(215, 42, 34, 22));
                    DXManager.StrokeRect(grindRect, Color.FromArgb(210, 176, 140, 72), 1);
                }
            }

            base.DrawControl();
        }
    }
}
