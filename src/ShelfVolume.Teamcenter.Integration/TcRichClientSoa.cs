#if TEAMCENTER_SDK && TEAMCENTER_CLIENTX
using Teamcenter.ClientX;
using Teamcenter.Soa.Client;
#endif

namespace ShelfVolume.Teamcenter;

/// <summary>
/// Rich Client (Active Workspace / RAC) entry: reuse the existing SOA <see cref="Connection"/>.
/// Requires Teamcenter.ClientX.dll next to your other SOA client libraries.
/// </summary>
public static class TcRichClientSoa
{
#if TEAMCENTER_SDK && TEAMCENTER_CLIENTX
    /// <summary>Returns the SOA connection owned by the running Teamcenter Rich Client session.</summary>
    public static Connection GetNativeConnection() => Session.GetConnection();
#else
    /// <summary>Not available: rebuild with Teamcenter.ClientX.dll present under TEAMCENTER_SOA_NET_LIBS.</summary>
    public static object GetNativeConnection() =>
        throw new PlatformNotSupportedException(
            "Rich Client SOA bridge requires TEAMCENTER_SDK and Teamcenter.ClientX.dll " +
            "(define TEAMCENTER_CLIENTX at build time).");
#endif
}
