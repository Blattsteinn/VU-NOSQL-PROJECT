using MongoDB.Bson;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;

namespace Chess.Api.Infrastructure;

public static class MongoSetup
{
    public static IServiceCollection AddMongo(this IServiceCollection services, IConfiguration config)
    {
        // Storing fields as camelCase ("passwordHash") and ignoring unknown fields
        ConventionRegistry.Register("default", new ConventionPack
        {
            new CamelCaseElementNameConvention(),
            new IgnoreExtraElementsConvention(true),
            new EnumRepresentationConvention(BsonType.String)
        }, _ => true);

        var client = new MongoClient(config.GetConnectionString("Mongo"));
        var database = client.GetDatabase(config["Mongo:Database"] ?? "chess");

        services.AddSingleton<IMongoClient>(client);
        services.AddSingleton(database);
        return services;
    }
}