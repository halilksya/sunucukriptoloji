using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.OpenApi;
using CryptoRelayServer.Auth;
using CryptoRelayServer.Controllers;
using CryptoRelayServer.Crypto;
using CryptoRelayServer.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5050", "https://0.0.0.0:5051");

builder.Services.AddControllers(options => options.Filters.Add(new AuthorizeFilter()))
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "/api/auth/login yanıtındaki token"
    });
    
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("bearer", document)] = []
    });
});

builder.Services.AddSingleton<IAes, StdAes>();
builder.Services.AddSingleton<PayloadCipher>();
builder.Services.AddSingleton<SessionService>();
builder.Services.AddSingleton<MessageStore>();
builder.Services.AddSingleton<FileStorageService>();
builder.Services.AddSingleton<AccountService>();
builder.Services.AddSingleton<KeyExchangeService>();

builder.Services.AddAuthentication(TokenAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, TokenAuthenticationHandler>(TokenAuthenticationHandler.SchemeName, null);
builder.Services.AddAuthorization();

// Web arayüzü HTTP'den (5050) açılır, kayıt ve giriş isteklerini HTTPS'e (5051) gönderir.
builder.Services.AddCors(options => options.AddPolicy(AuthController.WebClientPolicy, policy => policy
    .SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri) && uri is { Scheme: "http", Port: 5050 })
    .WithMethods("POST")
    .WithHeaders("Content-Type")));

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();