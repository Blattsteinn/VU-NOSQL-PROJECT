using Chess.Api.Features.Reports;
using Chess.Api.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Chess.Import;

public static class ImportTool
{
    private const string Usage = """
        Usage:
          dotnet run --project backend/src/Chess.Import -- puzzles <path to lichess_db_puzzle.csv> <count>
          dotnet run --project backend/src/Chess.Import -- games <path to lichess .pgn> <count>
          dotnet run --project backend/src/Chess.Import -- seed
        """;

    public static async Task<int> Main(string[] args)
    {
        var argsAreValid = (args.Length == 1 && args[0] == "seed") || args.Length == 3 && (args[0] is "puzzles" or "games") && int.TryParse(args[2], out _);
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
        var services = new ServiceCollection()
            .AddMongo(config)
            .AddClickHouse(config)
            .BuildServiceProvider();
        var db = services.GetRequiredService<IMongoDatabase>();
        var clickHouse = services.GetRequiredService<ClickHouseClient>();

        if (args[0] == "seed")
        {
            await ReportTables.CreateAsync(clickHouse);
            await Seed.RunAsync(db, clickHouse);
            return 0;
        }

        var count = int.Parse(args[2]);
        if (args[0] == "puzzles")
            await PuzzleImport.RunAsync(db, args[1], count);
        else
        {
            await ReportTables.CreateAsync(clickHouse);
            await GameImport.RunAsync(db, clickHouse, args[1], count);
        }

        return 0;
    }
}
