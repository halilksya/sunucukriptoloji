using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using CryptoRelayServer.Crypto;
using CryptoRelayServer.Models;
using CryptoRelayServer.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CryptoRelayServer.Auth;

public sealed class TokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Bearer";
    private const string BearerPrefix = "Bearer ";
    private const string EncryptedPrefix = "Encrypted ";
    private const char Separator = ':';

    private readonly AccountService accountService;
    private readonly SessionService sessionService;
    private readonly PayloadCipher payloadCipher;

    public TokenAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory loggerFactory, UrlEncoder urlEncoder, AccountService accountService, SessionService sessionService, PayloadCipher payloadCipher) : base(options, loggerFactory, urlEncoder)
    {
        this.accountService = accountService;
        this.sessionService = sessionService;
        this.payloadCipher = payloadCipher;
    }

    private static AuthenticateResult Success(string username)
    {
        ClaimsIdentity identity = new([new Claim(ClaimTypes.Name, username)], SchemeName);
        AuthenticationTicket ticket = new(new ClaimsPrincipal(identity), SchemeName);

        return AuthenticateResult.Success(ticket);
    }

    private bool RequiresEncryptedToken(string username)
    {
        ClientSession? session = sessionService.Find(username);
        return session is { Mode: SessionMode.Secure, KeyEstablished: true };
    }

    private AuthenticateResult AuthenticateBearer(string token)
    {
        string? username = accountService.FindUsername(token);

        if(username is null)
            return AuthenticateResult.Fail("Geçersiz veya süresi geçmiş bir token");

        if(RequiresEncryptedToken(username))
            return AuthenticateResult.Fail("Güvenli modda token şifreli gönderilmeli");

        return Success(username);
    }

    // Biçim: Encrypted <URL kodlu kullanıcı adı>:<Base64(IV || AES-CBC(token:sayaç))>
    private AuthenticateResult AuthenticateEncrypted(string value)
    {
        int separatorIndex = value.LastIndexOf(Separator);

        if(separatorIndex <= 0)
            return AuthenticateResult.Fail("Şifreli token biçimi geçersiz");

        string username = Uri.UnescapeDataString(value[..separatorIndex]);
        ClientSession? session = sessionService.Find(username);

        if(session?.AesKey is null)
            return AuthenticateResult.Fail("Bu kullanıcı için oturum anahtarı yok");

        string plainText;

        try
        {
            byte[] payload = Convert.FromBase64String(value[(separatorIndex + 1)..]);
            plainText = Encoding.UTF8.GetString(payloadCipher.Decrypt(session.AesKey, payload));
        }
        catch(Exception exception) when (exception is FormatException or CryptographicException)
        {
            return AuthenticateResult.Fail("Şifreli token çözülemedi");
        }

        int counterIndex = plainText.LastIndexOf(Separator);

        if(counterIndex <= 0 || !ulong.TryParse(plainText[(counterIndex + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out ulong counter))
            return AuthenticateResult.Fail("Şifreli token içeriği geçersiz");

        string token = plainText[..counterIndex];

        if(accountService.FindUsername(token) != username)
            return AuthenticateResult.Fail("Geçersiz veya süresi geçmiş bir token");

        if(!sessionService.TryAdvanceTokenCounter(username, counter))
            return AuthenticateResult.Fail("Sayaç eski, istek tekrar gönderilmiş olabilir");

        return Success(username);
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? header = Request.Headers.Authorization;
        AuthenticateResult result;

        if(header is null)
            result = AuthenticateResult.NoResult();
        else if(header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
            result = AuthenticateBearer(header[BearerPrefix.Length..].Trim());
        else if(header.StartsWith(EncryptedPrefix, StringComparison.OrdinalIgnoreCase))
            result = AuthenticateEncrypted(header[EncryptedPrefix.Length..].Trim());
        else
            result = AuthenticateResult.NoResult();

        return Task.FromResult(result);
    }
}