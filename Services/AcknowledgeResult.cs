namespace CryptoRelayServer.Services;

public enum AcknowledgeResult
{
    Acknowledged,
    NotFound,
    NotRecipient,
    NotDelivered
}