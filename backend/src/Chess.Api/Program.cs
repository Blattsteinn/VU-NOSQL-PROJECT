using Chess.Api.Infrastructure;
using Chess.Api.Common;

using Chess.Api.Features.Auth; 
using Microsoft.AspNetCore.Identity; 
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddMongo(builder.Configuration);
builder.Services.AddRedis(builder.Configuration);

builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddSingleton<SessionStore>();

var app = builder.Build();

await AuthService.CreateIndexesAsync(app.Services.GetRequiredService<IMongoDatabase>());

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.Run();