using System;

namespace TexasHrPortal.Domain.Entities;

public sealed class HrLeaveProof
{
    public long Id { get; set; }
    public long LeaveRequestId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoredRelativePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public HrLeaveRequest? LeaveRequest { get; set; }
}
