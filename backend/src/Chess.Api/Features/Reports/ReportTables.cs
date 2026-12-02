using Chess.Api.Infrastructure;

namespace Chess.Api.Features.Reports;

public static class ReportTables
{
    public static async Task CreateAsync(ClickHouseClient clickHouse)
    {
        await clickHouse.CreateDatabaseAsync();

        // one row per finished game
        await clickHouse.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS games
            (
                game_id        String,
                source         LowCardinality(String),
                category       LowCardinality(String),
                white_user_id  String,
                black_user_id  String,
                white_username String,
                black_username String,
                white_elo      Nullable(UInt16),
                black_elo      Nullable(UInt16),
                result         LowCardinality(String),
                termination    LowCardinality(String),
                eco            LowCardinality(String),
                opening        String,
                ply_count      UInt16,
                started_at     DateTime64(3, 'UTC'),
                finished_at    DateTime64(3, 'UTC')
            )
            ENGINE = MergeTree
            ORDER BY (started_at, game_id)
            """);

        // one row per move, with how long the mover thought
        await clickHouse.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS moves
            (
                game_id   String,
                source    LowCardinality(String),
                ply       UInt16,
                uci       String,
                think_ms  UInt32,
                played_at DateTime64(3, 'UTC')
            )
            ENGINE = MergeTree
            ORDER BY (game_id, ply)
            """);

        await clickHouse.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS puzzle_attempts
            (
                user_id      String,
                puzzle_id    String,
                difficulty   LowCardinality(String),
                themes       Array(LowCardinality(String)),
                solved       Bool,
                time_ms      UInt32,
                attempted_at DateTime64(3, 'UTC')
            )
            ENGINE = MergeTree
            ORDER BY (attempted_at, user_id)
            """);

        // each event fills only the columns it has; the rest keep their defaults
        await clickHouse.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS user_events
            (
                event_type LowCardinality(String),
                user_id    String,
                birth_year UInt16 DEFAULT 0,
                game_id    String DEFAULT '',
                session_ms UInt64 DEFAULT 0,
                at         DateTime64(3, 'UTC')
            )
            ENGINE = MergeTree
            ORDER BY (event_type, at)
            """);
    }
}
