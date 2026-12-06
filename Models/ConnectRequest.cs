namespace CryptoRelayServer.Models;

public sealed record ConnectRequest
(
    string ClientId,
    SessionMode Mode,
    KeyExchangeMethod Method = KeyExchangeMethod.None
);