using System.Security.Cryptography;
using CryptoRelayServer.Models;

namespace CryptoRelayServer.Crypto.KeyExchange;

public sealed class EccKeyExchange : IKeyExchange
{
    private ECDiffieHellman? serverKey;

    public KeyExchangeMethod Method => KeyExchangeMethod.Ecc;

    public byte[] GenerateServerKeys()
    {
        serverKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return serverKey.ExportSubjectPublicKeyInfo();
    }

    public byte[] DeriveAesKey(byte[] clientPayload)
    {
        if (serverKey is null)
            throw new InvalidOperationException("Önce GenerateServerKeys çağrılmalıdır.");

        using ECDiffieHellman clientKey = ECDiffieHellman.Create();
        clientKey.ImportSubjectPublicKeyInfo(clientPayload, out _);

        if (clientKey.KeySize != serverKey.KeySize)
            throw new CryptographicException($"İstemcinin anahtarı P-256 eğrisinde olmalıdır, gelen: {clientKey.KeySize} bit.");

        byte[] sharedSecret;

        try
        {
            sharedSecret = serverKey.DeriveRawSecretAgreement(clientKey.PublicKey);
        }
        catch(ArgumentException exception)
        {
            throw new CryptographicException($"İstemcinin anahtarı sunucunun eğrisiyle uyumlu değil: {exception.Message}");
        }

        return AesKeyDerivation.DeriveFromSharedSecret(sharedSecret);
    }

    public void Dispose()
    {
        serverKey?.Dispose();
    }
}