using System.Text.Json.Serialization;

namespace CryptoRelayServer.Models;

public sealed class RelayMessage
{
    public required Guid MessageId { get; init; }
    public required string SenderId { get; init; }
    public required string RecipientId { get; init; }
    public required MessageKind Kind { get; init; }

    [JsonIgnore]
    public string? Text { get; init; }

    public string? FileName { get; init; }
    public uint? FileSizeInBytes { get; init; }

    [JsonIgnore]
    public byte[]? FileContent { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
    public MessageStatus Status { get; set; } = MessageStatus.Pending;
    public DateTimeOffset? DeliveredAt { get; set; }
    public DateTimeOffset? AcknowledgedAt { get; set; }
}