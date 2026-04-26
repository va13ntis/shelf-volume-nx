using ShelfVolume.Teamcenter;

#if TEAMCENTER_SDK
using System.Net;
using Teamcenter.Schemas.Soa._2006_03.Exceptions;
using Teamcenter.Services.Strong.Core;
using Teamcenter.Services.Strong.Core._2006_03.Session;
using Teamcenter.Soa;
using Teamcenter.Soa.Client;
using Teamcenter.Soa.Exceptions;
#endif

namespace ShelfVolume.Teamcenter;

/// <summary>Four-tier SOA session (standalone). Dispose to logout.</summary>
public sealed class TcFourTierSoaSession : IDisposable
{
#if TEAMCENTER_SDK
    private readonly Connection _connection;
    private readonly ShelfHeadlessCredentialManager _credentialManager;
#endif

    public TcFourTierSoaSession(TcAuthOptions auth)
    {
#if TEAMCENTER_SDK
        ArgumentNullException.ThrowIfNull(auth);
        if (string.IsNullOrWhiteSpace(auth.ServerUrl))
            throw new ArgumentException("ServerUrl is required.", nameof(auth));

        _credentialManager = new ShelfHeadlessCredentialManager(auth);

        var proto = auth.ServerUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? SoaConstants.HTTP
            : auth.ServerUrl.StartsWith("tccs", StringComparison.OrdinalIgnoreCase)
                ? SoaConstants.TCCS
                : SoaConstants.IIOP;

        string? tccsEnv = null;
        if (proto == SoaConstants.TCCS)
        {
            var slash = auth.ServerUrl.IndexOf('/', StringComparison.Ordinal);
            var start = slash >= 0 ? slash + 2 : auth.ServerUrl.Length;
            tccsEnv = start < auth.ServerUrl.Length ? auth.ServerUrl[start..] : "";
        }

        _connection = new Connection(
            auth.ServerUrl,
            new CookieCollection(),
            _credentialManager,
            SoaConstants.REST,
            proto,
            false);

        if (proto == SoaConstants.TCCS && !string.IsNullOrEmpty(tccsEnv))
            _connection.SetOption(Connection.TCCS_ENV_NAME, tccsEnv);

        var sessionService = SessionService.GetService(_connection);
        try
        {
            _ = sessionService.Login(
                auth.User,
                auth.Password,
                auth.Group,
                auth.Role,
                "",
                auth.Discriminator);
        }
        catch (InvalidCredentialsException ex)
        {
            throw new InvalidOperationException("Teamcenter rejected credentials.", ex);
        }
        catch (CanceledOperationException ex)
        {
            throw new InvalidOperationException("Teamcenter login was canceled.", ex);
        }
#else
        _ = auth;
        throw new PlatformNotSupportedException(TcBuildMessages.NoTeamcenterSdk);
#endif
    }

#if TEAMCENTER_SDK
    /// <summary>Underlying SOA connection for DataManagementService / FileManagementUtility.</summary>
    public Connection NativeConnection => _connection;
#endif

    public void Dispose()
    {
#if TEAMCENTER_SDK
        try
        {
            SessionService.GetService(_connection).Logout();
        }
        catch
        {
            // ignored
        }
#endif
    }
}

#if TEAMCENTER_SDK
internal sealed class ShelfHeadlessCredentialManager : CredentialManager
{
    readonly string _user;
    readonly string _password;
    readonly string _group;
    readonly string _role;
    readonly string _discriminator;

    string _cachedGroup = "";
    string _cachedRole = "";

    public ShelfHeadlessCredentialManager(TcAuthOptions auth)
    {
        _user = auth.User;
        _password = auth.Password;
        _group = auth.Group;
        _role = auth.Role;
        _discriminator = auth.Discriminator;
        _cachedGroup = auth.Group;
        _cachedRole = auth.Role;
    }

    public int CredentialType => SoaConstants.CLIENT_CREDENTIAL_TYPE_STD;

    public string[] GetCredentials(InvalidCredentialsException e) =>
        new[] { _user, _password, _cachedGroup, _cachedRole, "", _discriminator };

    public string[] GetCredentials(InvalidUserException e) =>
        new[] { _user, _password, _cachedGroup, _cachedRole, "", _discriminator };

    public void SetGroupRole(string group, string role)
    {
        _cachedGroup = group;
        _cachedRole = role;
    }

    public void SetUserPassword(string user, string password, string discriminator)
    {
        _ = user;
        _ = password;
        _ = discriminator;
    }
}
#endif
