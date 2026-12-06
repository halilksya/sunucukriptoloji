using CryptoRelayServer.Models;
using CryptoRelayServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace CryptoRelayServer.Controllers;

[ApiController]
[Route("api/session")]
public class SessionController : ControllerBase
{
    private readonly SessionService sessionService;
    private readonly ILogger<SessionController> logger;

    public SessionController(SessionService sessionService, ILogger<SessionController> logger)
    {
        this.sessionService = sessionService;
        this.logger = logger;
    }

    [HttpPost("connect")]
    public IActionResult Connect(ConnectRequest request)
    {
        string clientId = request.ClientId.Trim();

        if(clientId.Length == 0)
            return BadRequest("clientId boş olamaz!");

        if(request.Mode == SessionMode.Insecure && request.Method != KeyExchangeMethod.None)
            return BadRequest("Güvensiz modda anahtar dağıtım yöntemi seçilemez!");

        if(request.Mode == SessionMode.Secure && request.Method == KeyExchangeMethod.None)
            return BadRequest("Güvenli modda anahtar dağıtım yöntemi seçilmelidir! (rsa, dh, ecc, kyber)");

        ClientSession session = sessionService.Connect(clientId, request.Mode, request.Method);

        logger.LogInformation("İstemci bağlandı: {ClientId}, Mod: {Mode}, Yöntem: {Method}, Bağlantı Zamanı: {ConnectedAt}",session.ClientId, session.Mode, session.Method, session.ConnectedAt);

        return Ok(session);
    }

    [HttpGet]
    public IActionResult GetAll()
    {
        return Ok(sessionService.GetAll());
    }
}