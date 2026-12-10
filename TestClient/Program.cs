using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Reflection;
using System.Text;

namespace TestClient
{
    static class Program
    {
        const string Host = "127.0.0.1";
        const int Port = 7000;

        static readonly string AccountId = "mactest1";
        const string Password = "test1234";
        static readonly string CharName = "MacT" + Random.Shared.Next(1000, 9999);

        static readonly BlockingCollection<Packet> Received = new(new ConcurrentQueue<Packet>());
        static readonly object SendLock = new();
        static NetworkStream Stream;

        static class Process
        {
            public static readonly DateTime StartUtc = DateTime.UtcNow;
        }

        static async Task Main()
        {
            Packet.IsServer = false; // parse incoming packets as server->client

            Console.WriteLine($"[Test] Connecting to {Host}:{Port} ...");
            using var client = new TcpClient(Host, Port);
            Console.WriteLine("[Test] Connected.");

            var stream = client.GetStream();
            Stream = stream;
            _ = Task.Run(() => ReadLoop(stream));

            // the server drops idle connections after ~10s, so keep it warm
            using var keepAlive = new System.Threading.Timer(
                _ => { try { Send(Stream, new ClientPackets.KeepAlive { Time = 0 }); } catch { } }, null, 1000, 1500);

            // server greets with Connected; then we announce our version
            await WaitFor<ServerPackets.Connected>();
            Send(stream, new ClientPackets.ClientVersion { VersionHash = Array.Empty<byte>() });
            var version = await WaitFor<ServerPackets.ClientVersion>();
            Console.WriteLine($"[Test] ClientVersion result: {version.Result} (1 = accepted)");

            // create account
            Send(stream, new ClientPackets.NewAccount
            {
                AccountID = AccountId,
                Password = Password,
                BirthDate = new DateTime(1990, 1, 1),
                UserName = "Mac Tester",
                SecretQuestion = "q",
                SecretAnswer = "a",
                EMailAddress = "test@test.local",
            });
            var newAccount = await WaitFor<ServerPackets.NewAccount>();
            Console.WriteLine($"[Test] NewAccount result: {newAccount.Result} (8 = created, 7 = already exists)");

            // login
            Send(stream, new ClientPackets.Login { AccountID = AccountId, Password = Password });
            var loginSuccess = await WaitFor<ServerPackets.LoginSuccess>();
            Console.WriteLine($"[Test] LoginSuccess, characters on account: {loginSuccess.Characters.Count}");

            int characterIndex;
            if (loginSuccess.Characters.Count == 0)
            {
                Send(stream, new ClientPackets.NewCharacter
                {
                    Name = CharName,
                    Gender = MirGender.Male,
                    Class = MirClass.Warrior,
                });
                var newChar = await WaitFor<ServerPackets.NewCharacterSuccess>();
                characterIndex = newChar.CharInfo.Index;
                Console.WriteLine($"[Test] Created character '{newChar.CharInfo.Name}' index={characterIndex} level={newChar.CharInfo.Level}");
            }
            else
            {
                characterIndex = loginSuccess.Characters[0].Index;
                Console.WriteLine($"[Test] Reusing character '{loginSuccess.Characters[0].Name}' index={characterIndex}");
            }

            // enter the world
            Send(stream, new ClientPackets.StartGame { CharacterIndex = characterIndex });
            var start = await WaitFor<ServerPackets.StartGame>();
            Console.WriteLine($"[Test] StartGame result: {start.Result} (1 = allowed)");

            // let the world stream in for a moment
            var mapInfo = await WaitFor<ServerPackets.MapInformation>();
            Console.WriteLine($"[Test] Entered map '{mapInfo.Title}' (file: {mapInfo.FileName})");

            var userInfo = await WaitFor<ServerPackets.UserInformation>();
            Console.WriteLine($"[Test] Player: name={userInfo.Name} gold={userInfo.Gold} objectID={userInfo.ObjectID}");

            // the local player is built from UserInformation; walk and see the server confirm movement
            Send(stream, new ClientPackets.Walk { Direction = MirDirection.Up });
            var loc1 = await WaitFor<ServerPackets.UserLocation>();
            Console.WriteLine($"[Test] Server confirmed walk: now at x={loc1.Location.X} y={loc1.Location.Y} facing {loc1.Direction}");

            foreach (var dir in new[] { MirDirection.Right, MirDirection.Down, MirDirection.Left })
            {
                Send(stream, new ClientPackets.Walk { Direction = dir });
                await Task.Delay(700);
            }

            // say something
            Send(stream, new ClientPackets.Chat { Message = "Hello from a native macOS Crystal server!" });
            await Task.Delay(1500);

            Console.WriteLine("[Test] === packet counts by type ===");
            var received = new List<Packet>();
            while (Received.TryTake(out var p))
                received.Add(p);
            foreach (var group in received.GroupBy(p => p.GetType().Name).OrderByDescending(g => g.Count()))
                Console.WriteLine($"  {group.Key,-22} x{group.Count()}");

            Console.WriteLine("[Test] SUCCESS: account created, logged in, character entered world, walked and chatted.");
        }

        static void Send(NetworkStream stream, Packet p)
        {
            var bytes = p.GetPacketBytes().ToArray();
            lock (SendLock)
            {
                stream.Write(bytes);
                Console.WriteLine($"[{Elapsed}s SEND] {p.GetType().Name}");
            }
        }

        static double Elapsed => (DateTime.UtcNow - Process.StartUtc).TotalSeconds;

        static void ReadLoop(NetworkStream stream)
        {
            var buffer = new byte[8192];
            var pending = Array.Empty<byte>();

            try
            {
                while (true)
                {
                    var read = stream.Read(buffer, 0, buffer.Length);
                    if (read == 0) { Console.WriteLine("[Test] Server closed connection."); return; }

                    var data = new byte[pending.Length + read];
                    Buffer.BlockCopy(pending, 0, data, 0, pending.Length);
                    Buffer.BlockCopy(buffer, 0, data, pending.Length, read);

                    Packet p;
                    while ((p = Packet.ReceivePacket(data, out data)) != null)
                    {
                        if (p is ServerPackets.KeepAlive ka)
                        {
                            // keep the connection warm
                            // (can't reply here safely; main flow sends enough traffic for this short test)
                        }
                        Console.WriteLine($"[{Elapsed:F1}s Recv] {p.GetType().Name} {Describe(p)}");
                        Received.Add(p);
                    }
                    pending = data;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Test] Read loop ended: " + ex.Message);
            }
        }

        static async Task<T> WaitFor<T>(Func<T, bool> predicate = null, int timeoutSeconds = 20) where T : Packet
        {
            var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            while (DateTime.UtcNow < deadline)
            {
                // drain the shared queue into a local list first
                var stash = new List<Packet>();
                while (Received.TryTake(out var p))
                {
                    if (p is T match && (predicate == null || predicate(match))) return match;
                    stash.Add(p);
                }
                foreach (var p in stash) Received.Add(p);
                await Task.Delay(50);
            }
            throw new TimeoutException($"Timed out waiting for {typeof(T).Name}");
        }

        static string Describe(Packet p)
        {
            var sb = new StringBuilder();
            foreach (var f in p.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Take(6))
            {
                var v = f.GetValue(p);
                var text = v switch
                {
                    null => "null",
                    IEnumerable<object> e => "[" + string.Join(",", e.Take(3)) + "]",
                    _ => v.ToString(),
                };
                if (text.Length > 60) text = text[..60] + "...";
                sb.Append($"{f.Name}={text} ");
            }
            return sb.ToString();
        }
    }
}
