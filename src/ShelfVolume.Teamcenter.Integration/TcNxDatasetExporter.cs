using System.Linq;

namespace ShelfVolume.Teamcenter;

/// <summary>
/// Downloads native CAD files (default: <c>.prt</c>) for Teamcenter ItemRevision UIDs via SOA DataManagement + FMS.
/// </summary>
public static class TcNxDatasetExporter
{
    /// <summary>Four-tier: logs in, exports, logs out.</summary>
    public static Task<IReadOnlyList<TcResolvedNativeFile>> ExportForFourTierAsync(
        TcAuthOptions auth,
        IReadOnlyList<TcItemRevisionRequest> requests,
        TcDatasetExportOptions options,
        CancellationToken cancellationToken = default)
    {
#if TEAMCENTER_SDK
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(options);
        return Task.Run(() =>
        {
            using var session = new TcFourTierSoaSession(auth);
            return ExportCore(session.NativeConnection, requests, options);
        }, cancellationToken);
#else
        _ = auth;
        _ = requests;
        _ = options;
        _ = cancellationToken;
        throw new PlatformNotSupportedException(TcBuildMessages.NoTeamcenterSdk);
#endif
    }

    /// <summary>Rich Client: uses <see cref="TcRichClientSoa.GetNativeConnection"/> (must run inside RAC / AW).</summary>
    public static Task<IReadOnlyList<TcResolvedNativeFile>> ExportForRichClientAsync(
        IReadOnlyList<TcItemRevisionRequest> requests,
        TcDatasetExportOptions options,
        CancellationToken cancellationToken = default)
    {
#if TEAMCENTER_SDK && TEAMCENTER_CLIENTX
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(options);
        return Task.Run(() =>
        {
            var connection = TcRichClientSoa.GetNativeConnection();
            return ExportCore(connection, requests, options);
        }, cancellationToken);
#else
        _ = requests;
        _ = options;
        _ = cancellationToken;
        throw new PlatformNotSupportedException(
            "Rich Client export requires TEAMCENTER_SDK and Teamcenter.ClientX.dll at build time.");
#endif
    }

#if TEAMCENTER_SDK
    static IReadOnlyList<TcResolvedNativeFile> ExportCore(
        Teamcenter.Soa.Client.Connection connection,
        IReadOnlyList<TcItemRevisionRequest> requests,
        TcDatasetExportOptions options)
    {
        Directory.CreateDirectory(options.DownloadDirectory);

        var dm = Teamcenter.Services.Strong.Core.DataManagementService.GetService(connection);
        var list = new List<TcResolvedNativeFile>(requests.Count);

        foreach (var req in requests)
        {
            try
            {
                var path = ExportOneRevision(connection, dm, req, options);
                list.Add(new TcResolvedNativeFile
                {
                    ItemRevisionUid = req.ItemRevisionUid,
                    PartNumber = req.PartNumber,
                    LocalPath = path,
                    Status = path is null ? "NoPrt" : "Ok",
                    Detail = path is null ? "No matching dataset/file under configured relations/filters." : null
                });
            }
            catch (Exception ex)
            {
                list.Add(new TcResolvedNativeFile
                {
                    ItemRevisionUid = req.ItemRevisionUid,
                    PartNumber = req.PartNumber,
                    LocalPath = null,
                    Status = "Error",
                    Detail = ex.Message
                });
            }
        }

        return list;
    }

    static string? ExportOneRevision(
        Teamcenter.Soa.Client.Connection connection,
        Teamcenter.Services.Strong.Core.DataManagementService dm,
        TcItemRevisionRequest req,
        TcDatasetExportOptions options)
    {
        var load = dm.LoadObjects(new[] { req.ItemRevisionUid });
        if (load.SizeOfPartialErrors() > 0)
            throw new InvalidOperationException("loadObjects returned partial errors for UID " + req.ItemRevisionUid);

        var rev = load.GetPlainObject(0) as Teamcenter.Soa.Client.Model.Strong.ItemRevision
                  ?? throw new InvalidOperationException("UID is not an ItemRevision (check input UIDs).");

        dm.GetProperties(new Teamcenter.Soa.Client.Model.ModelObject[] { rev }, options.DatasetRelationNames);

        Teamcenter.Soa.Client.Model.Strong.Dataset? chosen = null;
        foreach (var rel in options.DatasetRelationNames)
        {
            Teamcenter.Soa.Client.Model.Property prop;
            try
            {
                prop = rev.GetProperty(rel);
            }
            catch (Teamcenter.Soa.Client.NotLoadedException)
            {
                continue;
            }

            if (prop?.Value is not Teamcenter.Soa.Client.Model.ModelObject[] children)
                continue;

            foreach (var child in children)
            {
                if (child is not Teamcenter.Soa.Client.Model.Strong.Dataset ds)
                    continue;

                if (!string.IsNullOrEmpty(options.DatasetTypeContains))
                {
                    var typeProp = SafeStringProp(ds, "object_type");
                    if (typeProp is null ||
                        typeProp.IndexOf(options.DatasetTypeContains, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }

                chosen = ds;
                break;
            }

            if (chosen is not null)
                break;
        }

        if (chosen is null)
            return null;

        dm.GetProperties(new Teamcenter.Soa.Client.Model.ModelObject[] { chosen }, new[] { "ref_list" });
        var refProp = chosen.GetProperty("ref_list");
        if (refProp?.Value is not Teamcenter.Soa.Client.Model.ModelObject[] files)
            return null;

        var imanFiles = new List<Teamcenter.Soa.Client.Model.Strong.ImanFile>();
        foreach (var f in files)
        {
            if (f is not Teamcenter.Soa.Client.Model.Strong.ImanFile im)
                continue;

            dm.GetProperties(new Teamcenter.Soa.Client.Model.ModelObject[] { im }, new[] { "original_file_name" });
            var name = SafeStringProp(im, "original_file_name") ?? "";
            if (!MatchesSuffix(name, options.FileSuffixWhitelist))
                continue;

            imanFiles.Add(im);
        }

        if (imanFiles.Count == 0)
            return null;

        var bootstrap = GetFmsBootstrapUrl(connection);
        var targetDir = Path.Combine(options.DownloadDirectory, SanitizeUid(req.ItemRevisionUid));
        Directory.CreateDirectory(targetDir);

        var util = new Teamcenter.Soa.Client.FileManagementUtility(
            connection,
            null,
            null,
            new[] { bootstrap },
            targetDir);

        var resp = util.GetFiles(imanFiles.ToArray());
        var downloaded = resp.GetFiles();
        if (downloaded is null || downloaded.Length == 0)
            return null;

        dm.GetProperties(
            imanFiles.Select(im => (Teamcenter.Soa.Client.Model.ModelObject)im).ToArray(),
            new[] { "original_file_name" });
        for (var i = 0; i < downloaded.Length && i < imanFiles.Count; i++)
        {
            var orig = SafeStringProp(imanFiles[i], "original_file_name") ?? downloaded[i].Name;
            var dest = Path.Combine(targetDir, orig);
            if (!downloaded[i].FullName.Equals(dest, StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(dest))
                    File.Delete(dest);
                File.Move(downloaded[i].FullName, dest);
            }

            if (MatchesSuffix(orig, options.FileSuffixWhitelist))
                return dest;
        }

        return null;
    }

    static string GetFmsBootstrapUrl(Teamcenter.Soa.Client.Connection connection)
    {
        var ss = Teamcenter.Services.Strong.Core.SessionService.GetService(connection);
        var scoped = new Teamcenter.Services.Strong.Core._2006_03.Session.Session.ScopedPreferenceNames[1];
        scoped[0] = new Teamcenter.Services.Strong.Core._2006_03.Session.Session.ScopedPreferenceNames
        {
            names = new[] { "Fms_BootStrap_Urls" },
            scope = string.Empty
        };

        var prefs = ss.GetPreferences(scoped);
        var v = prefs.preferences[0].values[0];
        if (string.IsNullOrWhiteSpace(v))
            throw new InvalidOperationException("Preference Fms_BootStrap_Urls is empty.");
        return v;
    }

    static string? SafeStringProp(Teamcenter.Soa.Client.Model.ModelObject mo, string name)
    {
        try
        {
            var p = mo.GetProperty(name);
            return p?.StringValue;
        }
        catch
        {
            return null;
        }
    }

    static bool MatchesSuffix(string fileName, string[] suffixes)
    {
        foreach (var s in suffixes)
        {
            if (string.IsNullOrEmpty(s)) continue;
            if (fileName.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    static string SanitizeUid(string uid)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            uid = uid.Replace(c, '_');
        return uid.Length <= 120 ? uid : uid[..120];
    }
#endif
}
