namespace CryptoRelayServer.Models;

public sealed record ConnectRequest
(
    SessionMode Mode,
    KeyExchangeMethod Method = KeyExchangeMethod.None
);