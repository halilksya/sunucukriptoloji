using System.Security.Cryptography;
using System.Text;
using CryptoRelayServer.Auth;
using CryptoRelayServer.Crypto;
using CryptoRelayServer.Models;
using CryptoRelayServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace CryptoRelayServer.Controllers;

[ApiController]
[Route("api/messages")]
public class MessagesController : ControllerBase
{
    private static readonly byte[] PdfSignature = Encoding.ASCII.GetBytes("%PDF-");

    private readonly SessionService sessionService;
    private readonly MessageStore messageStore;
    private readonly FileStorageService fileStorageService;
    private readonly PayloadCipher payloadCipher;
    private readonly ILogger<MessagesController> logger;

    public MessagesController(SessionService sessionService, MessageStore messageStore, FileStorageService fileStorageService, PayloadCipher payloadCipher, ILogger<MessagesController> logger)
    {
        this.sessionService = sessionService;
        this.messageStore = messageStore;
        this.fileStorageService = fileStorageService;
        this.payloadCipher = payloadCipher;
        this.logger = logger;
    }

    private static string? ValidateKey(ClientSession session, string role)
    {
        if(session.Mode == SessionMode.Secure && session.AesKey is null)
            return $"{role} istemcinin ({session.ClientId}) anahtar değişimi tamamlanmamış.";

        return null;
    }

    private (ClientSession? Sender, ClientSession? Recipient, string? Error) ResolveParticipants(string senderId, string recipientId)
    {
        ClientSession? sender = sessionService.Find(senderId);
        ClientSession? recipient = sessionService.Find(recipientId);

        if(sender is null)
            return (null, null, $"Gönderen istemci bağlı değil: {senderId}");

        if(recipient is null)
            return (null, null, $"Alıcı istemci bağlı değil: {recipientId}");

        if(senderId == recipientId)
            return (null, null, "İstemci kendisine mesaj gönderemez.");

        string? keyError = ValidateKey(sender, "Gönderen") ?? ValidateKey(recipient, "Alıcı");
        if(keyError is not null)
            return (null, null, keyError);

        return (sender, recipient, null);
    }

    private InboxItem ToInboxItem(RelayMessage message, ClientSession recipient)
    {
        bool encrypted = recipient.Mode == SessionMode.Secure;
        string? text = null;
        byte[]? cipherText = null;

        if(message.Kind == MessageKind.Text && message.Text is not null)
        {
            if(encrypted)
                cipherText = payloadCipher.Encrypt(recipient.AesKey!, Encoding.UTF8.GetBytes(message.Text));
            else
                text = message.Text;
        }

        return new InboxItem(
            message.MessageId,
            message.SenderId,
            message.Kind,
            encrypted,
            text,
            cipherText,
            message.FileName,
            message.FileSizeInBytes,
            message.CreatedAt);
    }

    [HttpPost("text")]
    public IActionResult SendText(SendTextRequest request)
    {
        (ClientSession? sender, ClientSession? recipient, string? participantError) = ResolveParticipants(User.GetUsername(), request.RecipientId);
        if(participantError is not null || sender is null || recipient is null)
            return BadRequest(participantError);

        string text;

        if(sender.Mode == SessionMode.Insecure)
        {
            if(string.IsNullOrEmpty(request.Text))
                return BadRequest("Mesaj metni boş olamaz.");

            text = request.Text;
        }
        else
        {
            if(request.Text is not null)
                return BadRequest("Güvenli modda düz metin gönderilemez, cipherText kullanılmalı.");

            if(request.CipherText is null || request.CipherText.Length == 0)
                return BadRequest("Güvenli modda cipherText boş olamaz.");

            try
            {
                byte[] plainBytes = payloadCipher.Decrypt(sender.AesKey!, request.CipherText);
                text = Encoding.UTF8.GetString(plainBytes);
            }
            catch (CryptographicException exception)
            {
                logger.LogWarning("Şifre çözülemedi ({SenderId}): {Error}", sender.ClientId, exception.Message);
                return BadRequest("Şifre çözülemedi: anahtar, IV veya veri hatalı.");
            }

            logger.LogInformation("Şifreli metin çözüldü ({SenderId} anahtarıyla, {CipherLength} byte): {CipherHex}",
                sender.ClientId, request.CipherText.Length, Convert.ToHexString(request.CipherText));
        }

        RelayMessage message = new()
        {
            MessageId = Guid.NewGuid(),
            SenderId = sender.ClientId,
            RecipientId = recipient.ClientId,
            Kind = MessageKind.Text,
            Text = text,
            CreatedAt = DateTimeOffset.UtcNow
        };

        messageStore.Add(message);

        logger.LogInformation("Metin alındı: {SenderId} -> {RecipientId}: {Text}", message.SenderId, message.RecipientId, message.Text);

        return Ok(message);
    }

    [HttpPost("file")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> SendFile([FromForm] SendFileRequest request)
    {
        (ClientSession? sender, ClientSession? recipient, string? participantError) = ResolveParticipants(User.GetUsername(), request.RecipientId);
        if(participantError is not null || sender is null || recipient is null)
            return BadRequest(participantError);

        if(request.File.Length == 0)
            return BadRequest("Dosya boş olamaz.");

        using MemoryStream memoryStream = new();
        await request.File.CopyToAsync(memoryStream);
        byte[] receivedContent = memoryStream.ToArray();
        byte[] fileContent = receivedContent;

        if(sender.Mode == SessionMode.Secure)
        {
            try
            {
                fileContent = payloadCipher.Decrypt(sender.AesKey!, receivedContent);
            }
            catch (CryptographicException exception)
            {
                logger.LogWarning("Dosya şifresi çözülemedi ({SenderId}): {Error}", sender.ClientId, exception.Message);
                return BadRequest("Dosyanın şifresi çözülemedi: anahtar, IV veya veri hatalı.");
            }

            logger.LogInformation("Şifreli dosya çözüldü ({SenderId} anahtarıyla): {EncryptedSize} byte -> {PlainSize} byte",
                sender.ClientId, receivedContent.Length, fileContent.Length);
        }

        if(!fileContent.AsSpan().StartsWith(PdfSignature))
            return BadRequest("Sadece PDF dosyası gönderilebilir.");

        string savedPath = await fileStorageService.SaveAsync(sender.ClientId, request.File.FileName, fileContent);

        RelayMessage message = new()
        {
            MessageId = Guid.NewGuid(),
            SenderId = sender.ClientId,
            RecipientId = recipient.ClientId,
            Kind = MessageKind.File,
            FileName = Path.GetFileName(request.File.FileName),
            FileSizeInBytes = (uint)fileContent.Length,
            FileContent = fileContent,
            CreatedAt = DateTimeOffset.UtcNow
        };

        messageStore.Add(message);

        logger.LogInformation("PDF alındı {SenderId} -> {RecipientId}: {FileName} ({FileSizeInBytes} byte), kaydedildi: {SavedPath}", message.SenderId, message.RecipientId, message.FileName, message.FileSizeInBytes, savedPath);

        return Ok(message);
    }

    [HttpGet("inbox")]
    public IActionResult GetInbox()
    {
        string clientId = User.GetUsername();
        ClientSession? recipient = sessionService.Find(clientId);

        if(recipient is null)
            return BadRequest($"İstemci bağlı değil: {clientId}");

        string? keyError = ValidateKey(recipient, "Alıcı");
        if(keyError is not null)
            return Conflict(keyError);

        List<RelayMessage> pendingMessages = messageStore.TakePending(clientId);
        List<InboxItem> inboxItems = pendingMessages.Select(message => ToInboxItem(message, recipient)).ToList();

        if(inboxItems.Count > 0)
            logger.LogInformation("{ClientId} inbox'tan {Count} mesaj aldı ({Mode})", clientId, inboxItems.Count,
                recipient.Mode == SessionMode.Secure ? $"{clientId} anahtarıyla yeniden şifrelendi" : "düz metin");

        return Ok(inboxItems);
    }

    [HttpGet("{messageId:guid}/file")]
    public IActionResult DownloadFile(Guid messageId)
    {
        string clientId = User.GetUsername();
        RelayMessage? message = messageStore.Find(messageId);

        if(message is null || message.Kind != MessageKind.File || message.FileContent is null)
            return NotFound("Dosya bulunamadı.");

        if(message.RecipientId != clientId)
            return StatusCode(StatusCodes.Status403Forbidden, "Bu dosyayı sadece alıcı indirebilir.");

        ClientSession? recipient = sessionService.Find(clientId);
        if(recipient is null)
            return BadRequest($"İstemci bağlı değil: {clientId}");

        string? keyError = ValidateKey(recipient, "Alıcı");
        if(keyError is not null)
            return Conflict(keyError);

        if(recipient.Mode == SessionMode.Secure)
        {
            byte[] payload = payloadCipher.Encrypt(recipient.AesKey!, message.FileContent);

            logger.LogInformation("PDF {ClientId} anahtarıyla yeniden şifrelendi: {PlainSize} byte -> {EncryptedSize} byte",
                clientId, message.FileContent.Length, payload.Length);

            return File(payload, "application/octet-stream", $"{message.FileName}.enc");
        }

        return File(message.FileContent, "application/pdf", message.FileName);
    }

    [HttpPost("{messageId:guid}/ack")]
    public IActionResult Acknowledge(Guid messageId)
    {
        string clientId = User.GetUsername();
        AcknowledgeResult result = messageStore.Acknowledge(messageId, clientId);

        switch(result)
        {
            case AcknowledgeResult.NotFound:
                return NotFound("Mesaj bulunamadı.");

            case AcknowledgeResult.NotRecipient:
                return StatusCode(StatusCodes.Status403Forbidden, "Sadece alıcı ACK gönderebilir.");

            case AcknowledgeResult.NotDelivered:
                return Conflict("Mesaj henüz teslim edilmedi, önce inbox çekilmeli.");
        }

        logger.LogInformation("ACK alındı: {MessageId} ({ClientId})", messageId, clientId);

        return Ok(messageStore.Find(messageId));
    }

    [HttpGet("{messageId:guid}")]
    public IActionResult GetStatus(Guid messageId)
    {
        RelayMessage? message = messageStore.Find(messageId);

        if(message is null)
            return NotFound("Mesaj bulunamadı.");

        string clientId = User.GetUsername();
        if(message.SenderId != clientId && message.RecipientId != clientId)
            return StatusCode(StatusCodes.Status403Forbidden, "Bu mesajı sadece gönderen veya alıcı görebilir.");

        return Ok(message);
    }
}
