#nullable enable

using Server.MirDatabase;
using Server.MirEnvir;
using Server.MirObjects;

namespace Server.MirPersistence
{
    /// <summary>
    /// Bridges the live <see cref="Envir"/> object graph with the persistence layer.
    ///
    /// Every blob produced here starts with an <c>(Envir.Version, Envir.CustomVersion)</c>
    /// header followed by the type's existing <c>.Save(BinaryWriter)</c> output, so each
    /// payload is a self-describing snapshot that deserializes across server versions.
    /// Deserialization temporarily restores the header's versions into
    /// <see cref="Envir.LoadVersion"/>/<see cref="Envir.LoadCustomVersion"/> (saving and
    /// restoring any ambient values) so version-dependent readers behave correctly.
    /// </summary>
    public static class MirStateSerializer
    {
        // ----- serialization -----

        public static byte[] SerializeAccount(AccountInfo account) =>
            SerializeBlob(writer => account.Save(writer));

        public static byte[] SerializeCharacter(CharacterInfo character) =>
            SerializeBlob(writer => character.Save(writer));

        public static byte[] SerializeGuild(GuildInfo guild) =>
            SerializeBlob(writer => guild.Save(writer));

        public static byte[] SerializeAuction(AuctionInfo auction) =>
            SerializeBlob(writer => auction.Save(writer));

        public static byte[] SerializeHero(HeroInfo hero) =>
            SerializeBlob(writer => hero.Save(writer));

        public static byte[] SerializeConquest(ConquestGuildInfo conquest) =>
            SerializeBlob(writer => conquest.Save(writer));

        public static byte[] SerializeSavedSpawn(RespawnSave save) =>
            SerializeBlob(writer => save.Save(writer));

        /// <summary>Serializes an NPC's used-goods list (header + count + UserItems).</summary>
        public static byte[] SerializeNpcGoods(IReadOnlyList<UserItem> goods) =>
            SerializeBlob(writer =>
            {
                writer.Write(goods.Count);
                foreach (var item in goods)
                    item.Save(writer);
            });

        // ----- deserialization -----

        public static AccountInfo DeserializeAccount(byte[] payload)
        {
            using var stream = new MemoryStream(payload);
            using var reader = new BinaryReader(stream);
            var (version, customVersion) = ReadVersionHeader(reader);
            return WithLoadVersions(version, customVersion, () => new AccountInfo(reader));
        }

        public static CharacterInfo DeserializeCharacter(byte[] payload)
        {
            using var stream = new MemoryStream(payload);
            using var reader = new BinaryReader(stream);
            var (version, customVersion) = ReadVersionHeader(reader);
            return new CharacterInfo(reader, version, customVersion);
        }

        public static GuildInfo DeserializeGuild(byte[] payload)
        {
            using var stream = new MemoryStream(payload);
            using var reader = new BinaryReader(stream);
            var (version, customVersion) = ReadVersionHeader(reader);
            return WithLoadVersions(version, customVersion, () => new GuildInfo(reader));
        }

        public static AuctionInfo DeserializeAuction(byte[] payload)
        {
            using var stream = new MemoryStream(payload);
            using var reader = new BinaryReader(stream);
            var (version, customVersion) = ReadVersionHeader(reader);
            return new AuctionInfo(reader, version, customVersion);
        }

        public static HeroInfo DeserializeHero(byte[] payload)
        {
            using var stream = new MemoryStream(payload);
            using var reader = new BinaryReader(stream);
            var (version, customVersion) = ReadVersionHeader(reader);
            return new HeroInfo(reader, version, customVersion);
        }

        public static ConquestGuildInfo DeserializeConquest(byte[] payload)
        {
            using var stream = new MemoryStream(payload);
            using var reader = new BinaryReader(stream);
            var (version, customVersion) = ReadVersionHeader(reader);
            return WithLoadVersions(version, customVersion, () => new ConquestGuildInfo(reader));
        }

        public static RespawnSave DeserializeSavedSpawn(byte[] payload)
        {
            using var stream = new MemoryStream(payload);
            using var reader = new BinaryReader(stream);
            ReadVersionHeader(reader);
            return new RespawnSave(reader);
        }

        /// <summary>Deserializes an NPC used-goods blob back into bound <see cref="UserItem"/>s.</summary>
        public static List<UserItem> DeserializeNpcGoods(byte[] payload)
        {
            using var stream = new MemoryStream(payload);
            using var reader = new BinaryReader(stream);
            var (version, customVersion) = ReadVersionHeader(reader);
            var count = reader.ReadInt32();

            return WithLoadVersions(version, customVersion, () =>
            {
                var items = new List<UserItem>(count);
                for (var i = 0; i < count; i++)
                {
                    var item = new UserItem(reader, version, customVersion);
                    if (Envir.Main.BindItem(item))
                        items.Add(item);
                }
                return items;
            });
        }

        // ----- full-state capture / apply -----

        /// <summary>Captures the complete persistent world state from a live <see cref="Envir"/>.</summary>
        public static LoadedWorldState CaptureFullStateFromEnvir(Envir envir)
        {
            var state = new LoadedWorldState
            {
                Counters = new PersistenceCounters(
                    envir.NextAccountID,
                    envir.NextCharacterID,
                    envir.NextUserItemID,
                    envir.NextAuctionID,
                    envir.NextMailID,
                    envir.NextGuildID,
                    envir.NextHeroID),
            };

            foreach (var account in envir.AccountList)
                state.Accounts.Add(new AccountRecord(
                    account.Index, account.AccountID, account.Banned, account.Gold, account.Credit,
                    SerializeAccount(account)));

            foreach (var character in envir.CharacterList)
                state.Characters.Add(new CharacterRecord(
                    character.Index,
                    character.AccountInfo?.Index ?? 0,
                    character.Name,
                    character.Deleted,
                    character.Level,
                    character.CurrentMapIndex,
                    character.CurrentLocation.X,
                    character.CurrentLocation.Y,
                    SerializeCharacter(character)));

            foreach (var guild in envir.GuildList)
                state.Guilds.Add(new GuildRecord(guild.GuildIndex, guild.Name, SerializeGuild(guild)));

            foreach (var auction in envir.Auctions)
                state.Auctions.Add(new AuctionRecord(
                    auction.AuctionID, auction.SellerIndex, auction.CurrentBuyerIndex,
                    auction.Sold, auction.Expired, SerializeAuction(auction)));

            foreach (var hero in envir.HeroList)
                state.Heroes.Add(new IndexedBlobRecord(hero.Index, SerializeHero(hero)));

            foreach (var conquest in envir.ConquestList)
            {
                if (conquest.Info == null) continue;
                state.Conquests.Add(new IndexedBlobRecord(conquest.Info.Index, SerializeConquest(conquest)));
            }

            foreach (var npc in envir.NPCs)
            {
                if (npc.Info == null || npc.UsedGoods.Count == 0) continue;
                state.NpcGoods.Add(new IndexedBlobRecord(npc.Info.Index, SerializeNpcGoods(npc.UsedGoods)));
            }

            foreach (var respawn in envir.SavedSpawns)
            {
                if (respawn.Info == null) continue;
                var save = new RespawnSave
                {
                    RespawnIndex = respawn.Info.RespawnIndex,
                    NextSpawnTick = respawn.NextSpawnTick,
                    Spawned = respawn.Count >= respawn.Info.Count * envir.SpawnMultiplier,
                };
                state.SavedSpawns.Add(new IndexedBlobRecord(save.RespawnIndex, SerializeSavedSpawn(save)));
            }

            foreach (var entry in envir.GameshopLog)
                state.GameshopLog[entry.Key] = entry.Value;

            return state;
        }

        /// <summary>
        /// Applies a loaded world state back onto <see cref="Envir"/>: counters, accounts,
        /// characters (with <see cref="CharacterInfo.AccountInfo"/> links), auctions (with
        /// seller/buyer bindings and <see cref="AccountInfo.Auctions"/> back-links), guilds,
        /// heroes, conquests, NPC used goods, saved-spawn timers and the gameshop log.
        /// </summary>
        public static void ApplyLoadedStateToEnvir(Envir envir, LoadedWorldState state)
        {
            envir.NextAccountID = state.Counters.NextAccountID;
            envir.NextCharacterID = state.Counters.NextCharacterID;
            envir.NextUserItemID = state.Counters.NextUserItemID;
            envir.NextAuctionID = state.Counters.NextAuctionID;
            envir.NextMailID = state.Counters.NextMailID;
            envir.NextGuildID = state.Counters.NextGuildID;
            envir.NextHeroID = state.Counters.NextHeroID;

            // Accounts + characters (account blobs already contain their characters).
            envir.AccountList.Clear();
            envir.CharacterList.Clear();

            foreach (var record in state.Accounts)
            {
                AccountInfo account;
                try
                {
                    account = DeserializeAccount(record.Payload);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: failed to restore account {record.AccountIndex}: {ex}");
                    continue;
                }

                envir.AccountList.Add(account);

                foreach (var character in account.Characters)
                {
                    if (character == null) continue;
                    character.AccountInfo = account;
                    envir.CharacterList.Add(character);
                }
            }

            // Auctions: clear stale back-links first, then bind items, seller and buyer.
            foreach (var account in envir.AccountList)
                account.Auctions.Clear();

            envir.Auctions.Clear();

            foreach (var record in state.Auctions)
            {
                AuctionInfo auction;
                try
                {
                    auction = DeserializeAuction(record.Payload);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: failed to restore auction {record.AuctionId}: {ex}");
                    continue;
                }

                auction.SellerInfo = envir.GetCharacterInfo(auction.SellerIndex);
                auction.CurrentBuyerInfo = envir.GetCharacterInfo(auction.CurrentBuyerIndex);

                if (!envir.BindItem(auction.Item) || auction.SellerInfo == null)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: skipping auction {record.AuctionId} (unbound item or missing seller {auction.SellerIndex})");
                    continue;
                }

                envir.Auctions.AddLast(auction);
                auction.SellerInfo.AccountInfo.Auctions.AddLast(auction);
            }

            // Guilds.
            envir.GuildList.Clear();
            foreach (var record in state.Guilds)
            {
                GuildInfo guild;
                try
                {
                    guild = DeserializeGuild(record.Payload);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: failed to restore guild {record.GuildIndex}: {ex}");
                    continue;
                }

                envir.GuildList.Add(guild);
            }

            envir.GuildCount = envir.GuildList.Count;

            // Heroes.
            envir.HeroList.Clear();
            foreach (var record in state.Heroes)
            {
                try
                {
                    envir.HeroList.Add(DeserializeHero(record.Payload));
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: failed to restore hero {record.Index}: {ex}");
                }
            }

            // Conquests (bound to their template info; live ConquestObjects are rebuilt by the caller).
            envir.ConquestList.Clear();
            foreach (var record in state.Conquests)
            {
                ConquestGuildInfo conquest;
                try
                {
                    conquest = DeserializeConquest(record.Payload);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: failed to restore conquest {record.Index}: {ex}");
                    continue;
                }

                conquest.Info = envir.ConquestInfoList.FirstOrDefault(c => c.Index == record.Index);
                if (conquest.Info == null)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: skipping conquest {record.Index} (no matching ConquestInfo)");
                    continue;
                }

                envir.ConquestList.Add(conquest);
            }

            // NPC used goods: apply to live NPCs where they exist.
            foreach (var record in state.NpcGoods)
            {
                var npc = envir.NPCs.FirstOrDefault(n => n.Info != null && n.Info.Index == record.Index);
                if (npc == null) continue;

                try
                {
                    npc.UsedGoods = DeserializeNpcGoods(record.Payload);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: failed to restore goods for NPC {record.Index}: {ex}");
                }
            }

            // Saved spawns: restore timers and top-up missing spawns like LoadAccounts does.
            foreach (var record in state.SavedSpawns)
            {
                RespawnSave saved;
                try
                {
                    saved = DeserializeSavedSpawn(record.Payload);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: failed to restore saved spawn {record.Index}: {ex}");
                    continue;
                }

                foreach (var respawn in envir.SavedSpawns)
                {
                    if (respawn.Info == null || respawn.Info.RespawnIndex != saved.RespawnIndex) continue;

                    respawn.NextSpawnTick = saved.NextSpawnTick;

                    if (!saved.Spawned || respawn.Info.Count * envir.SpawnMultiplier <= respawn.Count)
                        continue;

                    var mobCount = respawn.Info.Count * envir.SpawnMultiplier - respawn.Count;
                    for (var i = 0; i < mobCount; i++)
                        respawn.Spawn();
                }
            }

            // Gameshop purchase log.
            envir.GameshopLog.Clear();
            foreach (var entry in state.GameshopLog)
                envir.GameshopLog[entry.Key] = entry.Value;
        }

        // ----- legacy flat-file import -----

        /// <summary>
        /// One-time migration: if the store has no accounts yet and a legacy
        /// <c>Server.MirADB</c> exists, loads the legacy flat-file state (accounts,
        /// guilds, conquests, NPC goods) through Envir's existing loaders, captures it
        /// and bulk-imports it into the store.
        /// </summary>
        public static async Task ImportFromFlatFilesAsync(Envir envir, IPersistenceStore store, CancellationToken ct = default)
        {
            if (await store.HasAnyAccountsAsync(ct).ConfigureAwait(false))
                return;

            if (!File.Exists(Envir.AccountPath))
                return;

            MessageQueue.Instance.Enqueue("Persistence: importing legacy flat-file state into MySQL...");

            envir.LoadAccounts();
            envir.LoadGuilds();
            envir.LoadConquests();

            var state = CaptureFullStateFromEnvir(envir);

            // Legacy NPC goods live in per-NPC .msd files; read them directly (the existing
            // NPCScript.LoadGoods loader needs live script objects) and overlay the results,
            // also feeding any live NPC objects that are already spawned.
            foreach (var goods in ReadLegacyGoodsFiles(envir))
            {
                state.NpcGoods.RemoveAll(record => record.Index == goods.Index);
                state.NpcGoods.Add(goods);
            }

            await store.BulkImportAsync(state, ct).ConfigureAwait(false);

            MessageQueue.Instance.Enqueue(
                $"Persistence: legacy import complete ({state.Accounts.Count} accounts, " +
                $"{state.Characters.Count} characters, {state.Guilds.Count} guilds, " +
                $"{state.Auctions.Count} auctions, {state.Heroes.Count} heroes, " +
                $"{state.Conquests.Count} conquests, {state.NpcGoods.Count} NPC goods, " +
                $"{state.SavedSpawns.Count} saved spawns).");
        }

        /// <summary>
        /// Reads legacy <c>Goods/&lt;npcIndex&gt;.msd</c> files (9999-marker format, mirroring
        /// NPCScript.LoadGoods) into serialized blobs and binds them onto live NPCs.
        /// </summary>
        private static List<IndexedBlobRecord> ReadLegacyGoodsFiles(Envir envir)
        {
            var records = new List<IndexedBlobRecord>();
            var goodsPath = Settings.GoodsPath;

            if (!Directory.Exists(goodsPath))
                return records;

            foreach (var path in Directory.GetFiles(goodsPath, "*.msd"))
            {
                if (!int.TryParse(Path.GetFileNameWithoutExtension(path), out var npcIndex))
                    continue;

                try
                {
                    List<UserItem> items;
                    using (var stream = File.OpenRead(path))
                    using (var reader = new BinaryReader(stream))
                    {
                        var version = reader.ReadInt32();
                        var count = version;
                        var customVersion = Envir.LoadCustomVersion;
                        if (version == 9999)
                        {
                            version = reader.ReadInt32();
                            customVersion = reader.ReadInt32();
                            count = reader.ReadInt32();
                        }
                        else
                        {
                            version = Envir.LoadVersion;
                        }

                        items = new List<UserItem>();
                        for (var i = 0; i < count; i++)
                        {
                            var item = new UserItem(reader, version, customVersion);
                            if (envir.BindItem(item))
                                items.Add(item);
                        }
                    }

                    var npc = envir.NPCs.FirstOrDefault(n => n.Info != null && n.Info.Index == npcIndex);
                    if (npc != null)
                    {
                        npc.UsedGoods.Clear();
                        npc.UsedGoods.AddRange(items);
                    }

                    if (items.Count > 0)
                        records.Add(new IndexedBlobRecord(npcIndex, SerializeNpcGoods(items)));
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue($"Persistence: failed to import goods file {path}: {ex.Message}");
                }
            }

            return records;
        }

        // ----- internals -----

        private static byte[] SerializeBlob(Action<BinaryWriter> write)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);

            writer.Write(Envir.Version);
            writer.Write(Envir.CustomVersion);
            write(writer);
            writer.Flush();

            return stream.ToArray();
        }

        private static (int Version, int CustomVersion) ReadVersionHeader(BinaryReader reader) =>
            (reader.ReadInt32(), reader.ReadInt32());

        /// <summary>
        /// Runs <paramref name="body"/> with <see cref="Envir.LoadVersion"/> /
        /// <see cref="Envir.LoadCustomVersion"/> set from a blob header, restoring the
        /// ambient values afterwards.
        /// </summary>
        private static T WithLoadVersions<T>(int version, int customVersion, Func<T> body)
        {
            var previousVersion = Envir.LoadVersion;
            var previousCustomVersion = Envir.LoadCustomVersion;
            try
            {
                Envir.LoadVersion = version;
                Envir.LoadCustomVersion = customVersion;
                return body();
            }
            finally
            {
                Envir.LoadVersion = previousVersion;
                Envir.LoadCustomVersion = previousCustomVersion;
            }
        }
    }
}
