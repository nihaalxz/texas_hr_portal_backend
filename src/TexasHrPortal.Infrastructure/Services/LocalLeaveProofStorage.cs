using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using TexasHrPortal.Application.Interfaces;

namespace TexasHrPortal.Infrastructure.Services;

public sealed class LocalLeaveProofStorage : ILeaveProofStorage
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".webp"
    };

    private readonly string _rootPath;

    public LocalLeaveProofStorage(IConfiguration? configuration = null)
    {
        var configuredRoot = configuration?["Storage:RootPath"];
        _rootPath = !string.IsNullOrWhiteSpace(configuredRoot)
            ? Path.GetFullPath(configuredRoot.Trim())
            : Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "leave-proofs");
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<SavedLeaveProofFile> SaveAsync(long leaveRequestId, LeaveProofUploadFile file, CancellationToken ct = default)
    {
        if (file.SizeBytes <= 0 || file.SizeBytes > MaxFileSizeBytes)
            throw new ArgumentException($"Proof file '{file.FileName}' must be between 1 byte and 10 MB.");

        var originalName = Path.GetFileName(file.FileName);
        var ext = Path.GetExtension(originalName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            throw new ArgumentException($"Unsupported proof file type '{ext}'. Allowed: PDF, JPG, JPEG, PNG, WEBP.");

        var relFolder = leaveRequestId.ToString();
        var folderPath = Path.Combine(_rootPath, relFolder);
        Directory.CreateDirectory(folderPath);

        var safeFileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(folderPath, safeFileName);
        var relPath = Path.Combine(relFolder, safeFileName).Replace('\\', '/');

        await using var outStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await file.Content.CopyToAsync(outStream, ct);

        var contentType = string.IsNullOrWhiteSpace(file.ContentType)
            ? GuessContentType(ext)
            : file.ContentType;

        return new SavedLeaveProofFile(originalName, relPath, contentType, file.SizeBytes);
    }

    public Task<Stream?> OpenReadAsync(string storedRelativePath, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storedRelativePath);
        if (fullPath == null || !File.Exists(fullPath))
            return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteIfExistsAsync(string storedRelativePath, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storedRelativePath);
        if (fullPath != null && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
        return Task.CompletedTask;
    }

    private string? ResolveSafePath(string storedRelativePath)
    {
        if (string.IsNullOrWhiteSpace(storedRelativePath)) return null;
        var combined = Path.GetFullPath(Path.Combine(_rootPath, storedRelativePath));
        var rootFull = Path.GetFullPath(_rootPath);
        return combined.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) ? combined : null;
    }

    private static string GuessContentType(string ext) => ext.ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "application/octet-stream"
    };
}
