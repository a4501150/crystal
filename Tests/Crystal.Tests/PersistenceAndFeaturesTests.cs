using System.IO;
using Server.MirDatabase;
using Server.MirEnvir;
using Shared.Data;
using Xunit;
using C = ClientPackets;
using S = ServerPackets;

namespace Crystal.Tests;

[Collection("PacketStatic")]
public sealed class PersistenceAndFeaturesTests
{
    [Fact]
    public void TitleCatalog_UnlocksMilestonesByReputation()
    {
        Assert.True(TitleCatalog.IsUnlocked("novice", 0));
        Assert.False(TitleCatalog.IsUnlocked("bichon", 50));
        Assert.True(TitleCatalog.IsUnlocked("bichon", 100));
        Assert.True(TitleCatalog.IsUnlocked("woma", 1500));
        Assert.False(TitleCatalog.IsUnlocked("sabuk", 24999));
        Assert.True(TitleCatalog.IsUnlocked("sabuk", 25000));
        Assert.Equal("玛法勇士", TitleCatalog.GetDisplayName("marfa", chinese: true));
        Assert.Equal("Marfa Warrior", TitleCatalog.GetDisplayName("marfa", chinese: false));
    }

    [Fact]
    public void AccountAndCharacterInfo_Version118FieldsRoundTrip()
    {
        int prevLoadVer = Envir.LoadVersion;
        try
        {
            var acc = new AccountInfo
            {
                Index = 42,
                AccountID = "v118test",
                Gold = 500_000,
                Credit = 1_200,
                StorageGold = 888_888,
            };
            var ch = new CharacterInfo
            {
                Index = 7,
                Name = "TestHero",
                Level = 35,
                Class = MirClass.Warrior,
                Gender = MirGender.Male,
                CreationIP = "127.0.0.1",
                CreationDate = DateTime.UtcNow,
                LastLoginDate = DateTime.UtcNow,
                HideHelmet = true,
                Reputation = 1650,
                ActiveTitle = "woma",
                Heroes = new HeroInfo[1],
                AccountInfo = acc,
            };
            acc.Characters.Add(ch);

            byte[] blob;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                acc.Save(bw);
                blob = ms.ToArray();
            }

            Envir.LoadVersion = Envir.Version;
            AccountInfo loaded;
            using (var ms = new MemoryStream(blob))
            using (var br = new BinaryReader(ms))
            {
                loaded = new AccountInfo(br);
            }

            Assert.Equal((uint)888_888, loaded.StorageGold);
            Assert.Single(loaded.Characters);
            Assert.True(loaded.Characters[0].HideHelmet);
            Assert.Equal(1650, loaded.Characters[0].Reputation);
            Assert.Equal("woma", loaded.Characters[0].ActiveTitle);
        }
        finally
        {
            Envir.LoadVersion = prevLoadVer;
        }
    }

    [Fact]
    public void NewQoLPackets_SerializeAndDeserializeRoundTrip()
    {
        Packet RoundTrip(Packet src, bool isClient)
        {
            bool prev = Packet.IsServer;
            try
            {
                Packet.IsServer = isClient;
                byte[] raw = src.GetPacketBytes().ToArray();
                Packet parsed = Packet.ReceivePacket(raw, out byte[] extra);
                Assert.NotNull(parsed);
                Assert.Empty(extra);
                return parsed;
            }
            finally
            {
                Packet.IsServer = prev;
            }
        }

        var sgc = (C.StorageGoldChange)RoundTrip(new C.StorageGoldChange { Deposit = true, Amount = 12345 }, isClient: true);
        Assert.True(sgc.Deposit);
        Assert.Equal((uint)12345, sgc.Amount);

        var thh = (C.ToggleHideHelmet)RoundTrip(new C.ToggleHideHelmet { Hide = true }, isClient: true);
        Assert.True(thh.Hide);

        var rep = (C.RepairAllItems)RoundTrip(new C.RepairAllItems { Special = true }, isClient: true);
        Assert.True(rep.Special);

        var ttl = (C.SetActiveTitle)RoundTrip(new C.SetActiveTitle { TitleId = "marfa" }, isClient: true);
        Assert.Equal("marfa", ttl.TitleId);

        Assert.IsType<C.SortInventory>(RoundTrip(new C.SortInventory(), isClient: true));
        Assert.IsType<C.SortStorage>(RoundTrip(new C.SortStorage(), isClient: true));
        Assert.IsType<C.CollectAllMail>(RoundTrip(new C.CollectAllMail(), isClient: true));
        Assert.IsType<C.DeleteReadMail>(RoundTrip(new C.DeleteReadMail(), isClient: true));

        var sgOut = (S.StorageGoldChanged)RoundTrip(new S.StorageGoldChanged { StorageGold = 99999 }, isClient: false);
        Assert.Equal((uint)99999, sgOut.StorageGold);

        var hhOut = (S.HideHelmetChanged)RoundTrip(new S.HideHelmetChanged { ObjectID = 55, HideHelmet = true }, isClient: false);
        Assert.Equal((uint)55, hhOut.ObjectID);
        Assert.True(hhOut.HideHelmet);

        var repOut = (S.ReputationInfo)RoundTrip(new S.ReputationInfo { Reputation = 4200, ActiveTitle = "crimson" }, isClient: false);
        Assert.Equal(4200, repOut.Reputation);
        Assert.Equal("crimson", repOut.ActiveTitle);
    }
}
