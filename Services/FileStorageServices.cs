namespace CryptoRelayServer.Services;

public sealed class FileStorageService
{
    private readonly string storageDirectory;

    public FileStorageService(IWebHostEnvironment environment)
    {
        storageDirectory = Path.Combine(environment.ContentRootPath, "ReceivedFiles");
        Directory.CreateDirectory(storageDirectory);
    }

    public async Task<string> SaveAsync(string senderId, string originalFileName, byte[] content)
    {
        string safeSenderId = RemoveInvalidCharacters(senderId);
        string safeFileName = RemoveInvalidCharacters(Path.GetFileName(originalFileName));
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");

        string filePath = Path.Combine(storageDirectory, $"{timestamp}_{safeSenderId}_{safeFileName}");
        await File.WriteAllBytesAsync(filePath, content);

        return filePath;
    }

    private static string RemoveInvalidCharacters(string value)
    {
        char[] invalidCharacters = Path.GetInvalidFileNameChars();
        return string.Concat(value.Where(character => !invalidCharacters.Contains(character)));
    }
}