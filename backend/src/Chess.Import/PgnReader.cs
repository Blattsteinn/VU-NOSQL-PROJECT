namespace Chess.Import;

public record PgnGame(Dictionary<string, string> Headers, string MoveText, string Pgn);

public static class PgnReader
{
    // a game is a block of [Header "value"] lines, a blank line, the move text, then a blank line
    public static IEnumerable<PgnGame> ReadGames(string path)
    {
        var headers = new Dictionary<string, string>();
        var lines = new List<string>();
        var moveText = "";

        foreach (var line in File.ReadLines(path))
        {
            var isHeader = line.StartsWith('[');
            var isBlank = line.Trim().Length == 0;

            if (isHeader)
            {
                var (name, value) = ParseHeader(line);
                headers[name] = value;
            }
            else if (!isBlank)
            {
                moveText += (moveText.Length > 0 ? " " : "") + line;
            }

            lines.Add(line);

            var gameIsComplete = isBlank && moveText.Length > 0;
            if (gameIsComplete)
            {
                yield return new PgnGame(headers, moveText, string.Join("\n", lines).Trim());
                headers = new Dictionary<string, string>();
                lines = [];
                moveText = "";
            }
        }
    }

    // [WhiteElo "1500"] -> ("WhiteElo", "1500")
    private static (string Name, string Value) ParseHeader(string line)
    {
        var space = line.IndexOf(' ');
        var name = line[1..space];
        var value = line[(space + 1)..].TrimEnd(']').Trim('"');

        return (name, value);
    }
}
