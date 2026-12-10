using log4net;
using System.Reflection;
using Server;
using Server.MirEnvir;
using Server.MirObjects;

namespace Server.ConsoleHost
{
    static class Program
    {
        static readonly ManualResetEventSlim Shutdown = new ManualResetEventSlim(false);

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

                if (!Envir.Edit.LoadDB())
                {
                    Console.WriteLine($"[Crystal] Database failed to load: {Envir.DatabasePath}. " +
                        "Are Server.MirDB, Envir, Maps and Configs present in the working directory?");
                    return;
                }
                Console.WriteLine($"[Crystal] Loaded {Envir.Edit.ItemInfoList.Count} items from {Envir.DatabasePath}");

                Envir.Main.Start();

                var statusTimer = new System.Threading.Timer(_ => PrintStatus(), null, 2000, 5000);
                Console.CancelKeyPress += (s, e) => { e.Cancel = true; Shutdown.Set(); };
                AppDomain.CurrentDomain.ProcessExit += (s, e) =>
                {
                    try
                    {
                        Envir.Main.Stop();
                        Settings.Save();
                    }
                    catch { }
                };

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
                Envir.Main.Stop();
                Settings.Save();
                Console.WriteLine("[Crystal] Settings saved. Shut down cleanly.");
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                Logger.GetLogger().Error(ex);
            }
        }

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

            Console.WriteLine(
                $"[Crystal] Players: {Envir.Main.Players.Count} | Monsters: {Envir.Main.MonsterCount} | " +
                $"Connections: {Envir.Main.Connections.Count} | CycleDelay: {Envir.LastRunTime:0000}");
        }
    }
}
