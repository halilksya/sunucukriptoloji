using System.Security.Cryptography;

namespace CryptoRelayServer.Crypto;

public static class CryptoRandom
{
    public const uint AesKeySizeInBytes = 16;
    public const uint AesBlockSizeInBytes = 16;

    public static byte[] GenerateAesKey()
    {
        return RandomNumberGenerator.GetBytes((int)AesKeySizeInBytes);
    }

    public static byte[] GenerateIv()
    {
        return RandomNumberGenerator.GetBytes((int)AesBlockSizeInBytes);
    }
}