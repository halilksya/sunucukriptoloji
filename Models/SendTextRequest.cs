namespace CryptoRelayServer.Models;

public sealed record SendTextRequest
(
    string SenderId,
    string RecipientId,
    string? Text = null,
    byte[]? CipherText = null
);