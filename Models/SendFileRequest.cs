namespace CryptoRelayServer.Models;

public sealed class SendFileRequest
{
    public required string RecipientId { get; init; }
    public required IFormFile File { get; init; }
}