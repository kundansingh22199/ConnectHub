namespace ConnectHub.Application.DTOs
{
    public class AttachmentResponse
    {
        public int Id { get; set; }
        public string OriginalFileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public string AttachmentType { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public string Url { get; set; } = string.Empty;
    }
}
