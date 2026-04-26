namespace ShelfVolume.Teamcenter;

internal static class TcBuildMessages
{
    internal const string NoTeamcenterSdk =
        "Teamcenter SOA .NET assemblies were not found at build time. Set the TEAMCENTER_SOA_NET_LIBS " +
        "environment variable to the directory that contains Teamcenter.Soa.Client.dll (modern layout) " +
        "or TcSoaClient.dll (legacy HelloTeamcenter layout), then rebuild this project.";
}
