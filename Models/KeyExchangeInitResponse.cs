namespace CryptoRelayServer.Models;

public sealed record KeyExchangeInitResponse
(
    KeyExchangeMethod Method,
    byte[] ServerPublicData,
    double KeyGenerationMilliseconds
);