namespace CryptoRelayServer.Models;

public sealed record SendTextRequest
(
    string RecipientId,
    string? Text = null,
    byte[]? CipherText = null
);