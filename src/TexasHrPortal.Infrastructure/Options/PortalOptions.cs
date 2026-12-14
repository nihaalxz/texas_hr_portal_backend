namespace TexasHrPortal.Infrastructure.Options;

public sealed class AccountsPortalOptions
{
    public const string SectionName = "AccountsPortal";
    public string BaseUrl { get; set; } = "http://localhost:5028";
    public string ServiceKey { get; set; } = "tx_secure_service_key_999_32chars_long";
    public int TimeoutSeconds { get; set; } = 30;
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Key { get; set; } = "TexasHrPortalDevSecretKey2026!MustBe64CharsLongForHmacSha256Security!!";
    public string Issuer { get; set; } = "texas_hr_portal";
    public string Audience { get; set; } = "texas_hr_portal_clients";
    public int ExpiryHours { get; set; } = 8;
}

public sealed class SyncOptions
{
    public const string SectionName = "Sync";
    public string ApiKey { get; set; } = "730f173df8e40c2284961c1b7e1333610f4158e2a2954fc3c2cfd908b43ffb5b";
}
