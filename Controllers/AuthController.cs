using CryptoRelayServer.Auth;
using CryptoRelayServer.Models;
using CryptoRelayServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace CryptoRelayServer.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    public const string WebClientPolicy = "WebClient";

    private const uint MinimumPasswordLength = 6;
    private const uint MaximumUsernameLength = 32;

    private readonly AccountService accountService;
    private readonly SessionService sessionService;
    private readonly ILogger<AuthController> logger;

    public AuthController(AccountService accountService, SessionService sessionService, ILogger<AuthController> logger)
    {
        this.accountService = accountService;
        this.sessionService = sessionService;
        this.logger = logger;
    }

    [AllowAnonymous]
    [RequireHttps]
    [EnableCors(WebClientPolicy)]
    [HttpPost("register")]
    public IActionResult Register(AuthRequest request)
    {
        string username = request.Username.Trim();

        if(username.Length == 0 || username.Length > MaximumUsernameLength)
            return BadRequest($"Kullanıcı adı 1-{MaximumUsernameLength} karakter olmalıdır.");

        if(request.Password.Length < MinimumPasswordLength)
            return BadRequest($"Şifre en az {MinimumPasswordLength} karakter olmalıdır.");

        if(!accountService.Register(username, request.Password))
            return Conflict($"Bu kullanıcı adı zaten alınmış: {username}");

        logger.LogInformation("Hesap oluşturuldu: {Username}", username);

        return Ok($"Hesap oluşturuldu: {username}");
    }

    [AllowAnonymous]
    [RequireHttps]
    [EnableCors(WebClientPolicy)]
    [HttpPost("login")]
    public IActionResult Login(AuthRequest request)
    {
        string username = request.Username.Trim();
        string? token = accountService.Login(username, request.Password);

        if(token is null)
            return Unauthorized("Kullanıcı adı veya şifre hatalı.");

        logger.LogInformation("Giriş yapıldı: {Username}", username);

        return Ok(new LoginResponse(username, token));
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        string username = User.Identity!.Name!;
        string token = TokenAuthenticationHandler.ReadToken(Request)!;

        accountService.Logout(token);
        sessionService.Remove(username);

        logger.LogInformation("Çıkış yapıldı: {Username}", username);

        return Ok("Çıkış yapıldı.");
    }
}