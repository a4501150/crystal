using Client.Core.Net;
using Client.Core.Services;

namespace Client.Core.State;

public interface IClientSession
{
    SessionStage Stage { get; }
    long NowMs { get; }
    string StatusMessage { get; }
    IGameTransport Transport { get; }
    WorldState World { get; }
    PlayerState Player { get; }
    CatalogState Catalog { get; }
    IReadOnlyList<ChatEntry> ChatHistory { get; }
    IReadOnlyList<DamagePopEvent> RecentDamage { get; }
    ITargetSelector Targets { get; }
    ILocalizationService Localization { get; }
    IWorldNavigator Navigator { get; }
    AutoPilotStatus AutoPilot { get; }

    event Action<SessionStage>? StageChanged;
    event Action<ChatEntry>? ChatReceived;
    event Action<DamagePopEvent>? DamageReceived;
    event Action<string>? SystemNotice;
    event Action? StateChanged;
    event Action<int, string>? MapChanged;

    void Connect(string host, int port);
    void Disconnect(string reason = "client requested");
    void Tick(long nowMs);

    void Login(string accountId, string password);
    void CreateAccount(string accountId, string password, string email, string userName, string secretQuestion, string secretAnswer);
    void CreateCharacter(string name, MirGender gender, MirClass mirClass);
    void DeleteCharacter(int characterIndex);
    void StartGame(int characterIndex);
    void LogOut();

    void Turn(MirDirection dir);
    void Walk(MirDirection dir);
    void Run(MirDirection dir);
    bool IsLocalMoveBusy { get; }
    void TownRevive();
    void Attack(MirDirection dir, Spell spell = Spell.None);
    void CastSpell(Spell spell, MirDirection dir, CorePoint targetLocation, uint targetObjectId, bool lockTarget = false);
    uint? EngagedTargetId { get; }
    void EngageTarget(uint objectId);
    void EngageNpc(uint npcObjectId);
    void EngageItem(CorePoint itemLocation);
    void CancelCombat();
    void PickUp();
    void SendChat(string message);
    void ChangeAttackMode(AttackMode mode);
    void CycleAttackMode();
    void MoveItem(MirGridType grid, int from, int to);
    void EquipItem(MirGridType grid, ulong uniqueId, int to);
    void UseItem(ulong uniqueId);
    void DropItem(ulong uniqueId, ushort count);
    void InteractNpc(uint npcObjectId);
    void CallNpc(uint npcObjectId, string key);
    void BuyNpcItem(ulong uniqueId, ushort count = 1);
    void SetLanguage(string language);
    bool StartAutoPath(int targetMapIndex, CorePoint destination);
    bool StartQuestAutoPilot(int questIndex);
    void CancelAutoPilot();
}
