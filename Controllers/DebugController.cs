using System.Security.Cryptography;
using System.Text;
using CryptoRelayServer.Crypto;
using CryptoRelayServer.Models;
using CryptoRelayServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace CryptoRelayServer.Controllers;

public sealed record DebugTextRequest(string ClientId, string Text);

public sealed record DebugCipherRequest(string ClientId, byte[] CipherText);

public sealed class DebugFileRequest
{
    public required string ClientId { get; init; }
    public required IFormFile File { get; init; }
}

[ApiController]
[Route("api/debug")]
public class DebugController : ControllerBase
{
    private readonly SessionService sessionService;
    private readonly PayloadCipher payloadCipher;

    public DebugController(SessionService sessionService, PayloadCipher payloadCipher)
    {
        this.sessionService = sessionService;
        this.payloadCipher = payloadCipher;
    }

    private byte[]? FindKey(string clientId)
    {
        return sessionService.Find(clientId)?.AesKey;
    }

    [HttpPost("sessions/{clientId}/key")]
    public IActionResult AssignRandomKey(string clientId)
    {
        ClientSession? session = sessionService.Find(clientId);

        if(session is null)
            return BadRequest($"İstemci bağlı değil: {clientId}");

        if(session.Mode != SessionMode.Secure)
            return BadRequest("Anahtar sadece güvenli moddaki istemciye atanabilir.");

        byte[] aesKey = CryptoRandom.GenerateAesKey();
        sessionService.SetAesKey(clientId, aesKey);

        return Ok(new { clientId, keyHex = Convert.ToHexString(aesKey), keyBase64 = Convert.ToBase64String(aesKey) });
    }

    [HttpPost("encrypt-text")]
    public IActionResult EncryptText(DebugTextRequest request)
    {
        byte[]? aesKey = FindKey(request.ClientId);
        if(aesKey is null)
            return BadRequest("Bu istemcinin anahtarı yok.");

        byte[] payload = payloadCipher.Encrypt(aesKey, Encoding.UTF8.GetBytes(request.Text));
        return Ok(new { cipherText = payload });
    }

    [HttpPost("decrypt-text")]
    public IActionResult DecryptText(DebugCipherRequest request)
    {
        byte[]? aesKey = FindKey(request.ClientId);
        if(aesKey is null)
            return BadRequest("Bu istemcinin anahtarı yok.");

        try
        {
            byte[] plainBytes = payloadCipher.Decrypt(aesKey, request.CipherText);
            return Ok(new { text = Encoding.UTF8.GetString(plainBytes) });
        }
        catch(CryptographicException)
        {
            return BadRequest("Şifre çözülemedi.");
        }
    }

    [HttpPost("encrypt-file")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> EncryptFile([FromForm] DebugFileRequest request)
    {
        byte[]? aesKey = FindKey(request.ClientId);
        if(aesKey is null)
            return BadRequest("Bu istemcinin anahtarı yok.");

        using MemoryStream memoryStream = new();
        await request.File.CopyToAsync(memoryStream);

        byte[] payload = payloadCipher.Encrypt(aesKey, memoryStream.ToArray());
        return File(payload, "application/octet-stream", $"{request.File.FileName}.enc");
    }

    [HttpPost("decrypt-file")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> DecryptFile([FromForm] DebugFileRequest request)
    {
        byte[]? aesKey = FindKey(request.ClientId);
        if(aesKey is null)
            return BadRequest("Bu istemcinin anahtarı yok.");

        using MemoryStream memoryStream = new();
        await request.File.CopyToAsync(memoryStream);

        try
        {
            byte[] plainBytes = payloadCipher.Decrypt(aesKey, memoryStream.ToArray());
            string fileName = Path.GetFileNameWithoutExtension(request.File.FileName);
            return File(plainBytes, "application/pdf", fileName.EndsWith(".pdf") ? fileName : $"{fileName}.pdf");
        }
        catch(CryptographicException)
        {
            return BadRequest("Şifre çözülemedi.");
        }
    }
}