using CryptoRelayServer.Models;

namespace CryptoRelayServer.Services;

public sealed class MessageStore
{
    private readonly object syncRoot = new();
    private readonly Dictionary<Guid, RelayMessage> messages = new();

    public void Add(RelayMessage message)
    {
        lock(syncRoot)
        {
            messages.Add(message.MessageId, message);
        }
    }

    public RelayMessage? Find(Guid messageId)
    {
        lock(syncRoot)
        {
            messages.TryGetValue(messageId, out RelayMessage? message);
            
            return message; 
        }
    }

    public List<RelayMessage> TakePending(string recipientId)
    {
        lock(syncRoot)
        {
            List<RelayMessage> pendingMessages = messages.Values
                .Where(message => message.RecipientId == recipientId && message.Status == MessageStatus.Pending)
                .OrderBy(message => message.CreatedAt)
                .ToList();

            DateTimeOffset now = DateTimeOffset.UtcNow;

            foreach(RelayMessage message in pendingMessages)
            {
                message.Status = MessageStatus.Delivered;
                message.DeliveredAt = now;
            }

            return pendingMessages;
        }
    }

    public AcknowledgeResult Acknowledge(Guid messageId, string clientId)
    {
        lock(syncRoot)
        {
            if(!messages.TryGetValue(messageId, out RelayMessage? message))
                return AcknowledgeResult.NotFound;

            if(message.RecipientId != clientId)
                return AcknowledgeResult.NotRecipient;

            if(message.Status == MessageStatus.Pending)
                return AcknowledgeResult.NotDelivered;

            if(message.Status == MessageStatus.Delivered)
            {
                message.Status = MessageStatus.Acknowledged;
                message.AcknowledgedAt = DateTimeOffset.UtcNow;
            }

            return AcknowledgeResult.Acknowledged;
        }
    }
}
