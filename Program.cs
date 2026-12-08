using System.Text.Json;
using System.Text.Json.Serialization;
using CryptoRelayServer.Crypto;
using CryptoRelayServer.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5050");

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IAes, StdAes>();
builder.Services.AddSingleton<PayloadCipher>();
builder.Services.AddSingleton<SessionService>();
builder.Services.AddSingleton<MessageStore>();
builder.Services.AddSingleton<FileStorageService>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

app.Run();