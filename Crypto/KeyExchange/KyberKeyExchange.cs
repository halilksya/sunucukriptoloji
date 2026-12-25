using System.Security.Cryptography;
using CryptoRelayServer.Models;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Kems;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace CryptoRelayServer.Crypto.KeyExchange;

public sealed class KyberKeyExchange : IKeyExchange
{
    private static readonly MLKemParameters Parameters = MLKemParameters.ml_kem_768;

    private AsymmetricCipherKeyPair? keyPair;

    public KeyExchangeMethod Method => KeyExchangeMethod.Kyber;

    public byte[] GenerateServerKeys()
    {
        MLKemKeyPairGenerator generator = new();
        generator.Init(new MLKemKeyGenerationParameters(new SecureRandom(), Parameters));
        keyPair = generator.GenerateKeyPair();

        MLKemPublicKeyParameters serverPublicKey = (MLKemPublicKeyParameters)keyPair.Public;
        return serverPublicKey.GetEncoded();
    }

    public byte[] DeriveAesKey(byte[] clientPayload)
    {
        if(keyPair is null)
            throw new InvalidOperationException("Önce GenerateServerKeys çağrılmalıdır.");

        MLKemDecapsulator decapsulator = new(Parameters);
        decapsulator.Init(keyPair.Private);

        if(clientPayload.Length != decapsulator.EncapsulationLength)
            throw new CryptographicException($"Kapsüllenmiş veri {decapsulator.EncapsulationLength} byte olmalıdır, gelen: {clientPayload.Length} byte.");

        byte[] sharedSecret = new byte[decapsulator.SecretLength];
        decapsulator.Decapsulate(clientPayload, sharedSecret);

        return AesKeyDerivation.DeriveFromSharedSecret(sharedSecret);
    }

    public void Dispose()
    {
        
    }
}