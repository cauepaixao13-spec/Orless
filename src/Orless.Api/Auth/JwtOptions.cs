namespace Orless.Api.Auth;

public class JwtOptions
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "Orless";
    public string Audience { get; set; } = "Orless.Client";
    public int ExpiresMinutes { get; set; } = 60;
}
