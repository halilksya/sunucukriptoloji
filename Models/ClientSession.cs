namespace CryptoRelayServer.Models;

public sealed class ClientSession
{
    public required string ClientId { get; init; }
    public required SessionMode Mode { get; init; }
    public required KeyExchangeMethod Method { get; init; }
    public required DateTimeOffset ConnectedAt { get; init; }
}