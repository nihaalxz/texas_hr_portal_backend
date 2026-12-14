using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TexasHrPortal.Application.Interfaces;

namespace TexasHrPortal.Api.Controllers;

public abstract class ApiControllerBase : ControllerBase
{
    protected long GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return long.TryParse(raw, out var id) ? id : 0;
    }

    protected string GetCurrentUserEmail()
        => User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue("email") ?? string.Empty;

    protected string GetCurrentUserName()
        => User.FindFirstValue(ClaimTypes.Name) ?? GetCurrentUserEmail();

    protected static bool IsAuthorizedSyncKey(HttpRequest request, string? expectedKey)
    {
        if (string.IsNullOrWhiteSpace(expectedKey)) return false;
        if (!request.Headers.TryGetValue("X-SYNC-KEY", out var providedValues)) return false;
        var provided = providedValues.ToString();
        if (string.IsNullOrWhiteSpace(provided)) return false;

        var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    protected static List<LeaveProofUploadFile> ToProofUploads(IEnumerable<IFormFile>? files)
    {
        var list = new List<LeaveProofUploadFile>();
        if (files == null) return list;

        foreach (var file in files)
        {
            if (file == null || file.Length <= 0) continue;
            list.Add(new LeaveProofUploadFile(
                file.FileName,
                file.ContentType ?? "application/octet-stream",
                file.Length,
                file.OpenReadStream()));
        }

        return list;
    }
}
