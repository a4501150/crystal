#nullable enable

using System.Data.Common;
using MySqlConnector;

namespace Server.MirPersistence
{
    /// <summary>
    /// Local MySQL 8.4 / TiDB persistence store. Every write is a parameterized
    /// <c>INSERT INTO ... ON DUPLICATE KEY UPDATE</c> upsert keyed on the record's
    /// primary index, so replaying a dirty record is always idempotent.
    /// </summary>
    public sealed class MySqlPersistenceStore : IPersistenceStore
    {
        private readonly string _connectionString;

        public MySqlPersistenceStore(string connectionString)
        {
            _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        }

        public void Dispose()
        {
            // Connections are opened per operation; nothing persistent to release.
        }

        public async Task EnsureSchemaAsync(CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);

            foreach (var statement in MySqlSchema.CreateTableStatements)
            {
                await using var command = connection.CreateCommand();
                command.CommandText = statement;
                await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        public async Task<bool> HasAnyAccountsAsync(CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT EXISTS(SELECT 1 FROM accounts)";
            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is long value && value > 0;
        }

        public async Task<LoadedWorldState> LoadAllAsync(CancellationToken ct = default)
        {
            var state = new LoadedWorldState();

            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);

            state.Counters = await LoadCountersAsync(connection, ct).ConfigureAwait(false);

            await using (var command = connection.CreateCommand())
            {
                command.CommandText =
                    "SELECT account_index, account_id, banned, gold, credit, payload FROM accounts";
                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    state.Accounts.Add(new AccountRecord(
                        reader.GetInt32(0),
                        reader.GetString(1),
                        reader.GetBoolean(2),
                        reader.GetUInt32(3),
                        reader.GetUInt32(4),
                        reader.GetFieldValue<byte[]>(5)));
                }
            }

            await using (var command = connection.CreateCommand())
            {
                command.CommandText =
                    "SELECT char_index, account_index, char_name, deleted, level, map_index, x, y, payload FROM characters";
                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    state.Characters.Add(new CharacterRecord(
                        reader.GetInt32(0),
                        reader.GetInt32(1),
                        reader.GetString(2),
                        reader.GetBoolean(3),
                        reader.GetUInt16(4),
                        reader.GetInt32(5),
                        reader.GetInt32(6),
                        reader.GetInt32(7),
                        reader.GetFieldValue<byte[]>(8)));
                }
            }

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT guild_index, guild_name, payload FROM guilds";
                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    state.Guilds.Add(new GuildRecord(
                        reader.GetInt32(0),
                        reader.GetString(1),
                        reader.GetFieldValue<byte[]>(2)));
                }
            }

            await using (var command = connection.CreateCommand())
            {
                command.CommandText =
                    "SELECT auction_id, seller_index, buyer_index, sold, expired, payload FROM auctions";
                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    state.Auctions.Add(new AuctionRecord(
                        reader.GetUInt64(0),
                        reader.GetInt32(1),
                        reader.GetInt32(2),
                        reader.GetBoolean(3),
                        reader.GetBoolean(4),
                        reader.GetFieldValue<byte[]>(5)));
                }
            }

            state.Heroes.AddRange(await LoadIndexedBlobsAsync(
                connection, "SELECT hero_index, payload FROM heroes", ct).ConfigureAwait(false));
            state.Conquests.AddRange(await LoadIndexedBlobsAsync(
                connection, "SELECT conquest_index, payload FROM conquests", ct).ConfigureAwait(false));
            state.NpcGoods.AddRange(await LoadIndexedBlobsAsync(
                connection, "SELECT npc_index, payload FROM npc_goods", ct).ConfigureAwait(false));
            state.SavedSpawns.AddRange(await LoadIndexedBlobsAsync(
                connection, "SELECT respawn_index, payload FROM saved_spawns", ct).ConfigureAwait(false));

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT item_index, count FROM gameshop_log";
                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    state.GameshopLog[reader.GetInt32(0)] = reader.GetInt32(1);
                }
            }

            return state;
        }

        public async Task SaveCountersAsync(PersistenceCounters counters, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertCountersCoreAsync(connection, null, counters, ct).ConfigureAwait(false);
        }

        public async Task UpsertAccountAsync(AccountRecord account, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertAccountCoreAsync(connection, null, account, ct).ConfigureAwait(false);
        }

        public async Task UpsertCharacterAsync(CharacterRecord character, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertCharacterCoreAsync(connection, null, character, ct).ConfigureAwait(false);
        }

        public async Task UpsertGuildAsync(GuildRecord guild, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertGuildCoreAsync(connection, null, guild, ct).ConfigureAwait(false);
        }

        public async Task DeleteGuildAsync(int guildIndex, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await ExecuteNonQueryAsync(
                connection,
                null,
                "DELETE FROM guilds WHERE guild_index = @guild_index",
                new[] { Parameter("@guild_index", MySqlDbType.Int32, guildIndex) },
                ct).ConfigureAwait(false);
        }

        public async Task UpsertAuctionAsync(AuctionRecord auction, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertAuctionCoreAsync(connection, null, auction, ct).ConfigureAwait(false);
        }

        public async Task DeleteAuctionAsync(ulong auctionId, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await ExecuteNonQueryAsync(
                connection,
                null,
                "DELETE FROM auctions WHERE auction_id = @auction_id",
                new[] { Parameter("@auction_id", MySqlDbType.UInt64, auctionId) },
                ct).ConfigureAwait(false);
        }

        public async Task UpsertHeroAsync(IndexedBlobRecord hero, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertIndexedBlobCoreAsync(connection, null, "heroes", "hero_index", hero, ct).ConfigureAwait(false);
        }

        public async Task UpsertConquestAsync(IndexedBlobRecord conquest, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertIndexedBlobCoreAsync(connection, null, "conquests", "conquest_index", conquest, ct).ConfigureAwait(false);
        }

        public async Task UpsertNpcGoodsAsync(IndexedBlobRecord goods, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertIndexedBlobCoreAsync(connection, null, "npc_goods", "npc_index", goods, ct).ConfigureAwait(false);
        }

        public async Task UpsertSavedSpawnAsync(IndexedBlobRecord spawn, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertIndexedBlobCoreAsync(connection, null, "saved_spawns", "respawn_index", spawn, ct).ConfigureAwait(false);
        }

        public async Task UpsertGameshopLogAsync(int itemIndex, int count, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await UpsertGameshopLogCoreAsync(connection, null, itemIndex, count, ct).ConfigureAwait(false);
        }

        public async Task BulkImportAsync(LoadedWorldState state, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await using var transaction = await connection.BeginTransactionAsync(ct).ConfigureAwait(false);

            try
            {
                await UpsertCountersCoreAsync(connection, transaction, state.Counters, ct).ConfigureAwait(false);

                foreach (var account in state.Accounts)
                    await UpsertAccountCoreAsync(connection, transaction, account, ct).ConfigureAwait(false);

                foreach (var character in state.Characters)
                    await UpsertCharacterCoreAsync(connection, transaction, character, ct).ConfigureAwait(false);

                foreach (var guild in state.Guilds)
                    await UpsertGuildCoreAsync(connection, transaction, guild, ct).ConfigureAwait(false);

                foreach (var auction in state.Auctions)
                    await UpsertAuctionCoreAsync(connection, transaction, auction, ct).ConfigureAwait(false);

                foreach (var hero in state.Heroes)
                    await UpsertIndexedBlobCoreAsync(connection, transaction, "heroes", "hero_index", hero, ct).ConfigureAwait(false);

                foreach (var conquest in state.Conquests)
                    await UpsertIndexedBlobCoreAsync(connection, transaction, "conquests", "conquest_index", conquest, ct).ConfigureAwait(false);

                foreach (var goods in state.NpcGoods)
                    await UpsertIndexedBlobCoreAsync(connection, transaction, "npc_goods", "npc_index", goods, ct).ConfigureAwait(false);

                foreach (var spawn in state.SavedSpawns)
                    await UpsertIndexedBlobCoreAsync(connection, transaction, "saved_spawns", "respawn_index", spawn, ct).ConfigureAwait(false);

                foreach (var entry in state.GameshopLog)
                    await UpsertGameshopLogCoreAsync(connection, transaction, entry.Key, entry.Value, ct).ConfigureAwait(false);

                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }

        public async Task<bool> TryCommitEconomyTxAsync(EconomyTxRecord tx, Func<Task>? onBeforeCommit = null, CancellationToken ct = default)
        {
            await using var connection = await OpenConnectionAsync(ct).ConfigureAwait(false);
            await using var transaction = await connection.BeginTransactionAsync(ct).ConfigureAwait(false);

            try
            {
                int affectedRows;
                await using (var command = connection.CreateCommand())
                {
                    command.Transaction = (MySqlTransaction)transaction;
                    command.CommandText =
                        """
                        INSERT IGNORE INTO economy_tx_log
                            (tx_id, kind, actor_char_index, status, payload, created_utc)
                        VALUES
                            (@tx_id, @kind, @actor_char_index, @status, @payload, @created_utc)
                        """;
                    command.Parameters.AddRange(new[]
                    {
                        Parameter("@tx_id", MySqlDbType.VarChar, tx.TxId),
                        Parameter("@kind", MySqlDbType.VarChar, tx.Kind),
                        Parameter("@actor_char_index", MySqlDbType.Int32, tx.ActorCharacterIndex),
                        Parameter("@status", MySqlDbType.VarChar, tx.Status),
                        Parameter("@payload", MySqlDbType.LongBlob, tx.Payload),
                        Parameter("@created_utc", MySqlDbType.DateTime, DateTime.UtcNow),
                    });

                    affectedRows = await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }

                if (affectedRows == 0)
                {
                    // TxId was already committed: this is a duplicate delivery, not an error.
                    await transaction.RollbackAsync(ct).ConfigureAwait(false);
                    return false;
                }

                if (onBeforeCommit != null)
                    await onBeforeCommit().ConfigureAwait(false);

                await transaction.CommitAsync(ct).ConfigureAwait(false);
                return true;
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }

        // ----- core (shared) writers -----

        private static async Task UpsertCountersCoreAsync(
            MySqlConnection connection, DbTransaction? transaction, PersistenceCounters counters, CancellationToken ct)
        {
            var sql = new System.Text.StringBuilder(
                "INSERT INTO server_counters (counter_key, counter_value) VALUES ");

            var keys = new[]
            {
                (MySqlSchema.CounterNextAccountId, (ulong)counters.NextAccountID),
                (MySqlSchema.CounterNextCharacterId, (ulong)counters.NextCharacterID),
                (MySqlSchema.CounterNextUserItemId, counters.NextUserItemID),
                (MySqlSchema.CounterNextAuctionId, counters.NextAuctionID),
                (MySqlSchema.CounterNextMailId, counters.NextMailID),
                (MySqlSchema.CounterNextGuildId, (ulong)counters.NextGuildID),
                (MySqlSchema.CounterNextHeroId, (ulong)counters.NextHeroID),
            };

            var parameters = new MySqlParameter[keys.Length * 2];
            for (var i = 0; i < keys.Length; i++)
            {
                if (i > 0) sql.Append(',');
                sql.Append($"(@key{i}, @value{i})");
                parameters[i * 2] = Parameter($"@key{i}", MySqlDbType.VarChar, keys[i].Item1);
                parameters[i * 2 + 1] = Parameter($"@value{i}", MySqlDbType.UInt64, keys[i].Item2);
            }

            sql.Append(" ON DUPLICATE KEY UPDATE counter_value = VALUES(counter_value)");

            await ExecuteNonQueryAsync(connection, transaction, sql.ToString(), parameters, ct).ConfigureAwait(false);
        }

        private static Task UpsertAccountCoreAsync(
            MySqlConnection connection, DbTransaction? transaction, AccountRecord account, CancellationToken ct)
        {
            return ExecuteNonQueryAsync(
                connection,
                transaction,
                """
                INSERT INTO accounts
                    (account_index, account_id, banned, gold, credit, payload, updated_utc)
                VALUES
                    (@account_index, @account_id, @banned, @gold, @credit, @payload, @updated_utc)
                ON DUPLICATE KEY UPDATE
                    account_id = VALUES(account_id),
                    banned = VALUES(banned),
                    gold = VALUES(gold),
                    credit = VALUES(credit),
                    payload = VALUES(payload),
                    updated_utc = VALUES(updated_utc)
                """,
                new[]
                {
                    Parameter("@account_index", MySqlDbType.Int32, account.AccountIndex),
                    Parameter("@account_id", MySqlDbType.VarChar, account.AccountId),
                    Parameter("@banned", MySqlDbType.Byte, account.Banned),
                    Parameter("@gold", MySqlDbType.UInt32, account.Gold),
                    Parameter("@credit", MySqlDbType.UInt32, account.Credit),
                    Parameter("@payload", MySqlDbType.LongBlob, account.Payload),
                    Parameter("@updated_utc", MySqlDbType.DateTime, DateTime.UtcNow),
                },
                ct);
        }

        private static Task UpsertCharacterCoreAsync(
            MySqlConnection connection, DbTransaction? transaction, CharacterRecord character, CancellationToken ct)
        {
            return ExecuteNonQueryAsync(
                connection,
                transaction,
                """
                INSERT INTO characters
                    (char_index, account_index, char_name, deleted, level, map_index, x, y, payload, updated_utc)
                VALUES
                    (@char_index, @account_index, @char_name, @deleted, @level, @map_index, @x, @y, @payload, @updated_utc)
                ON DUPLICATE KEY UPDATE
                    account_index = VALUES(account_index),
                    char_name = VALUES(char_name),
                    deleted = VALUES(deleted),
                    level = VALUES(level),
                    map_index = VALUES(map_index),
                    x = VALUES(x),
                    y = VALUES(y),
                    payload = VALUES(payload),
                    updated_utc = VALUES(updated_utc)
                """,
                new[]
                {
                    Parameter("@char_index", MySqlDbType.Int32, character.CharacterIndex),
                    Parameter("@account_index", MySqlDbType.Int32, character.AccountIndex),
                    Parameter("@char_name", MySqlDbType.VarChar, character.Name),
                    Parameter("@deleted", MySqlDbType.Byte, character.Deleted),
                    Parameter("@level", MySqlDbType.UInt16, character.Level),
                    Parameter("@map_index", MySqlDbType.Int32, character.MapIndex),
                    Parameter("@x", MySqlDbType.Int32, character.X),
                    Parameter("@y", MySqlDbType.Int32, character.Y),
                    Parameter("@payload", MySqlDbType.LongBlob, character.Payload),
                    Parameter("@updated_utc", MySqlDbType.DateTime, DateTime.UtcNow),
                },
                ct);
        }

        private static Task UpsertGuildCoreAsync(
            MySqlConnection connection, DbTransaction? transaction, GuildRecord guild, CancellationToken ct)
        {
            return ExecuteNonQueryAsync(
                connection,
                transaction,
                """
                INSERT INTO guilds
                    (guild_index, guild_name, payload, updated_utc)
                VALUES
                    (@guild_index, @guild_name, @payload, @updated_utc)
                ON DUPLICATE KEY UPDATE
                    guild_name = VALUES(guild_name),
                    payload = VALUES(payload),
                    updated_utc = VALUES(updated_utc)
                """,
                new[]
                {
                    Parameter("@guild_index", MySqlDbType.Int32, guild.GuildIndex),
                    Parameter("@guild_name", MySqlDbType.VarChar, guild.Name),
                    Parameter("@payload", MySqlDbType.LongBlob, guild.Payload),
                    Parameter("@updated_utc", MySqlDbType.DateTime, DateTime.UtcNow),
                },
                ct);
        }

        private static Task UpsertAuctionCoreAsync(
            MySqlConnection connection, DbTransaction? transaction, AuctionRecord auction, CancellationToken ct)
        {
            return ExecuteNonQueryAsync(
                connection,
                transaction,
                """
                INSERT INTO auctions
                    (auction_id, seller_index, buyer_index, sold, expired, payload, updated_utc)
                VALUES
                    (@auction_id, @seller_index, @buyer_index, @sold, @expired, @payload, @updated_utc)
                ON DUPLICATE KEY UPDATE
                    seller_index = VALUES(seller_index),
                    buyer_index = VALUES(buyer_index),
                    sold = VALUES(sold),
                    expired = VALUES(expired),
                    payload = VALUES(payload),
                    updated_utc = VALUES(updated_utc)
                """,
                new[]
                {
                    Parameter("@auction_id", MySqlDbType.UInt64, auction.AuctionId),
                    Parameter("@seller_index", MySqlDbType.Int32, auction.SellerIndex),
                    Parameter("@buyer_index", MySqlDbType.Int32, auction.BuyerIndex),
                    Parameter("@sold", MySqlDbType.Byte, auction.Sold),
                    Parameter("@expired", MySqlDbType.Byte, auction.Expired),
                    Parameter("@payload", MySqlDbType.LongBlob, auction.Payload),
                    Parameter("@updated_utc", MySqlDbType.DateTime, DateTime.UtcNow),
                },
                ct);
        }

        private static Task UpsertIndexedBlobCoreAsync(
            MySqlConnection connection, DbTransaction? transaction, string table, string indexColumn,
            IndexedBlobRecord record, CancellationToken ct)
        {
            return ExecuteNonQueryAsync(
                connection,
                transaction,
                $"INSERT INTO {table} ({indexColumn}, payload, updated_utc) " +
                $"VALUES (@index, @payload, @updated_utc) " +
                $"ON DUPLICATE KEY UPDATE payload = VALUES(payload), updated_utc = VALUES(updated_utc)",
                new[]
                {
                    Parameter("@index", MySqlDbType.Int32, record.Index),
                    Parameter("@payload", MySqlDbType.LongBlob, record.Payload),
                    Parameter("@updated_utc", MySqlDbType.DateTime, DateTime.UtcNow),
                },
                ct);
        }

        private static Task UpsertGameshopLogCoreAsync(
            MySqlConnection connection, DbTransaction? transaction, int itemIndex, int count, CancellationToken ct)
        {
            return ExecuteNonQueryAsync(
                connection,
                transaction,
                "INSERT INTO gameshop_log (item_index, count) VALUES (@item_index, @count) " +
                "ON DUPLICATE KEY UPDATE count = VALUES(count)",
                new[]
                {
                    Parameter("@item_index", MySqlDbType.Int32, itemIndex),
                    Parameter("@count", MySqlDbType.Int32, count),
                },
                ct);
        }

        // ----- helpers -----

        private async Task<MySqlConnection> OpenConnectionAsync(CancellationToken ct)
        {
            var connection = new MySqlConnection(_connectionString);
            try
            {
                await connection.OpenAsync(ct).ConfigureAwait(false);
                return connection;
            }
            catch
            {
                await connection.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        private static async Task<int> ExecuteNonQueryAsync(
            MySqlConnection connection, DbTransaction? transaction, string sql, MySqlParameter[] parameters, CancellationToken ct)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            if (transaction != null)
                command.Transaction = (MySqlTransaction)transaction;
            if (parameters.Length > 0)
                command.Parameters.AddRange(parameters);

            return await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        private static async Task<PersistenceCounters> LoadCountersAsync(MySqlConnection connection, CancellationToken ct)
        {
            var values = new Dictionary<string, ulong>(StringComparer.Ordinal);

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT counter_key, counter_value FROM server_counters";
                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    values[reader.GetString(0)] = reader.GetUInt64(1);
                }
            }

            static ulong Get(Dictionary<string, ulong> values, string key) =>
                values.TryGetValue(key, out var value) ? value : 0UL;

            return new PersistenceCounters(
                (int)Get(values, MySqlSchema.CounterNextAccountId),
                (int)Get(values, MySqlSchema.CounterNextCharacterId),
                Get(values, MySqlSchema.CounterNextUserItemId),
                Get(values, MySqlSchema.CounterNextAuctionId),
                Get(values, MySqlSchema.CounterNextMailId),
                (int)Get(values, MySqlSchema.CounterNextGuildId),
                (int)Get(values, MySqlSchema.CounterNextHeroId));
        }

        private static async Task<List<IndexedBlobRecord>> LoadIndexedBlobsAsync(
            MySqlConnection connection, string sql, CancellationToken ct)
        {
            var records = new List<IndexedBlobRecord>();

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = sql;
                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    records.Add(new IndexedBlobRecord(reader.GetInt32(0), reader.GetFieldValue<byte[]>(1)));
                }
            }

            return records;
        }

        private static MySqlParameter Parameter(string name, MySqlDbType type, object value) =>
            new(name, type) { Value = value };
    }
}
