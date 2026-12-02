using Chess.Api.Features.Puzzles;
using MongoDB.Driver;

namespace Chess.Import;

public static class PuzzleImport
{
    private const int BatchSize = 1000;

    public static async Task RunAsync(IMongoDatabase db, string csvPath, int count)
    {
        var puzzles = db.GetCollection<Puzzle>("puzzles");
        var batch = new List<Puzzle>();
        var imported = 0;

        var rows = File.ReadLines(csvPath)
            .Where(line => !IsHeader(line))
            .Take(count);

        foreach (var row in rows)
        {
            batch.Add(ParseRow(row));

            var batchIsFull = batch.Count == BatchSize;
            if (batchIsFull)
            {
                await UpsertAsync(puzzles, batch);
                imported += batch.Count;
                batch.Clear();
                Console.WriteLine($"Imported {imported} puzzles");
            }
        }

        var lastBatchHasPuzzles = batch.Count > 0;
        if (lastBatchHasPuzzles)
        {
            await UpsertAsync(puzzles, batch);
            imported += batch.Count;
        }

        Console.WriteLine($"Done: {imported} puzzles");
    }

    private static bool IsHeader(string line) => line.StartsWith("PuzzleId,");
    private static Puzzle ParseRow(string row)
    {
        var fields = row.Split(',');

        return new Puzzle
        {
            Id = fields[0],
            Fen = fields[1],
            Moves = SplitBySpace(fields[2]),
            Rating = int.Parse(fields[3]),
            Themes = SplitBySpace(fields[7])
        };
    }

    private static List<string> SplitBySpace(string field) =>
        field.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();

    private static async Task UpsertAsync(IMongoCollection<Puzzle> puzzles, List<Puzzle> batch)
    {
        var writes = batch.Select(puzzle =>
            new ReplaceOneModel<Puzzle>(Builders<Puzzle>.Filter.Eq(p => p.Id, puzzle.Id), puzzle) { IsUpsert = true });

        await puzzles.BulkWriteAsync(writes, new BulkWriteOptions { IsOrdered = false });
    }
}
