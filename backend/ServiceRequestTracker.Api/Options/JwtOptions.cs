namespace ServiceRequestTracker.Api.Options;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "ServiceRequestTracker";
    public string Audience { get; set; } = "ServiceRequestTrackerClient";
    public string SigningKey { get; set; } = string.Empty;
    public int ExpirationMinutes { get; set; } = 60;
}
