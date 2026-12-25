using System.Collections.Concurrent;
using System.Diagnostics;
using CryptoRelayServer.Crypto.KeyExchange;
using CryptoRelayServer.Models;

namespace CryptoRelayServer.Services;

public sealed class KeyExchangeService
{
    private readonly ConcurrentDictionary<string, IKeyExchange> pendingExchanges = new();

    private static IKeyExchange CreateExchange(KeyExchangeMethod method)
    {
        return method switch
        {
           KeyExchangeMethod.Rsa => new RsaKeyExchange(),
           KeyExchangeMethod.Dh => new DhKeyExchange(),
           KeyExchangeMethod.Ecc => new EccKeyExchange(),
           KeyExchangeMethod.Kyber => new KyberKeyExchange(),   
            _ => throw new NotSupportedException($"{method} anahtar dağıtım yöntemi henüz desteklenmiyor.")
        };
    }

    public (byte[] ServerPublicData, double KeyGenerationMilliseconds) Begin(string clientId, KeyExchangeMethod method)
    {
        IKeyExchange exchange = CreateExchange(method);

        long startTimestamp = Stopwatch.GetTimestamp();
        byte[] serverPublicData = exchange.GenerateServerKeys();
        double keyGenerationMilliseconds = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

        if(pendingExchanges.TryRemove(clientId, out IKeyExchange? previousExchange))
            previousExchange.Dispose();

        pendingExchanges[clientId] = exchange;

        return (serverPublicData, keyGenerationMilliseconds);
    }

    public (byte[] AesKey, double DerivationMilliseconds)? Complete(string clientId, byte[] clientPayload)
    {
        if(!pendingExchanges.TryRemove(clientId, out IKeyExchange? exchange))
            return null;

        using(exchange)
        {
            long startTimestamp = Stopwatch.GetTimestamp();
            byte[] aesKey = exchange.DeriveAesKey(clientPayload);
            double derivationMilliseconds = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

            return (aesKey, derivationMilliseconds);
        }
    }
}