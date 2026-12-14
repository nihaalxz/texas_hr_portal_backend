using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TexasHrPortal.Application.Interfaces;

public sealed record LeaveProofUploadFile(
    string FileName,
    string ContentType,
    long SizeBytes,
    Stream Content
);

public sealed record SavedLeaveProofFile(
    string FileName,
    string StoredRelativePath,
    string ContentType,
    long SizeBytes
);

public interface ILeaveProofStorage
{
    Task<SavedLeaveProofFile> SaveAsync(long leaveRequestId, LeaveProofUploadFile file, CancellationToken ct = default);
    Task<Stream?> OpenReadAsync(string storedRelativePath, CancellationToken ct = default);
    Task DeleteIfExistsAsync(string storedRelativePath, CancellationToken ct = default);
}
