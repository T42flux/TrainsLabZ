using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // The historical followup checks exercise the exported population (Harry's
    // Furnace queue and application-driver wait fields). Menu.First now selects
    // the original authored Free Drive, a different lineage with compiled VM
    // queue owners. Select the real legacy lineage explicitly, through the same
    // supported save-lineage resolver, instead of silently changing that test's
    // input or mutating a source-owned driver's DTO. Current authored Free Drive
    // is covered separately on all three routes by current-route-actions.
    private ShellSession LegacyFollowupFixture78(string map)
    {
        var route=_shellMenu!.Routes.Single(r=>r.Id==map);
        string directory=Path.GetDirectoryName(Path.GetFullPath(Path.Combine(_options.AssetsDir,route.RegisteredPath)))!;
        using var catalog=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"session_catalog.json")));
        string kuid=catalog.RootElement.GetProperty("primaryKuid").GetString()!;
        var identity=new SnapshotIdentity{MapId=map,SessionKuid=kuid};
        foreach(string name in SnapshotIdentityBuilder.HashFiles)
        {
            string path=Path.Combine(directory,name);
            identity.FileSha256[name]=File.Exists(path)?Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))):null;
        }
        var session=_shellMenu.ForSavedSession(map,kuid,identity)
            ??throw new InvalidDataException("The historical exported population is not registered.");
        if(session.AuthoredProfileId is not null||session.Kind!="local-sandbox")
            throw new InvalidDataException("The followup compatibility fixture resolved a different authored lineage.");
        Console.WriteLine("followup fixture: explicit exported lineage "+map+" "+kuid+
            " source_sessionSHA256="+identity.FileSha256["source_session.json"]);
        return session;
    }
}
