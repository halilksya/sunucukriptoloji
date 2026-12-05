using System.Security.Cryptography;

namespace CryptoRelayServer.Crypto;

public interface IAes
{
    public int KeySizeInBits { get; }

    public CipherMode Mode { get; }

    public PaddingMode Padding { get; }

    public byte[] GenerateKey();

    public byte[] GenerateIv();

    public byte[] Encrypt(byte[] plainData, byte[] key, byte[] iv);

    public byte[] Decrypt(byte[] cipherData, byte[] key, byte[] iv);
}