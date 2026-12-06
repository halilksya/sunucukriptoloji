using System.Text;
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
    private readonly ILogger<MessagesController> logger;

    public MessagesController(SessionService sessionService, MessageStore messageStore, FileStorageService fileStorageService, ILogger<MessagesController> logger)
    {
        this.sessionService = sessionService;
        this.messageStore = messageStore;
        this.fileStorageService = fileStorageService;
        this.logger = logger;
    }

    private string? ValidateParticipants(string senderId, string recipientId)
    {
        ClientSession? sender = sessionService.Find(senderId);
        ClientSession? recipient = sessionService.Find(recipientId);

        if(sender is null)
            return $"Gönderen istemci bağlı değil: {senderId}";

        if(recipient is null)
            return $"Alıcı istemci bağlı değil: {recipientId}";

        if(senderId == recipientId)
            return "İstemci kendisine mesaj gönderemez.";

        if(sender.Mode == SessionMode.Secure || recipient.Mode == SessionMode.Secure)
            return "Güvenli mod henüz desteklenmiyor.";

        return null;
    }

    [HttpPost("text")]
    public IActionResult SendText(SendTextRequest request)
    {
        string? participantError = ValidateParticipants(request.SenderId, request.RecipientId);
        if(participantError is not null)
            return BadRequest(participantError);

        if(string.IsNullOrEmpty(request.Text))
            return BadRequest("Mesaj metni boş olamaz.");

        RelayMessage message = new()
        {
            MessageId = Guid.NewGuid(),
            SenderId = request.SenderId,
            RecipientId = request.RecipientId,
            Kind = MessageKind.Text,
            Text = request.Text,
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
        string? participantError = ValidateParticipants(request.SenderId, request.RecipientId);
        if(participantError is not null)
            return BadRequest(participantError);

        if(request.File.Length == 0)
            return BadRequest("Dosya boş olamaz.");

        using MemoryStream memoryStream = new();
        await request.File.CopyToAsync(memoryStream);
        byte[] fileContent = memoryStream.ToArray();

        if(!fileContent.AsSpan().StartsWith(PdfSignature))
            return BadRequest("Sadece PDF dosyası gönderilebilir.");

        string savedPath = await fileStorageService.SaveAsync(request.SenderId, request.File.FileName, fileContent);

        RelayMessage message = new()
        {
            MessageId = Guid.NewGuid(),
            SenderId = request.SenderId,
            RecipientId = request.RecipientId,
            Kind = MessageKind.File,
            FileName = Path.GetFileName(request.File.FileName),
            FileSizeInBytes = fileContent.Length,
            FileContent = fileContent,
            CreatedAt = DateTimeOffset.UtcNow
        };

        messageStore.Add(message);

        logger.LogInformation("PDF alındı {SenderId} -> {RecipientId}: {FileName} ({FileSizeInBytes} byte), kaydedildi: {SavedPath}", message.SenderId, message.RecipientId, message.FileName, message.FileSizeInBytes, savedPath);
        
        return Ok(message);
    }

    [HttpGet("inbox/{clientId}")]
    public IActionResult GetInbox(string clientId)
    {
        if(sessionService.Find(clientId) is null)
            return BadRequest($"İstemci bağlı değil: {clientId}");

        List<RelayMessage> pendingMessages = messageStore.TakePending(clientId);

        if(pendingMessages.Count > 0)
            logger.LogInformation("{ClientId} inbox'tan {Count} mesaj aldı", clientId, pendingMessages.Count);

        return Ok(pendingMessages);
    }

    [HttpGet("{messageId:guid}/file")]
    public IActionResult DownloadFile(Guid messageId, [FromQuery] string clientId)
    {
        RelayMessage? message = messageStore.Find(messageId);

        if(message is null || message.Kind != MessageKind.File || message.FileContent is null)
            return NotFound("Dosya bulunamadı.");

        if(message.RecipientId != clientId)
            return StatusCode(StatusCodes.Status403Forbidden, "Bu dosyayı sadece alıcı indirebilir.");

        return File(message.FileContent, "application/pdf", message.FileName);
    }

    [HttpPost("{messageId:guid}/ack")]
    public IActionResult Acknowledge(Guid messageId, [FromQuery] string clientId)
    {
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

        return Ok(message);
    }
}