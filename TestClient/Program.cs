using System.Diagnostics;
using Client.Core;
using Client.Core.State;

namespace TestClient;

internal static class Program
{
    private const string Host = "127.0.0.1";
    private const int Port = 7000;
    private const string AccountId = "mactest1";
    private const string Password = "test1234";

    private static async Task<int> Main(string[] args)
    {
        var sw = Stopwatch.StartNew();
        using var session = ClientSessionFactory.Create(initialLanguage: "English");

        session.SystemNotice += msg => Console.WriteLine($"[Notice] {msg}");
        session.ChatReceived += c => Console.WriteLine($"[Chat:{c.Type}] {c.Message}");
        session.MapChanged += (id, title) => Console.WriteLine($"[Map] Entered '{title}' (index={id})");

        Console.WriteLine($"[TestClient/Client.Core] Connecting to {Host}:{Port} ...");
        session.Connect(Host, Port);

        await WaitUntil(session, sw, () => session.Stage == SessionStage.Login, 15000, "Login stage");
        Console.WriteLine("[TestClient] Handshake accepted -> Login stage");

        session.Login(AccountId, Password);
        await WaitUntil(session, sw, () => session.Stage == SessionStage.Select, 15000, "Select stage");
        Console.WriteLine($"[TestClient] Logged in. Characters: {session.Player.Characters.Count}");

        if (session.Player.Characters.Count == 0)
        {
            string charName = "MacT" + Random.Shared.Next(1000, 9999);
            session.CreateCharacter(charName, MirGender.Male, MirClass.Warrior);
            await WaitUntil(session, sw, () => session.Player.Characters.Count > 0, 15000, "NewCharacterSuccess");
        }

        var chosen = session.Player.Characters[0];
        Console.WriteLine($"[TestClient] Entering world as '{chosen.Name}' (index={chosen.Index})");
        session.StartGame(chosen.Index);

        await WaitUntil(session, sw, () => session.Stage == SessionStage.InGame && session.Player.ObjectId != 0, 20000, "InGame + UserInformation");
        Console.WriteLine($"[TestClient] In world: player={session.Player.Name} map={session.World.MapTitle} loc={session.Player.Location} gold={session.Player.Gold}");

        foreach (var dir in new[] { MirDirection.Up, MirDirection.Right, MirDirection.Down, MirDirection.Left })
        {
            session.Walk(dir);
            await Pump(session, sw, 650);
        }

        session.SendChat("Hello from headless Client.Core!");
        await Pump(session, sw, 1000);

        Console.WriteLine($"[TestClient] SUCCESS: location={session.Player.Location}, entities={session.World.Entities.Count}, chat={session.ChatHistory.Count}");
        session.LogOut();
        await Pump(session, sw, 500);
        return 0;
    }

    private static async Task WaitUntil(ClientSession session, Stopwatch sw, Func<bool> condition, int timeoutMs, string label)
    {
        long deadline = sw.ElapsedMilliseconds + timeoutMs;
        while (sw.ElapsedMilliseconds < deadline)
        {
            session.Tick(sw.ElapsedMilliseconds);
            if (condition()) return;
            await Task.Delay(25);
        }
        throw new TimeoutException($"Timed out waiting for {label} (stage={session.Stage}, status='{session.StatusMessage}')");
    }

    private static async Task Pump(ClientSession session, Stopwatch sw, int durationMs)
    {
        long until = sw.ElapsedMilliseconds + durationMs;
        while (sw.ElapsedMilliseconds < until)
        {
            session.Tick(sw.ElapsedMilliseconds);
            await Task.Delay(25);
        }
    }
}
