using System.Security.Cryptography;
using CryptoRelayServer.Models;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities;

namespace CryptoRelayServer.Crypto.KeyExchange;

public sealed class DhKeyExchange : IKeyExchange
{
    private const uint KeySizeInBytes = 256;

    private static readonly DHParameters GroupParameters = DHStandardGroups.rfc7919_ffdhe2048;

    private AsymmetricCipherKeyPair? keyPair;

    public KeyExchangeMethod Method => KeyExchangeMethod.Dh;

    public byte[] GenerateServerKeys()
    {
        DHKeyPairGenerator generator = new();
        generator.Init(new DHKeyGenerationParameters(new SecureRandom(), GroupParameters));
        keyPair = generator.GenerateKeyPair();

        DHPublicKeyParameters serverPublicKey = (DHPublicKeyParameters)keyPair.Public;
        return BigIntegers.AsUnsignedByteArray((int)KeySizeInBytes, serverPublicKey.Y);
    }

    public byte[] DeriveAesKey(byte[] clientPayload)
    {
        if(keyPair is null)
            throw new InvalidOperationException("Önce GenerateServerKeys çağrılmalıdır.");

        if(clientPayload.Length != KeySizeInBytes)
            throw new CryptographicException($"DH açık değeri {KeySizeInBytes} byte olmalıdır, gelen: {clientPayload.Length} byte.");

        DHPublicKeyParameters clientPublicKey;

        try
        {
            clientPublicKey = new DHPublicKeyParameters(new BigInteger(1, clientPayload), GroupParameters);
        }
        catch(ArgumentException exception)
        {
            throw new CryptographicException($"Geçersiz DH açık değeri: {exception.Message}");
        }

        DHBasicAgreement agreement = new();
        agreement.Init(keyPair.Private);
        BigInteger sharedSecret = agreement.CalculateAgreement(clientPublicKey);

        byte[] sharedSecretBytes = BigIntegers.AsUnsignedByteArray((int)KeySizeInBytes, sharedSecret);
        return AesKeyDerivation.DeriveFromSharedSecret(sharedSecretBytes);
    }

    public void Dispose()
    {
        
    }
}