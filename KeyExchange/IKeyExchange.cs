using CryptoRelayServer.Models;

namespace CryptoRelayServer.Crypto.KeyExchange;

public interface IKeyExchange : IDisposable
{
    public KeyExchangeMethod Method { get; }
    
    public byte[] GenerateServerKeys();

    public byte[] DeriveAesKey(byte[] clientPayload);
}