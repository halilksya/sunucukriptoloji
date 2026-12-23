using System.Security.Claims;
using System.Text.Encodings.Web;
using CryptoRelayServer.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CryptoRelayServer.Auth;

public sealed class TokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Bearer";
    private const string BearerPrefix = "Bearer ";

    private readonly AccountService accountService;

    public TokenAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory loggerFactory, UrlEncoder urlEncoder, AccountService accountService) : base(options, loggerFactory, urlEncoder)
    {
        this.accountService = accountService;        
    }

    public static string? ReadToken(HttpRequest request)
    {
        string? header = request.Headers.Authorization;

        if(header is null || !header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        return header[BearerPrefix.Length..].Trim();
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? token = ReadToken(Request);

        if(token is null)
            return Task.FromResult(AuthenticateResult.NoResult());

        string? username = accountService.FindUsername(token);

        if(username is null)
            return Task.FromResult(AuthenticateResult.Fail("Geçersiz veya süresi geçmiş bir token"));

        ClaimsIdentity identity = new([new Claim(ClaimTypes.Name, username)], SchemeName);
        AuthenticationTicket ticket = new(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}