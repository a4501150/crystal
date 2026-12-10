#nullable enable

namespace Server.MirPersistence
{
    /// <summary>
    /// TiDB-compatible InnoDB (utf8mb4) DDL for the MySQL 8.4 persistence layer.
    /// Every statement is idempotent (<c>CREATE TABLE IF NOT EXISTS</c>) so it can be
    /// re-run against an existing local MySQL 8.4 server or a TiDB cluster.
    /// </summary>
    public static class MySqlSchema
    {
        // server_counter keys (mirrors Envir's persisted counters).
        public const string CounterNextAccountId = "NextAccountID";
        public const string CounterNextCharacterId = "NextCharacterID";
        public const string CounterNextUserItemId = "NextUserItemID";
        public const string CounterNextAuctionId = "NextAuctionID";
        public const string CounterNextMailId = "NextMailID";
        public const string CounterNextGuildId = "NextGuildID";
        public const string CounterNextHeroId = "NextHeroID";

        /// <summary>
        /// Ordered DDL statements. All tables are plain InnoDB row tables with
        /// LONGBLOB payloads holding the binary <c>.Save(BinaryWriter)</c> snapshots,
        /// which keeps them 100% compatible with both MySQL 8.4 and TiDB.
        /// </summary>
        public static readonly string[] CreateTableStatements =
        {
            """
            CREATE TABLE IF NOT EXISTS server_counters (
                counter_key VARCHAR(64) NOT NULL,
                counter_value BIGINT UNSIGNED NOT NULL,
                PRIMARY KEY (counter_key)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS accounts (
                account_index INT NOT NULL,
                account_id VARCHAR(64) NOT NULL,
                banned TINYINT(1) NOT NULL,
                gold INT UNSIGNED NOT NULL,
                credit INT UNSIGNED NOT NULL,
                payload LONGBLOB NOT NULL,
                updated_utc DATETIME(3) NOT NULL,
                PRIMARY KEY (account_index),
                UNIQUE KEY uk_accounts_account_id (account_id)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS characters (
                char_index INT NOT NULL,
                account_index INT NOT NULL,
                char_name VARCHAR(64) NOT NULL,
                deleted TINYINT(1) NOT NULL,
                level SMALLINT UNSIGNED NOT NULL,
                map_index INT NOT NULL,
                x INT NOT NULL,
                y INT NOT NULL,
                payload LONGBLOB NOT NULL,
                updated_utc DATETIME(3) NOT NULL,
                PRIMARY KEY (char_index),
                KEY idx_characters_account (account_index),
                KEY idx_characters_name (char_name)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS guilds (
                guild_index INT NOT NULL,
                guild_name VARCHAR(64) NOT NULL,
                payload LONGBLOB NOT NULL,
                updated_utc DATETIME(3) NOT NULL,
                PRIMARY KEY (guild_index),
                UNIQUE KEY uk_guilds_name (guild_name)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS auctions (
                auction_id BIGINT UNSIGNED NOT NULL,
                seller_index INT NOT NULL,
                buyer_index INT NOT NULL,
                sold TINYINT(1) NOT NULL,
                expired TINYINT(1) NOT NULL,
                payload LONGBLOB NOT NULL,
                updated_utc DATETIME(3) NOT NULL,
                PRIMARY KEY (auction_id),
                KEY idx_auctions_seller (seller_index)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS heroes (
                hero_index INT NOT NULL,
                payload LONGBLOB NOT NULL,
                updated_utc DATETIME(3) NOT NULL,
                PRIMARY KEY (hero_index)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS conquests (
                conquest_index INT NOT NULL,
                payload LONGBLOB NOT NULL,
                updated_utc DATETIME(3) NOT NULL,
                PRIMARY KEY (conquest_index)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS npc_goods (
                npc_index INT NOT NULL,
                payload LONGBLOB NOT NULL,
                updated_utc DATETIME(3) NOT NULL,
                PRIMARY KEY (npc_index)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS saved_spawns (
                respawn_index INT NOT NULL,
                payload LONGBLOB NOT NULL,
                updated_utc DATETIME(3) NOT NULL,
                PRIMARY KEY (respawn_index)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS gameshop_log (
                item_index INT NOT NULL,
                count INT NOT NULL,
                PRIMARY KEY (item_index)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,

            """
            CREATE TABLE IF NOT EXISTS economy_tx_log (
                tx_id VARCHAR(64) NOT NULL,
                kind VARCHAR(32) NOT NULL,
                actor_char_index INT NOT NULL,
                status VARCHAR(16) NOT NULL,
                payload LONGBLOB NOT NULL,
                created_utc DATETIME(3) NOT NULL,
                PRIMARY KEY (tx_id)
            ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4
            """,
        };
    }
}
