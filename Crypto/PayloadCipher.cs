using System.Security.Cryptography;

namespace CryptoRelayServer.Crypto;

public sealed class PayloadCipher
{
    private const uint IvSizeInBytes = 16;
    private const uint BlockSizeInBytes = 16;

    private readonly IAes aes;

    public PayloadCipher(IAes aes)
    {
        this.aes = aes;
    }

    public byte[] Encrypt(byte[] key, byte[] plainData)
    {
        byte[] iv = CryptoRandom.GenerateIv();
        byte[] cipherData = aes.Encrypt(plainData, key, iv);

        byte[] payload = new byte[IvSizeInBytes + cipherData.Length];
        iv.CopyTo(payload, 0);
        cipherData.CopyTo(payload, (int)IvSizeInBytes);

        return payload;
    }

    public byte[] Decrypt(byte[] key, byte[] payload)
    {
        if (payload.Length < IvSizeInBytes + BlockSizeInBytes || (payload.Length - IvSizeInBytes) % BlockSizeInBytes != 0)
            throw new CryptographicException($"Şifreli veri geçersiz uzunlukta: {payload.Length} byte.");

        byte[] iv = payload[..(int)IvSizeInBytes];
        byte[] cipherData = payload[(int)IvSizeInBytes..];

        return aes.Decrypt(cipherData, key, iv);
    }
}