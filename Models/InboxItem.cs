namespace CryptoRelayServer.Models;

public sealed record InboxItem
(
    Guid MessageId,
    string SenderId,
    MessageKind Kind,
    bool Encrypted,
    string? Text,
    byte[]? CipherText,
    string? FileName,
    uint? FileSizeInBytes,
    DateTimeOffset CreatedAt
);