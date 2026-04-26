namespace ShelfVolume.Teamcenter;

/// <summary>Credentials and four-tier endpoint for SOA login (standalone / batch).</summary>
public sealed class TcAuthOptions
{
    /// <summary>Four-tier URL, for example <c>http://tcweb:7001/tc</c> or a <c>tccs://</c> URI.</summary>
    public string ServerUrl { get; init; } = "";

    public string User { get; init; } = "";
    public string Password { get; init; } = "";
    public string Group { get; init; } = "";
    public string Role { get; init; } = "";

    /// <summary>SOA connection discriminator (HelloTeamcenter uses a short application name).</summary>
    public string Discriminator { get; init; } = "ShelfVolume";
}
