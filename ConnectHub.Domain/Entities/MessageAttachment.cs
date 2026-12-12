namespace ConnectHub.Domain.Entities;

public class MessageAttachment
{
    public int Id { get; set; }

    public int MessageId { get; set; }

    public string OriginalFileName { get; set; } = string.Empty;

    public string StoredFileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/octet-stream";

    public string AttachmentType { get; set; } = "Document";

    public long FileSizeBytes { get; set; }

    // Relative path only; never store a user-supplied physical path.
    public string StoragePath { get; set; } = string.Empty;

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public Message Message { get; set; } = null!;
}
