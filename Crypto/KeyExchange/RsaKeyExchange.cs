using System.Security.Cryptography;
using CryptoRelayServer.Models;

namespace CryptoRelayServer.Crypto.KeyExchange;

public sealed class RsaKeyExchange : IKeyExchange
{
    private const uint KeySizeInBytes = 256;
    private RSA? rsa;
    public KeyExchangeMethod Method => KeyExchangeMethod.Rsa;

    public byte[] GenerateServerKeys()
    {
        rsa = RSA.Create((int)(KeySizeInBytes * 8));
        return rsa.ExportSubjectPublicKeyInfo();
    }

    public byte[] DeriveAesKey(byte[] clientPayload)
    {
        if(rsa is null)
            throw new InvalidOperationException("Önce GenerateServerKeys çağrılmalıdır.");

        if(clientPayload.Length != KeySizeInBytes)
            throw new CryptographicException($"RSA ile şifrelenmiş veri {KeySizeInBytes} byte olmalıdır, gelen: {clientPayload.Length} byte.");

        return rsa.Decrypt(clientPayload, RSAEncryptionPadding.OaepSHA256);
    }

    public void Dispose()
    {
        rsa?.Dispose();
    }
}