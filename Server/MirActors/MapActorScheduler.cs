#nullable enable
using Server.MirEnvir;
using Server.MirNetwork;
using Server.MirObjects;

namespace Server.MirActors;

/// <summary>
/// Owns the pool of <see cref="MapActor"/> worker threads. Maps are registered up-front and
/// assigned deterministically round-robin so every <see cref="MapActor"/> is owned by exactly
/// one worker thread. Workers run an adaptive zero-busy-spin loop: 5 ms waits while any of
/// their actors has players (≈200 Hz max cadence), 50 ms waits when everything is idle, and
/// instantaneous wake-ups the moment a message is posted.
/// </summary>
public sealed class MapActorScheduler : IDisposable
{
    private const int MaxSingleMapActors = 64;
    private const int MaxMapsPerQuietActor = 32;
    private const int MaxDrainBatch = 256;
    private const int ActiveWaitMs = 5;
    private const int IdleWaitMs = 50;

    private readonly int _workerCount;
    private readonly List<MapActor> _actors = new();
    private readonly List<MapActor>[] _partitions;
    private readonly ManualResetEventSlim[] _wakeEvents;
    private readonly Dictionary<int, MapActor> _mapIndexToActor = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread?[] _threads;

    private Action<MirConnection, Packet>? _packetExecutor;
    private Action<PlayerObject>? _onPlayerDirty;
    private Action<int, int, string>? _onPlayerMapUpdated;
    private Action<MapTransferBundle, MirConnection>? _onConnectionMapSwitched;
    private Action<MapEconomyRefundMessage>? _onRefundFallbackToMail;

    private volatile bool _started;
    private bool _disposed;

    public MapActorScheduler(int workerCount = 0)
    {
        _workerCount = workerCount > 0 ? workerCount : Math.Clamp(Environment.ProcessorCount, 2, 8);

        _partitions = new List<MapActor>[_workerCount];
        _wakeEvents = new ManualResetEventSlim[_workerCount];
        _threads = new Thread?[_workerCount];
        for (int i = 0; i < _workerCount; i++)
        {
            _partitions[i] = new List<MapActor>();
            _wakeEvents[i] = new ManualResetEventSlim(false);
        }
    }

    public int WorkerCount => _workerCount;
    public int ActorCount => _actors.Count;

    public long TotalMessagesProcessed
    {
        get
        {
            long sum = 0;
            for (int i = 0; i < _actors.Count; i++) sum += _actors[i].ProcessedMessages;
            return sum;
        }
    }

    public long TotalFaults
    {
        get
        {
            long sum = 0;
            for (int i = 0; i < _actors.Count; i++) sum += _actors[i].FaultCount;
            return sum;
        }
    }

    // ---- Delegates propagated to every registered actor ----

    /// <summary>Executes a gameplay packet on the owning map actor's worker thread.</summary>
    public Action<MirConnection, Packet>? PacketExecutor
    {
        get => _packetExecutor;
        set
        {
            _packetExecutor = value;
            for (int i = 0; i < _actors.Count; i++) _actors[i].PacketExecutor = value;
        }
    }

    /// <summary>Queues dirty character snapshots to the PersistenceActor.</summary>
    public Action<PlayerObject>? OnPlayerDirty
    {
        get => _onPlayerDirty;
        set
        {
            _onPlayerDirty = value;
            for (int i = 0; i < _actors.Count; i++) _actors[i].OnPlayerDirty = value;
        }
    }

    /// <summary>Notifies the SocialActor when a player changes map.</summary>
    public Action<int, int, string>? OnPlayerMapUpdated
    {
        get => _onPlayerMapUpdated;
        set
        {
            _onPlayerMapUpdated = value;
            for (int i = 0; i < _actors.Count; i++) _actors[i].OnPlayerMapUpdated = value;
        }
    }

    /// <summary>Updates a connection's active map actor and flushes buffered packets.</summary>
    public Action<MapTransferBundle, MirConnection>? OnConnectionMapSwitched
    {
        get => _onConnectionMapSwitched;
        set
        {
            _onConnectionMapSwitched = value;
            for (int i = 0; i < _actors.Count; i++) _actors[i].OnConnectionMapSwitched = value;
        }
    }

    /// <summary>Delivers a refund by mail when the player is no longer routable on any map.</summary>
    public Action<MapEconomyRefundMessage>? OnRefundFallbackToMail
    {
        get => _onRefundFallbackToMail;
        set
        {
            _onRefundFallbackToMail = value;
            for (int i = 0; i < _actors.Count; i++) _actors[i].OnRefundFallbackToMail = value;
        }
    }

    // ---- Registration / lifecycle ----

    /// <summary>
    /// Assigns maps to <see cref="MapActor"/>s and builds the O(1) map-index lookup. When the
    /// total map count is reasonable every map gets a dedicated actor; otherwise busy/starter
    /// maps get dedicated actors and the quiet overflow maps are grouped evenly across the
    /// remaining actors. Actors are then assigned deterministically round-robin across the
    /// worker partitions, so every actor is owned by strictly one worker thread.
    /// </summary>
    public void RegisterMaps(IReadOnlyList<Map> maps, HashSet<int>? dedicatedHotMapIndices = null)
    {
        if (maps == null) throw new ArgumentNullException(nameof(maps));
        if (_actors.Count > 0) throw new InvalidOperationException("RegisterMaps can only be called once.");
        if (_started) throw new InvalidOperationException("Cannot register maps after Start().");

        List<Map> pending = new List<Map>();
        for (int i = 0; i < maps.Count; i++)
        {
            Map? map = maps[i];
            if (map == null) continue;
            pending.Add(map);
        }

        int actorId = 0;
        if (pending.Count <= MaxSingleMapActors)
        {
            // Small world: every map gets its own actor.
            for (int i = 0; i < pending.Count; i++)
            {
                CreateActor(actorId++, new Map[] { pending[i] });
            }
        }
        else
        {
            List<Map> hot = new List<Map>();
            List<Map> quiet = new List<Map>();
            for (int i = 0; i < pending.Count; i++)
            {
                Map map = pending[i];
                if (dedicatedHotMapIndices != null && dedicatedHotMapIndices.Contains(map.Info.Index))
                    hot.Add(map);
                else
                    quiet.Add(map);
            }

            // Dedicated actors for busy/starter maps.
            for (int i = 0; i < hot.Count; i++)
            {
                CreateActor(actorId++, new Map[] { hot[i] });
            }

            // Quiet overflow maps grouped evenly across the remaining actors.
            int quietActorCount = Math.Max(1,
                Math.Min(_workerCount, (quiet.Count + MaxMapsPerQuietActor - 1) / MaxMapsPerQuietActor));
            List<Map>[] groups = new List<Map>[quietActorCount];
            for (int i = 0; i < quietActorCount; i++) groups[i] = new List<Map>();
            for (int j = 0; j < quiet.Count; j++) groups[j % quietActorCount].Add(quiet[j]);
            for (int i = 0; i < quietActorCount; i++)
            {
                if (groups[i].Count > 0) CreateActor(actorId++, groups[i]);
            }
        }

        // Deterministic round-robin assignment: actor i -> partition i % workerCount.
        for (int i = 0; i < _actors.Count; i++)
        {
            MapActor actor = _actors[i];
            int partition = i % _workerCount;
            _partitions[partition].Add(actor);

            ManualResetEventSlim wake = _wakeEvents[partition];
            actor.OnMessagePosted = wake.Set;
            actor.RouteToMap = RouteToMap;
            actor.PacketExecutor = _packetExecutor;
            actor.OnPlayerDirty = _onPlayerDirty;
            actor.OnPlayerMapUpdated = _onPlayerMapUpdated;
            actor.OnConnectionMapSwitched = _onConnectionMapSwitched;
            actor.OnRefundFallbackToMail = _onRefundFallbackToMail;

            IReadOnlyList<Map> ownedMaps = actor.Maps;
            for (int m = 0; m < ownedMaps.Count; m++)
            {
                _mapIndexToActor[ownedMaps[m].Info.Index] = actor;
            }
        }
    }

    private void CreateActor(int actorId, IReadOnlyList<Map> maps)
    {
        MapActor actor = new MapActor(actorId, maps);
        _actors.Add(actor);
    }

    /// <summary>Starts the worker threads.</summary>
    public void Start()
    {
        if (_started) return;
        _started = true;

        for (int i = 0; i < _workerCount; i++)
        {
            int index = i;
            Thread thread = new Thread(() => WorkerLoop(index, _cts.Token))
            {
                IsBackground = true,
                Name = "MapActorWorker-" + i
            };
            _threads[i] = thread;
            thread.Start();
        }
    }

    /// <summary>
    /// Signals cancellation, wakes every worker, lets each worker drain its remaining inbox
    /// messages, and joins all worker threads cleanly (no <see cref="Thread.Interrupt"/>).
    /// </summary>
    public Task StopAsync(CancellationToken ct = default)
    {
        if (!_started) return Task.CompletedTask;

        _cts.Cancel();
        for (int i = 0; i < _wakeEvents.Length; i++) _wakeEvents[i].Set();

        for (int i = 0; i < _threads.Length; i++)
        {
            Thread? thread = _threads[i];
            if (thread == null || !thread.IsAlive) continue;
            while (!thread.Join(100))
            {
                if (ct.IsCancellationRequested) break;
            }
        }

        _started = false;
        return Task.CompletedTask;
    }

    // ---- Routing ----

    /// <summary>Posts a message to the actor owning the given map index.</summary>
    public bool RouteToMap(int mapIndex, IMapMessage message)
    {
        if (message == null) return false;
        if (_mapIndexToActor.TryGetValue(mapIndex, out MapActor? actor) && actor != null)
        {
            return actor.Post(message);
        }
        return false;
    }

    /// <summary>Gets the actor owning the given map index.</summary>
    public bool TryGetActor(int mapIndex, out MapActor? actor)
    {
        if (_mapIndexToActor.TryGetValue(mapIndex, out MapActor? found))
        {
            actor = found;
            return true;
        }
        actor = null;
        return false;
    }

    /// <summary>
    /// Posts a <see cref="MapTransferInMessage"/> to the destination map actor. If the target
    /// map does not exist, rolls back to the source map actor immediately so the detached
    /// player is never left in flight.
    /// </summary>
    public bool TransferPlayer(MapTransferBundle bundle)
    {
        if (bundle == null) return false;

        if (_mapIndexToActor.TryGetValue(bundle.TargetMapIndex, out MapActor? target) && target != null)
        {
            return target.Post(new MapTransferInMessage(bundle));
        }

        MapTransferRollbackMessage rollback = new MapTransferRollbackMessage(bundle, "Target map does not exist");
        if (_mapIndexToActor.TryGetValue(bundle.SourceMapIndex, out MapActor? source) && source != null)
        {
            source.Post(rollback);
        }
        else
        {
            bundle.OnCompleted?.Invoke(false);
        }
        return false;
    }

    // ---- Worker loop ----

    private void WorkerLoop(int workerIndex, CancellationToken ct)
    {
        List<MapActor> actors = _partitions[workerIndex];
        ManualResetEventSlim wake = _wakeEvents[workerIndex];

        try
        {
            while (!ct.IsCancellationRequested)
            {
                // Drain pending messages across all actors of this partition, then tick them.
                for (int i = 0; i < actors.Count; i++)
                {
                    actors[i].DrainMessages(MaxDrainBatch);
                }

                long nowMs = Envir.Main.Time;
                for (int i = 0; i < actors.Count; i++)
                {
                    actors[i].Tick(nowMs);
                }

                if (ct.IsCancellationRequested) break;

                bool anyPlayers = false;
                for (int i = 0; i < actors.Count; i++)
                {
                    if (actors[i].HasPlayers)
                    {
                        anyPlayers = true;
                        break;
                    }
                }

                // Adaptive zero-busy-spin wait: brief 5 ms cadence while players are online,
                // 50 ms when fully idle; a posted message wakes the worker instantly.
                wake.Reset();
                bool pending = false;
                for (int i = 0; i < actors.Count; i++)
                {
                    if (actors[i].HasActiveWork)
                    {
                        pending = true;
                        break;
                    }
                }
                if (!pending) wake.Wait(anyPlayers ? ActiveWaitMs : IdleWaitMs);
            }

            // Final drain: flush every remaining inbox message before this worker exits.
            for (int i = 0; i < actors.Count; i++)
            {
                try
                {
                    while (actors[i].DrainMessages(MaxDrainBatch) > 0)
                    {
                    }
                }
                catch
                {
                    // Keep draining the remaining actors.
                }
            }
        }
        catch (Exception ex)
        {
            try
            {
                MessageQueue.Instance.Enqueue("[MapActorScheduler] worker " + workerIndex + " crashed: " + ex);
            }
            catch
            {
                // Nothing else to do — the worker thread is dying anyway.
            }
        }
    }

    // ---- Disposal ----

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_started)
        {
            // Never join from one of our own worker threads (would deadlock).
            bool onWorkerThread = false;
            int currentThreadId = Environment.CurrentManagedThreadId;
            for (int i = 0; i < _threads.Length; i++)
            {
                Thread? thread = _threads[i];
                if (thread != null && thread.ManagedThreadId == currentThreadId)
                {
                    onWorkerThread = true;
                    break;
                }
            }

            if (!onWorkerThread)
            {
                StopAsync().GetAwaiter().GetResult();
            }
            else
            {
                _cts.Cancel();
                for (int i = 0; i < _wakeEvents.Length; i++) _wakeEvents[i].Set();
            }
        }

        for (int i = 0; i < _wakeEvents.Length; i++) _wakeEvents[i].Dispose();
        _cts.Dispose();
    }
}
