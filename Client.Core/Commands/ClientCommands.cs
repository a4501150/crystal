using Client.Core.Net;
using C = ClientPackets;

namespace Client.Core.Commands;

/// <summary>
/// Strongly-typed send helpers for all core client → server packets.
/// Packets are queued on the transport; the transport flushes them on its next drain.
/// </summary>
public sealed class ClientCommands
{
    private readonly IGameTransport _transport;

    public ClientCommands(IGameTransport transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    /// <summary>
    /// Object id of the local player. Required by <see cref="C.Magic"/> so the server can
    /// route the cast to the hero when the hero performs it; updated by the session when
    /// <c>ServerPackets.UserInformation</c> arrives.
    /// </summary>
    public uint LocalObjectId { get; set; }

    private void Send(Packet packet) => _transport.Enqueue(packet);

    // ---------------------------------------------------------------- handshake / auth

    public void SendClientVersion(byte[]? hash = null) =>
        Send(new C.ClientVersion { VersionHash = hash ?? Array.Empty<byte>() });

    public void SendLogin(string accountId, string password) =>
        Send(new C.Login { AccountID = accountId, Password = password });

    public void SendNewAccount(string accountId, string password, string email, string userName, string secretQuestion, string secretAnswer) =>
        Send(new C.NewAccount
        {
            AccountID = accountId,
            Password = password,
            BirthDate = DateTime.Today,
            UserName = userName,
            SecretQuestion = secretQuestion,
            SecretAnswer = secretAnswer,
            EMailAddress = email,
        });

    public void SendNewCharacter(string name, MirGender gender, MirClass mirClass) =>
        Send(new C.NewCharacter { Name = name, Gender = gender, Class = mirClass });

    public void SendDeleteCharacter(int characterIndex) =>
        Send(new C.DeleteCharacter { CharacterIndex = characterIndex });

    public void SendStartGame(int characterIndex) =>
        Send(new C.StartGame { CharacterIndex = characterIndex });

    public void SendLogOut() => Send(new C.LogOut());

    // ---------------------------------------------------------------- movement / combat

    public void SendTurn(MirDirection dir) => Send(new C.Turn { Direction = dir });

    public void SendWalk(MirDirection dir) => Send(new C.Walk { Direction = dir });

    public void SendRun(MirDirection dir) => Send(new C.Run { Direction = dir });

    public void SendAttack(MirDirection dir, Spell spell = Spell.None) =>
        Send(new C.Attack { Direction = dir, Spell = spell });

    public void SendMagic(Spell spell, MirDirection dir, CorePoint location, uint targetId, bool spellTargetLock = false) =>
        Send(new C.Magic
        {
            ObjectID = LocalObjectId,
            Spell = spell,
            Direction = dir,
            TargetID = targetId,
            Location = new System.Drawing.Point(location.X, location.Y),
            SpellTargetLock = spellTargetLock,
        });

    public void SendPickUp() => Send(new C.PickUp());

    public void SendTownRevive() => Send(new C.TownRevive());

    // ---------------------------------------------------------------- chat / modes

    public void SendChat(string message) =>
        Send(new C.Chat { Message = message, LinkedItems = new List<ChatItem>() });

    public void SendChangeAMode(AttackMode mode) => Send(new C.ChangeAMode { Mode = mode });

    public void SendChangePMode(PetMode mode) => Send(new C.ChangePMode { Mode = mode });

    // ---------------------------------------------------------------- inventory

    public void SendMoveItem(MirGridType grid, int from, int to) =>
        Send(new C.MoveItem { Grid = grid, From = from, To = to });

    public void SendEquipItem(MirGridType grid, ulong uniqueId, int to) =>
        Send(new C.EquipItem { Grid = grid, UniqueID = uniqueId, To = to });

    public void SendRemoveItem(MirGridType grid, ulong uniqueId, int to) =>
        Send(new C.RemoveItem { Grid = grid, UniqueID = uniqueId, To = to });

    public void SendUseItem(ulong uniqueId, MirGridType grid = MirGridType.Inventory) =>
        Send(new C.UseItem { UniqueID = uniqueId, Grid = grid });

    public void SendDropItem(ulong uniqueId, ushort count) =>
        Send(new C.DropItem { UniqueID = uniqueId, Count = count, HeroInventory = false });

    // ---------------------------------------------------------------- npc / shop

    public void SendClickNpc(uint objectId) =>
        Send(new C.CallNPC { ObjectID = objectId, Key = "[@Main]" });

    public void SendCallNpc(uint objectId, string key) =>
        Send(new C.CallNPC { ObjectID = objectId, Key = key });

    public void SendBuyItem(ulong uniqueId, ushort count, PanelType type) =>
        Send(new C.BuyItem { ItemIndex = uniqueId, Count = count, Type = type });

    public void SendTeleportToNpc(int npcIndex) =>
        Send(new C.TeleportToNPC { ObjectID = (uint)npcIndex });

    // ---------------------------------------------------------------- catalogs / navigation

    public void SendRequestMapInfo(int mapIndex) =>
        Send(new C.RequestMapInfo { MapIndex = mapIndex });

    public void SendRequestWorldNavGraph() => Send(new C.RequestWorldNavGraph());

    public void SendSetLanguage(string language) =>
        Send(new C.SetLanguage { Language = language });

    // ---------------------------------------------------------------- group

    public void SendSwitchGroup(bool allow) => Send(new C.SwitchGroup { AllowGroup = allow });

    public void SendAddMember(string name) => Send(new C.AddMember { Name = name });

    public void SendDelMember(string name) => Send(new C.DelMember { Name = name });

    public void SendGroupInvite(bool accept) => Send(new C.GroupInvite { AcceptInvite = accept });

    // ---------------------------------------------------------------- trade

    public void SendTradeRequest() => Send(new C.TradeRequest());

    public void SendTradeReply(bool accept) => Send(new C.TradeReply { AcceptInvite = accept });

    public void SendTradeGold(uint amount) => Send(new C.TradeGold { Amount = amount });

    public void SendTradeConfirm(bool locked) => Send(new C.TradeConfirm { Locked = locked });

    public void SendTradeCancel() => Send(new C.TradeCancel());

    // ---------------------------------------------------------------- market

    public void SendMarketRefresh() => Send(new C.MarketRefresh());

    public void SendMarketSearch(string match, ItemType type, bool userMode) =>
        Send(new C.MarketSearch
        {
            Match = match,
            Type = type,
            Usermode = userMode,
            MarketType = MarketPanelType.Market,
        });

    public void SendMarketBuy(ulong auctionId) =>
        Send(new C.MarketBuy { AuctionID = auctionId, BidPrice = 0 });
}
