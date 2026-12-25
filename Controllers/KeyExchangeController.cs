using System.Security.Cryptography;
using CryptoRelayServer.Auth;
using CryptoRelayServer.Crypto;
using CryptoRelayServer.Models;
using CryptoRelayServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace CryptoRelayServer.Controllers;

[ApiController]
[Route("api/key-exchange")]
public class KeyExchangeController : ControllerBase
{
    private readonly SessionService sessionService;
    private readonly KeyExchangeService keyExchangeService;
    private readonly ILogger<KeyExchangeController> logger;

    public KeyExchangeController(SessionService sessionService, KeyExchangeService keyExchangeService, ILogger<KeyExchangeController> logger)
    {
        this.sessionService = sessionService;
        this.keyExchangeService = keyExchangeService;
        this.logger = logger;
    }

    private static string GetKeyFingerprint(byte[] aesKey)
    {
        return Convert.ToHexString(SHA256.HashData(aesKey))[..8];
    }

    private ClientSession? FindSecureSession(out IActionResult? error)
    {
        string clientId = User.GetUsername();
        ClientSession? session = sessionService.Find(clientId);

        if(session is null)
        {
            error = BadRequest($"İstemci bağlı değil: {clientId}");
            return null;
        }

        if(session.Mode != SessionMode.Secure)
        {
            error = BadRequest("Anahtar değişimi sadece güvenli modda yapılır.");
            return null;
        }

        error = null;
        return session;
    }

    [HttpPost("init")]
    public IActionResult Init()
    {
        ClientSession? session = FindSecureSession(out IActionResult? error);
        if(session is null)
            return error!;

        byte[] serverPublicData;
        double keyGenerationMilliseconds;

        try
        {
            (serverPublicData, keyGenerationMilliseconds) = keyExchangeService.Begin(session.ClientId, session.Method);
        }
        catch (NotSupportedException exception)
        {
            return StatusCode(StatusCodes.Status501NotImplemented, exception.Message);
        }

        logger.LogInformation("Anahtar değişimi başladı: {ClientId}, yöntem: {Method}, anahtar üretimi: {KeyGenerationMilliseconds:F2} ms, sunucu açık verisi: {ServerPublicDataSize} byte",
            session.ClientId, session.Method, keyGenerationMilliseconds, serverPublicData.Length);

        return Ok(new KeyExchangeInitResponse(session.Method, serverPublicData, keyGenerationMilliseconds));
    }

    [HttpPost("complete")]
    public IActionResult Complete(KeyExchangeCompleteRequest request)
    {
        ClientSession? session = FindSecureSession(out IActionResult? error);
        if(session is null)
            return error!;

        (byte[] AesKey, double DerivationMilliseconds)? result;

        try
        {
            result = keyExchangeService.Complete(session.ClientId, request.ClientPayload);
        }
        catch(CryptographicException exception)
        {
            logger.LogWarning("Anahtar türetilemedi ({ClientId}): {Error}", session.ClientId, exception.Message);
            return BadRequest("İstemci verisinden AES anahtarı elde edilemedi.");
        }

        if(result is null)
            return Conflict("Başlatılmış bir anahtar değişimi yok, önce init çağrılmalı.");

        (byte[] aesKey, double derivationMilliseconds) = result.Value;

        if(aesKey.Length != CryptoRandom.AesKeySizeInBytes)
        {
            logger.LogWarning("Anahtar değişimi {Length} byte anahtar üretti ({ClientId})", aesKey.Length, session.ClientId);
            return BadRequest($"AES anahtarı {CryptoRandom.AesKeySizeInBytes} byte olmalıdır.");
        }

        sessionService.SetAesKey(session.ClientId, aesKey);

        logger.LogInformation("Anahtar değişimi tamamlandı: {ClientId}, yöntem: {Method}, türetme: {DerivationMilliseconds:F2} ms, istemci verisi: {ClientPayloadSize} byte, anahtar parmak izi: {Fingerprint}",
            session.ClientId, session.Method, derivationMilliseconds, request.ClientPayload.Length, GetKeyFingerprint(aesKey));

        return Ok(new KeyExchangeCompleteResponse(session.Method, true, derivationMilliseconds));
    }
}