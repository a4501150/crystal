using log4net;
using System.Reflection;
using System.Runtime.InteropServices;
using Server;
using Server.MirEnvir;
using Server.MirObjects;

namespace Server.ConsoleHost
{
    static class Program
    {
        static readonly ManualResetEventSlim Shutdown = new ManualResetEventSlim(false);
        static int _shutdownStarted;

        static void Main(string[] args)
        {
            Packet.IsServer = true;

            var logRepository = LogManager.GetRepository(Assembly.GetEntryAssembly());
            log4net.Config.XmlConfigurator.Configure(logRepository, new FileInfo("log4net.config"));

            Console.WriteLine("[Crystal] Console host starting...");
            Console.WriteLine("[Crystal] Working directory: " + Environment.CurrentDirectory);

            try
            {
                Settings.Load();
                Console.WriteLine($"[Crystal] Language={Settings.Language} DB={Envir.DatabasePath} Envir={Settings.EnvirPath}");

                // Stage 5D: single template load. Envir.Main loads Server.MirDB itself inside
                // StartEnvir(); the previous redundant Envir.Edit.LoadDB() doubled template RAM.
                Console.WriteLine(
                    $"[Crystal] MySQL persistence: {Settings.UseMySqlPersistence} " +
                    $"(auto-migrate Server.MirADB: {Settings.AutoMigrateFromMirAdb}) | Actor model: {Settings.UseActorModel}");

                WireSignalHandlers();

                Envir.Main.Start();

                var statusTimer = new System.Threading.Timer(_ => PrintStatus(), null, 2000, 5000);

                Console.WriteLine("[Crystal] Server running. Commands: start | stop | reboot | status | say <msg> | exit");

                while (!Shutdown.IsSet)
                {
                    var line = Console.ReadLine();

                    if (line == null) // no interactive stdin available (background run)
                    {
                        Shutdown.Wait();
                        break;
                    }

                    line = line.Trim();

                    if (line.Length == 0) continue;

                    var space = line.IndexOf(' ');
                    var command = (space < 0 ? line : line[..space]).ToLowerInvariant();
                    var payload = space < 0 ? string.Empty : line[(space + 1)..];

                    switch (command)
                    {
                        case "start":
                            Envir.Main.Start();
                            break;
                        case "stop":
                            Envir.Main.Stop();
                            Envir.Main.MonsterCount = 0;
                            break;
                        case "reboot":
                            Envir.Main.Reboot();
                            break;
                        case "status":
                            PrintStatus();
                            break;
                        case "say":
                            if (payload.Length > 0)
                            {
                                foreach (var player in Envir.Main.Players)
                                    player.ReceiveChat(payload, ChatType.Announcement);
                                MessageQueue.Instance.EnqueueChat(payload);
                            }
                            break;
                        case "exit":
                        case "quit":
                            Shutdown.Set();
                            break;
                        default:
                            Console.WriteLine("[Crystal] Unknown command: " + command);
                            break;
                    }
                }

                statusTimer.Dispose();

                Console.WriteLine("[Crystal] Stopping server...");
                GracefulStop();
                Console.WriteLine("[Crystal] Settings saved. Shut down cleanly.");
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                Logger.GetLogger().Error(ex);
            }
        }

        /// <summary>
        /// Stage 5D: Ctrl-C (SIGINT), kill -TERM (SIGTERM) and the console 'exit' command all
        /// funnel into the same idempotent graceful shutdown, which flushes MySQL persistence
        /// before the process exits.
        /// </summary>
        static void WireSignalHandlers()
        {
            Console.CancelKeyPress += (s, e) =>
            {
                e.Cancel = true;
                RequestSignalShutdown("Ctrl-C");
            };

            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                PosixSignalRegistration.Create(PosixSignal.SIGINT, _ => RequestSignalShutdown("SIGINT"));
                PosixSignalRegistration.Create(PosixSignal.SIGTERM, _ => RequestSignalShutdown("SIGTERM"));
            }

            AppDomain.CurrentDomain.ProcessExit += (s, e) =>
            {
                try
                {
                    GracefulStop();
                }
                catch { }
            };
        }

        static void RequestSignalShutdown(string reason)
        {
            if (Shutdown.IsSet) return;
            Shutdown.Set();

            Console.WriteLine($"[Crystal] {reason} received — flushing persistence and stopping...");

            GracefulStop();

            // The console loop may still be parked on ReadLine; exit directly after flushing.
            Environment.Exit(0);
        }

        /// <summary>Idempotent graceful shutdown: actor drain + MySQL flush, then settings save.</summary>
        static void GracefulStop()
        {
            if (Interlocked.Exchange(ref _shutdownStarted, 1) != 0)
            {
                // A signal handler already flushed and is exiting the process; just wait it out.
                while (!_shutdownCompleted) Thread.Sleep(10);
                return;
            }

            Console.WriteLine("[Shutdown] begin (thread " + Environment.CurrentManagedThreadId + ")");

            try
            {
                Envir.Main.StopGracefullyAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Crystal] Graceful shutdown issue: " + ex);
            }

            Console.WriteLine("[Shutdown] environment stopped, saving settings...");

            try
            {
                Settings.Save();
            }
            catch { }

            Console.WriteLine("[Shutdown] complete.");
            _shutdownCompleted = true;
        }

        static volatile bool _shutdownCompleted;

        static void PrintStatus()
        {
            var messageQueue = MessageQueue.Instance;

            while (!messageQueue.MessageLog.IsEmpty)
            {
                if (!messageQueue.MessageLog.TryDequeue(out var message)) continue;
                Console.Write(message);
            }

            while (!messageQueue.DebugLog.IsEmpty)
            {
                if (!messageQueue.DebugLog.TryDequeue(out var message)) continue;
                Console.Write(message);
            }

            while (!messageQueue.ChatLog.IsEmpty)
            {
                if (!messageQueue.ChatLog.TryDequeue(out var message)) continue;
                Console.Write(message);
            }

            var scheduler = Envir.Main.MapScheduler;
            var schedulerInfo = scheduler != null
                ? $" | MapActors: {scheduler.ActorCount} ({scheduler.WorkerCount} workers, {scheduler.TotalMessagesProcessed} msgs)"
                : string.Empty;

            Console.WriteLine(
                $"[Crystal] Players: {Envir.Main.Players.Count} | Monsters: {Envir.Main.MonsterCount} | " +
                $"Connections: {Envir.Main.Connections.Count} | CycleDelay: {Envir.LastRunTime:0000}{schedulerInfo}");
        }
    }
}
