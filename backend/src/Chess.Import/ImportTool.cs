using Chess.Api.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Chess.Import;

public static class ImportTool
{
    private const string Usage = "Usage: dotnet run --project backend/src/Chess.Import -- puzzles <path to lichess_db_puzzle.csv> <count>";

    public static async Task<int> Main(string[] args)
    {
        var argsAreValid = args.Length == 3 && args[0] == "puzzles" && int.TryParse(args[2], out _);
        if (!argsAreValid)
        {
            Console.WriteLine(Usage);
            return 1;
        }

        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .Build();

        // AddMongo from the API, so imported documents use the same conventions (camelCase fields)
        var db = new ServiceCollection()
            .AddMongo(config)
            .BuildServiceProvider()
            .GetRequiredService<IMongoDatabase>();

        await PuzzleImport.RunAsync(db, args[1], int.Parse(args[2]));
        return 0;
    }
}
