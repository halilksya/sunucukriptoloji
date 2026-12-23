using System.Buffers.Text;
using System.Security.Cryptography;

namespace CryptoRelayServer.Services;

public sealed class AccountService
{
    private const uint SaltSizeInBytes = 16;
    private const uint PasswordHashSizeInBytes = 32;
    private const uint TokenSizeInBytes = 32;
    private const int Pbkdf2Iterations = 100_000;

    private sealed record Account(string Username, byte[] Salt, byte[] PasswordHash);

    private readonly object syncRoot = new();
    private readonly Dictionary<string, Account> accounts = new();
    private readonly Dictionary<string, string> usernamesByToken = new();
    private readonly Dictionary<string, string> tokensByUsername = new();

    private static byte[] HashPassword(string password, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, (int)PasswordHashSizeInBytes);
    }

    public bool Register(string username, string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes((int)SaltSizeInBytes);
        byte[] passwordHash = HashPassword(password, salt);

        lock(syncRoot)
        {
            return accounts.TryAdd(username, new Account(username, salt, passwordHash));
        }
    }

    public string? Login(string username, string password)
    {
        Account? account;

        lock(syncRoot)
        {
            accounts.TryGetValue(username, out account);
        }

        if(account is null)
            return null;

        byte[] passwordHash = HashPassword(password, account.Salt);
        if(!CryptographicOperations.FixedTimeEquals(passwordHash, account.PasswordHash))
            return null;

        string token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes((int)TokenSizeInBytes));

        lock(syncRoot)
        {
            if(tokensByUsername.TryGetValue(username, out string? previousToken))
                usernamesByToken.Remove(previousToken);

            tokensByUsername[username] = token;
            usernamesByToken[token] = username;
    
        }

        return token;
    }

    public string? FindUsername(string token)
    {
        lock(syncRoot)
        {
            usernamesByToken.TryGetValue(token, out string? username);
            return username;
        }
    }

    public void Logout(string token)
    {
        lock(syncRoot)
        {
            if(usernamesByToken.Remove(token, out string? username))
                tokensByUsername.Remove(username);
        }
    }
}