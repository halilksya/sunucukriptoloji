using System.Collections.Concurrent;
using CryptoRelayServer.Models;

namespace CryptoRelayServer.Services;

public sealed class SessionService
{
    private readonly ConcurrentDictionary<string, ClientSession> sessions = new();

    public ClientSession Connect(string clientId, SessionMode mode, KeyExchangeMethod method)
    {
        ClientSession session = new()
        {
            ClientId = clientId,
            Mode = mode,
            Method = method,
            ConnectedAt = DateTimeOffset.UtcNow
        };

        sessions[clientId] = session;
        return session;
    }

    public ClientSession? Find(string clientId)
    {
        sessions.TryGetValue(clientId, out ClientSession? session);
        return session;
    }

    public IReadOnlyCollection<ClientSession> GetAll()
    {
        return sessions.Values.ToList();
    }
}