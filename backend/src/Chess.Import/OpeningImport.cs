using Chess.Api.Features.Openings;
using MongoDB.Driver;

namespace Chess.Import;

public static class OpeningImport
{
    private static readonly string[] Files = ["a.tsv", "b.tsv", "c.tsv", "d.tsv", "e.tsv"];

    public static async Task RunAsync(IMongoDatabase db, string directory)
    {
        var openingsByPosition = new Dictionary<string, Opening>();
        var skipped = 0;

        foreach (var file in Files)
        {
            var rows = File.ReadLines(Path.Combine(directory, file)).Where(line => !IsHeader(line));

            foreach (var row in rows)
            {
                var opening = TryParseRow(row);
                if (opening is null)
                {
                    skipped++;
                    continue;
                }

                // several lines can reach the same position; the last one read wins
                openingsByPosition[opening.Position] = opening;
            }
        }

        var openings = db.GetCollection<Opening>("openings");
        var writes = openingsByPosition.Values.Select(opening =>
            new ReplaceOneModel<Opening>(Builders<Opening>.Filter.Eq(o => o.Position, opening.Position), opening) { IsUpsert = true });
        await openings.BulkWriteAsync(writes, new BulkWriteOptions { IsOrdered = false });

        Console.WriteLine($"Done: {openingsByPosition.Count} openings, {skipped} skipped");
    }

    private static bool IsHeader(string line) => line.StartsWith("eco\t");

    // "B06	Modern Defense: Norwegian Defense	1. e4 g6 2. d4 Nf6" -> the position after Nf6;
    // null if a move can't be played
    private static Opening? TryParseRow(string row)
    {
        var fields = row.Split('\t');
        var board = new ChessBoard();

        var sanMoves = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(token => !IsMoveNumber(token));
        foreach (var san in sanMoves)
        {
            try
            {
                if (!board.Move(san))
                    return null;
            }
            catch (ChessException)
            {
                return null;
            }
        }

        return new Opening { Position = OpeningService.PositionKey(board), Eco = fields[0], Name = fields[1] };
    }

    private static bool IsMoveNumber(string token) => token.EndsWith('.');
}
