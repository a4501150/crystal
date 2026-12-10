#nullable enable

using System.Threading.Channels;

namespace Server.MirPersistence
{
    /// <summary>
    /// Serializes persistence writes through a dedicated background worker so the game
    /// loop never blocks on MySQL I/O.
    ///
    /// Work items flow through an unbounded <see cref="Channel{T}"/>. Record enqueues go
    /// through coalescing dirty-maps: rapid updates of the same record (e.g. 50 pickups
    /// within 100ms) collapse into a single upsert that snapshots the latest value when
    /// the batch drains. Transient DB failures are logged to
    /// <see cref="MessageQueue"/> and never crash the worker.
    /// </summary>
    public sealed class PersistenceActor : IAsyncDisposable, IDisposable
    {
        private readonly IPersistenceStore _store;
        private readonly Channel<Func<IPersistenceStore, CancellationToken, Task>> _queue;
        private readonly CancellationTokenSource _shutdownCts = new();

        private readonly CoalescingQueue<int, AccountRecord> _accountQueue;
        private readonly CoalescingQueue<int, CharacterRecord> _characterQueue;
        private readonly CoalescingQueue<int, GuildRecord> _guildQueue;
        private readonly CoalescingQueue<ulong, AuctionRecord> _auctionQueue;

        private readonly object _lock = new();
        private PersistenceCounters? _pendingCounters;
        private bool _countersQueued;
        private Task? _worker;
        private bool _disposed;

        private long _completedWrites;
        private long _failedWrites;

        public PersistenceActor(IPersistenceStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _queue = Channel.CreateUnbounded<Func<IPersistenceStore, CancellationToken, Task>>(
                new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

            _accountQueue = new CoalescingQueue<int, AccountRecord>(FlushAccountsAsync);
            _characterQueue = new CoalescingQueue<int, CharacterRecord>(FlushCharactersAsync);
            _guildQueue = new CoalescingQueue<int, GuildRecord>(FlushGuildsAsync);
            _auctionQueue = new CoalescingQueue<ulong, AuctionRecord>(FlushAuctionsAsync);
        }

        // ----- telemetry -----

        public long CompletedWrites => Interlocked.Read(ref _completedWrites);
        public long FailedWrites => Interlocked.Read(ref _failedWrites);

        /// <summary>Pending dirty records plus queued work items.</summary>
        public int PendingCount
        {
            get
            {
                lock (_lock)
                {
                    var pending = _accountQueue.Count
                                  + _characterQueue.Count
                                  + _guildQueue.Count
                                  + _auctionQueue.Count
                                  + _queue.Reader.Count;
                    if (_pendingCounters != null)
                        pending++;
                    return pending;
                }
            }
        }

        // ----- lifecycle -----

        /// <summary>Starts the background worker (idempotent). Enqueues also auto-start it.</summary>
        public void Start() => EnsureWorkerStarted();

        /// <summary>
        /// Waits until every work item and dirty coalesced record enqueued prior to this
        /// call has been written to the store (FIFO channel barrier — deadlock-free).
        /// </summary>
        public async Task FlushAsync(CancellationToken ct = default)
        {
            EnsureWorkerStarted();

            var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            bool queued = _queue.Writer.TryWrite(async (store, token) =>
            {
                try
                {
                    await _accountQueue.DrainAsync(store, token).ConfigureAwait(false);
                    await _characterQueue.DrainAsync(store, token).ConfigureAwait(false);
                    await _guildQueue.DrainAsync(store, token).ConfigureAwait(false);
                    await _auctionQueue.DrainAsync(store, token).ConfigureAwait(false);
                    if (HasPendingCounters())
                        await DrainCountersAsync(store, token).ConfigureAwait(false);
                }
                finally
                {
                    barrier.TrySetResult();
                }
            });

            if (queued)
            {
                await barrier.Task.WaitAsync(ct).ConfigureAwait(false);
                return;
            }

            // Channel was already completed by StopAsync — wait for the worker to finish draining.
            Task? worker;
            lock (_lock) { worker = _worker; }
            if (worker != null)
                await worker.WaitAsync(ct).ConfigureAwait(false);
        }

        private bool HasPendingCounters()
        {
            lock (_lock) { return _pendingCounters != null; }
        }

        /// <summary>
        /// Completes the queue, flushes all queued work and waits for the worker to exit.
        /// Safe to call multiple times.
        /// </summary>
        public async Task StopAsync(CancellationToken ct = default)
        {
            Task? worker;
            lock (_lock)
            {
                worker = _worker;
            }

            if (worker == null) return;

            // Ensure any unqueued dirty coalesced records are flushed before completing the channel.
            try
            {
                await FlushAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                _shutdownCts.Cancel();
            }

            _queue.Writer.TryComplete();

            try
            {
                await worker.WaitAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                _shutdownCts.Cancel();
                try { await worker.ConfigureAwait(false); } catch { }
            }
        }

        /// <summary>
        /// Synchronous final flush for process shutdown: stops accepting work, cancels the
        /// background worker and writes every pending coalesced record directly from the
        /// calling thread with blocking waits, so the flush cannot be defeated by
        /// thread-pool continuations not running during CLR shutdown. Idempotent.
        /// </summary>
        public void SyncFlush(CancellationToken ct = default)
        {
            // Extract everything pending first so records already in flight on the worker
            // are not cancelled mid-write (upserts are idempotent; a double write is fine).
            PersistenceCounters counters;
            lock (_lock)
            {
                counters = _pendingCounters;
                _pendingCounters = null;
                _countersQueued = false;
            }

            var accounts = _accountQueue.ExtractPending();
            var characters = _characterQueue.ExtractPending();
            var guilds = _guildQueue.ExtractPending();
            var auctions = _auctionQueue.ExtractPending();

            _queue.Writer.TryComplete();
            _shutdownCts.Cancel();

            void WriteSync(string what, Func<Task> write)
            {
                try
                {
                    write().GetAwaiter().GetResult();
                    Interlocked.Increment(ref _completedWrites);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _failedWrites);
                    MessageQueue.Instance.Enqueue($"Persistence: sync flush of {what} failed: {ex.Message}");
                }
            }

            if (counters != null)
                WriteSync("counters", () => _store.SaveCountersAsync(counters, ct));

            foreach (var record in accounts.Values)
                WriteSync($"account {record.AccountIndex}", () => _store.UpsertAccountAsync(record, ct));

            foreach (var record in characters.Values)
                WriteSync($"character {record.CharacterIndex}", () => _store.UpsertCharacterAsync(record, ct));

            foreach (var record in guilds.Values)
                WriteSync($"guild {record.GuildIndex}", () => _store.UpsertGuildAsync(record, ct));

            foreach (var record in auctions.Values)
                WriteSync($"auction {record.AuctionId}", () => _store.UpsertAuctionAsync(record, ct));

            // Bounded wait for the background worker's in-flight item, then we are done.
            Task worker;
            lock (_lock)
            {
                worker = _worker;
            }

            try
            {
                worker?.Wait(5000, ct);
            }
            catch
            {
                // AggregateException / OperationCanceledException during shutdown — best effort.
            }
        }

        // ----- enqueue -----

        public void EnqueueAccount(AccountRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (_accountQueue.Add(record.AccountIndex, record))
                EnqueueWork((store, ct) => _accountQueue.DrainAsync(store, ct));
        }

        public void EnqueueCharacter(CharacterRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (_characterQueue.Add(record.CharacterIndex, record))
                EnqueueWork((store, ct) => _characterQueue.DrainAsync(store, ct));
        }

        public void EnqueueGuild(GuildRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (_guildQueue.Add(record.GuildIndex, record))
                EnqueueWork((store, ct) => _guildQueue.DrainAsync(store, ct));
        }

        public void EnqueueAuction(AuctionRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (_auctionQueue.Add(record.AuctionId, record))
                EnqueueWork((store, ct) => _auctionQueue.DrainAsync(store, ct));
        }

        public void EnqueueCounters(PersistenceCounters counters)
        {
            ArgumentNullException.ThrowIfNull(counters);

            bool enqueue;
            lock (_lock)
            {
                _pendingCounters = counters;
                enqueue = !_countersQueued;
                _countersQueued = true;
            }

            if (enqueue)
                EnqueueWork(DrainCountersAsync);
        }

        /// <summary>Queues a guild row deletion (not coalesced — deletions are rare).</summary>
        public void EnqueueGuildDeletion(int guildIndex) =>
            EnqueueWork(async (store, ct) =>
            {
                try
                {
                    await store.DeleteGuildAsync(guildIndex, ct).ConfigureAwait(false);
                    Interlocked.Increment(ref _completedWrites);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _failedWrites);
                    MessageQueue.Instance.Enqueue(ex);
                }
            });

        /// <summary>Queues an auction row deletion (not coalesced — deletions are rare).</summary>
        public void EnqueueAuctionDeletion(ulong auctionId) =>
            EnqueueWork(async (store, ct) =>
            {
                try
                {
                    await store.DeleteAuctionAsync(auctionId, ct).ConfigureAwait(false);
                    Interlocked.Increment(ref _completedWrites);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _failedWrites);
                    MessageQueue.Instance.Enqueue(ex);
                }
            });

        private void EnqueueWork(Func<IPersistenceStore, CancellationToken, Task> work)
        {
            _queue.Writer.TryWrite(work);
            EnsureWorkerStarted();
        }

        private void EnsureWorkerStarted()
        {
            lock (_lock)
            {
                if (_worker != null) return;
                _worker = Task.Run(RunWorkerAsync);
            }
        }

        // ----- worker -----

        private async Task RunWorkerAsync()
        {
            var reader = _queue.Reader;

            while (await reader.WaitToReadAsync(_shutdownCts.Token).ConfigureAwait(false))
            {
                while (reader.TryRead(out var work))
                {
                    try
                    {
                        await work(_store, _shutdownCts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (_shutdownCts.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref _failedWrites);
                        MessageQueue.Instance.Enqueue(ex);
                    }
                }

                if (_shutdownCts.IsCancellationRequested)
                    return;
            }
        }

        // ----- batch flushers -----

        private async Task FlushAccountsAsync(IPersistenceStore store, IReadOnlyDictionary<int, AccountRecord> batch, CancellationToken ct)
        {
            foreach (var record in batch.Values)
            {
                try
                {
                    await store.UpsertAccountAsync(record, ct).ConfigureAwait(false);
                    Interlocked.Increment(ref _completedWrites);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _failedWrites);
                    MessageQueue.Instance.Enqueue(ex);
                }
            }
        }

        private async Task FlushCharactersAsync(IPersistenceStore store, IReadOnlyDictionary<int, CharacterRecord> batch, CancellationToken ct)
        {
            foreach (var record in batch.Values)
            {
                try
                {
                    await store.UpsertCharacterAsync(record, ct).ConfigureAwait(false);
                    Interlocked.Increment(ref _completedWrites);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _failedWrites);
                    MessageQueue.Instance.Enqueue(ex);
                }
            }
        }

        private async Task FlushGuildsAsync(IPersistenceStore store, IReadOnlyDictionary<int, GuildRecord> batch, CancellationToken ct)
        {
            foreach (var record in batch.Values)
            {
                try
                {
                    await store.UpsertGuildAsync(record, ct).ConfigureAwait(false);
                    Interlocked.Increment(ref _completedWrites);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _failedWrites);
                    MessageQueue.Instance.Enqueue(ex);
                }
            }
        }

        private async Task FlushAuctionsAsync(IPersistenceStore store, IReadOnlyDictionary<ulong, AuctionRecord> batch, CancellationToken ct)
        {
            foreach (var record in batch.Values)
            {
                try
                {
                    await store.UpsertAuctionAsync(record, ct).ConfigureAwait(false);
                    Interlocked.Increment(ref _completedWrites);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _failedWrites);
                    MessageQueue.Instance.Enqueue(ex);
                }
            }
        }

        private async Task DrainCountersAsync(IPersistenceStore store, CancellationToken ct)
        {
            PersistenceCounters batch;
            lock (_lock)
            {
                batch = _pendingCounters!;
                _pendingCounters = null;
                _countersQueued = false;
            }

            try
            {
                await store.SaveCountersAsync(batch, ct).ConfigureAwait(false);
                Interlocked.Increment(ref _completedWrites);
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _failedWrites);
                MessageQueue.Instance.Enqueue(ex);
            }
        }

        // ----- disposal -----

        public async ValueTask DisposeAsync()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                await StopAsync().ConfigureAwait(false);
            }
            catch
            {
                // Dispose must not throw.
            }

            _shutdownCts.Dispose();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Task? worker;
            lock (_lock)
            {
                worker = _worker;
            }

            _queue.Writer.TryComplete();
            _shutdownCts.Cancel();

            if (worker != null)
            {
                try
                {
                    worker.Wait();
                }
                catch
                {
                    // AggregateError/OperationCanceledException during shutdown — ignored.
                }
            }

            _shutdownCts.Dispose();
        }

        /// <summary>
        /// Dirty-map with batch coalescing: repeated <see cref="Add"/> calls for the same
        /// key overwrite the pending value, and only the caller whose <see cref="Add"/>
        /// opened a new (previously empty) batch enqueues a drain work item — so a burst
        /// of updates collapses into one flush of the latest values.
        /// </summary>
        private sealed class CoalescingQueue<TKey, TValue> where TKey : notnull
        {
            private readonly Func<IPersistenceStore, IReadOnlyDictionary<TKey, TValue>, CancellationToken, Task> _flush;
            private readonly object _lock = new();
            private Dictionary<TKey, TValue> _pending = new();

            public CoalescingQueue(Func<IPersistenceStore, IReadOnlyDictionary<TKey, TValue>, CancellationToken, Task> flush)
            {
                _flush = flush;
            }

            public int Count
            {
                get { lock (_lock) return _pending.Count; }
            }

            /// <summary>Records the latest value; returns true when this call opened a new batch.</summary>
            public bool Add(TKey key, TValue value)
            {
                lock (_lock)
                {
                    var openedBatch = _pending.Count == 0;
                    _pending[key] = value;
                    return openedBatch;
                }
            }

            /// <summary>
            /// Swaps out the pending batch and flushes it. New adds that arrive during the
            /// flush land in a fresh batch and get their own drain.
            /// </summary>
            public async Task DrainAsync(IPersistenceStore store, CancellationToken ct)
            {
                Dictionary<TKey, TValue> batch = ExtractPending();
                if (batch.Count == 0) return;

                await _flush(store, batch, ct).ConfigureAwait(false);
            }

            /// <summary>Synchronously takes the whole pending batch (used by SyncFlush).</summary>
            public Dictionary<TKey, TValue> ExtractPending()
            {
                lock (_lock)
                {
                    var batch = _pending;
                    _pending = new Dictionary<TKey, TValue>();
                    return batch;
                }
            }
        }
    }
}
