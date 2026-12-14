using System;

namespace TexasHrPortal.Application.Exceptions;

public sealed class AccountsPortalApiException : Exception
{
    public int StatusCode { get; }

    public AccountsPortalApiException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}
