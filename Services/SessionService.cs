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

    public bool SetAesKey(string clientId, byte[] aesKey)
    {
        if(!sessions.TryGetValue(clientId, out ClientSession? session))
            return false;

        lock(session)
        {
            session.AesKey = aesKey;
            session.LastTokenCounter = 0;
        }

        return true;
    }

    public bool TryAdvanceTokenCounter(string clientId, ulong counter)
    {
        if(!sessions.TryGetValue(clientId, out ClientSession? session))
            return false;

        lock(session)
        {
            if(counter <= session.LastTokenCounter)
                return false;

            session.LastTokenCounter = counter;
            return true;
        }
    }

    public void Remove(string clientId)
    {
        sessions.TryRemove(clientId, out _);
    }

    public IReadOnlyCollection<ClientSession> GetAll()
    {
        return sessions.Values.ToList();
    }
}