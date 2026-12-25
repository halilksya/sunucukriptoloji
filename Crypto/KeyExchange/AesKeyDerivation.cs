using System.Security.Cryptography;
using System.Text;

namespace CryptoRelayServer.Crypto.KeyExchange;

public static class AesKeyDerivation
{
    private static readonly byte[] Info = Encoding.ASCII.GetBytes("CryptoRelayServer AES-128 key");
    
    public static byte[] DeriveFromSharedSecret(byte[] sharedSecret)
    {
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, sharedSecret, (int)CryptoRandom.AesKeySizeInBytes, salt: [], info: Info);
    }
}