namespace CryptoRelayServer.Models;

public sealed record KeyExchangeCompleteResponse
(
    KeyExchangeMethod Method,
    bool KeyEstablished,
    double DerivationMilliseconds
);