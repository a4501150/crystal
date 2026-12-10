using Client.Core.Net;
using Client.Core.Services;
using Client.Core.State;

namespace Client.Core;

public static class ClientSessionFactory
{
    public static ClientSession Create(
        IGameTransport? transport = null,
        string? clientTextDirectory = null,
        string initialLanguage = "English")
    {
        var net = transport ?? new GameConnection();
        var pathFinder = new LocalPathFinder();
        var navigator = new WorldNavigator();
        var targets = new TargetSelectorService();
        var localization = new LocalizationService();

        if (!string.IsNullOrEmpty(clientTextDirectory) && Directory.Exists(clientTextDirectory))
            localization.LoadFromDirectory(clientTextDirectory);

        localization.SetLanguage(initialLanguage, notifyServer: false);

        var session = new ClientSession(net, pathFinder, navigator, targets, localization);
        var autoPilot = new TaskAutoPilot(pathFinder, navigator);

        localization.OnServerSyncRequested = lang =>
        {
            if (session.Transport.IsConnected && session.Stage is SessionStage.Select or SessionStage.InGame)
                session.Commands.SendSetLanguage(lang);
        };

        session.MapChanged += (mapIndex, _) => autoPilot.OnMapChanged(mapIndex);

        session.StartAutoPathCallback = (targetMapIndex, destination) =>
            autoPilot.StartRoute(session.Catalog.WorldNavGraph, session.World, session.Player, targetMapIndex, destination);

        session.StartQuestAutoPilotCallback = questIndex =>
            autoPilot.StartQuest(session.Catalog.WorldNavGraph, session.World, session.Player, session.Catalog, questIndex);

        session.CancelAutoPilotCallback = () => autoPilot.Cancel();

        session.AutoPilotTickCallback = nowMs =>
        {
            if (session.IsLocalMoveBusy)
                return autoPilot.Status;

            var action = autoPilot.Step(session.World, session.Player, nowMs);
            if (action != null)
            {
                switch (action.Kind)
                {
                    case AutoPilotActionKind.Move:
                        session.ExecuteAutoPilotStep(action.Direction, action.Run);
                        break;
                    case AutoPilotActionKind.InteractNpc:
                        if (action.TargetObjectId != 0)
                            session.Commands.SendClickNpc(action.TargetObjectId);
                        break;
                    case AutoPilotActionKind.AttackTarget:
                        if (action.TargetObjectId != 0 && session.World.TryGetEntity(action.TargetObjectId, out var target) && target != null)
                        {
                            var dir = DirectionFromPoints(session.Player.Location, target.Location);
                            session.Attack(dir);
                        }
                        break;
                    case AutoPilotActionKind.TeleportToNpc:
                        if (action.NpcIndex.HasValue)
                            session.Commands.SendTeleportToNpc(action.NpcIndex.Value);
                        break;
                }
            }
            return autoPilot.Status;
        };

        return session;
    }

    private static MirDirection DirectionFromPoints(CorePoint source, CorePoint dest)
    {
        int dx = Math.Sign(dest.X - source.X);
        int dy = Math.Sign(dest.Y - source.Y);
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
}
