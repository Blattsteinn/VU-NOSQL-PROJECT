using System.Text.Json;
using System.Text.Json.Serialization;
using Chess.Api.Infrastructure;
using Chess.Api.Common;

using Chess.Api.Features.Auth;
using Chess.Api.Features.Challenges;
using Chess.Api.Features.Games;
using Chess.Api.Features.Openings;
using Chess.Api.Features.Profiles;
using Chess.Api.Features.Puzzles;
using Chess.Api.Features.Reports;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddMongo(builder.Configuration);
builder.Services.AddRedis(builder.Configuration);
builder.Services.AddClickHouse(builder.Configuration);

builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddScoped<ChallengeService>();
builder.Services.AddScoped<GameService>();
builder.Services.AddScoped<OpeningService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<PuzzleService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddSingleton<GameStore>();
builder.Services.AddHostedService<GameDeadlinesWorker>();
builder.Services.AddSingleton<ClickHouseEventQueue>();
builder.Services.AddHostedService<ClickHouseEventWriter>();

builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)))
    .AddStackExchangeRedis(builder.Configuration.GetConnectionString("Redis")!);

builder.Services.AddAuthentication(SessionAuthHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, SessionAuthHandler>(SessionAuthHandler.SchemeName, null);
builder.Services.AddAuthorization();

var app = builder.Build();

await AuthService.CreateIndexesAsync(app.Services.GetRequiredService<IMongoDatabase>());
await GameService.CreateIndexesAsync(app.Services.GetRequiredService<IMongoDatabase>());
await PuzzleService.CreateIndexesAsync(app.Services.GetRequiredService<IMongoDatabase>());
await ReportTables.CreateAsync(app.Services.GetRequiredService<ClickHouseClient>());

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<PlayHub>("/hubs/play");
app.Run();