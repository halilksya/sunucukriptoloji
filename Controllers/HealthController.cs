using System.Text;
using CryptoRelayServer.Crypto;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CryptoRelayServer.Controllers;

[AllowAnonymous]
[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private readonly IAes aes;
    
    public HealthController(IAes aes)
    {
        this.aes = aes;
    }

    [HttpGet]
    public IActionResult Get()
    {
        byte[] key = CryptoRandom.GenerateAesKey();
        byte[] iv = CryptoRandom.GenerateIv();
        byte[] plainBytes = Encoding.UTF8.GetBytes("Deneme 1234");
        byte[] cipherBytes = aes.Encrypt(plainBytes, key, iv);
        byte[] decryptedBytes = aes.Decrypt(cipherBytes, key, iv);

        return Ok(new
        {
            status = "ok",
            implementation = aes.GetType().Name,
            keySizeInBytes = aes.KeySizeInBytes,
            mode = aes.Mode.ToString(), 
            padding = aes.Padding.ToString(),
            keyHex = Convert.ToHexString(key),
            ivHex = Convert.ToHexString(iv),
            cipherHex = Convert.ToHexString(cipherBytes),
            cipherLength = cipherBytes.Length,
            decryptedText = Encoding.UTF8.GetString(decryptedBytes),
            roundTripOk = plainBytes.AsSpan().SequenceEqual(decryptedBytes)
        });
    }
}