using System.Security.Cryptography;

namespace CryptoRelayServer.Crypto;

public sealed class StdAes : IAes
{
    private const int KeySizeInBytes = 16;
    private const int BlockSizeInBytes = 16;

    public int KeySizeInBits => KeySizeInBytes * 8;
    public CipherMode Mode => CipherMode.CBC;
    public PaddingMode Padding => PaddingMode.PKCS7;

    public byte[] GenerateKey()
    {
        return RandomNumberGenerator.GetBytes(KeySizeInBytes);
    }

    public byte[] GenerateIv()
    {
        return RandomNumberGenerator.GetBytes(BlockSizeInBytes);
    }

    public byte[] Encrypt(byte[] plainData, byte[] key, byte[] iv)
    {
        ValidateKeyAndIv(key, iv);

        using Aes aes = Aes.Create();
        aes.Key = key;

        return aes.EncryptCbc(plainData, iv, Padding);
    }

    public byte[] Decrypt(byte[] cipherData, byte[] key, byte[] iv)
    {
        ValidateKeyAndIv(key, iv);

        using Aes aes = Aes.Create();
        aes.Key = key;

        return aes.DecryptCbc(cipherData, iv, Padding);
    }

    private static void ValidateKeyAndIv(byte[] key, byte[] iv)
    {
        if (key.Length != KeySizeInBytes)
            throw new ArgumentException($"AES-128 anahtarı {KeySizeInBytes} byte uzunluğunda olmalıdır, şu anki {key.Length} byte uzunluğunda!", nameof(key));

        if (iv.Length != BlockSizeInBytes)
            throw new ArgumentException($"AES-128 IV {BlockSizeInBytes} byte uzunluğunda olmalıdır, şu anki {iv.Length} byte uzunluğunda!", nameof(iv));
    }
}