namespace BlazorUITestDesign.Api.Features.Auth;

/// <summary>
/// The "Auth" section. SigningKey and DemoUser belong in user-secrets (or environment variables on a server),
/// never in appsettings.json: appsettings only shows their shape with empty values.
/// </summary>
public sealed class AuthOptions
{
    public const string Section = "Auth";

    /// <summary>Who issued the token ("iss"); checked when a token comes back.</summary>
    public string Issuer { get; set; } = "BlazorUITestDesign.Api";

    /// <summary>Who the token is for ("aud"); checked when a token comes back.</summary>
    public string Audience { get; set; } = "BlazorUITestDesign.Ui";

    public int TokenMinutes { get; set; } = 60;

    /// <summary>HMAC-SHA256 key, at least 32 characters. Missing: a random key per run (tokens die on restart).</summary>
    public string SigningKey { get; set; } = "";

    /// <summary>The one user allowed to sign in. No user table: this is a test bed.</summary>
    public DemoUserOptions DemoUser { get; set; } = new();
}

public sealed class DemoUserOptions
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
}
