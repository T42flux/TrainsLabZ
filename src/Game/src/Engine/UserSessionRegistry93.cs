using System.Text.Json;
using System.Text;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed class OpenedUserSession93
{
    public PreparedUserSession93 Prepared { get; }
    public UserSessionSaveIdentity93 SaveIdentity { get; }
    public string RegistryRoot { get; }
    public string EditorEnvelope { get; }
    internal OpenedUserSession93(PreparedUserSession93 prepared,UserSessionSaveIdentity93 identity,string root,string envelope)
    {Prepared=prepared;SaveIdentity=identity;RegistryRoot=root;EditorEnvelope=envelope;}
    public UserSessionLaunchContext93 OpenLaunch(string originalAssetsRoot,string originalCataloguePath,string stockAchievementPath)
        =>UserSessionLaunchContext93.OpenWithProgress93(this,originalAssetsRoot,originalCataloguePath,stockAchievementPath);
}

/// <summary>Create-only atomic registry. Older published GUID directories and failed
/// staging directories are retained. No writer opens packaged/original sources.</summary>
public sealed partial class UserSessionRegistry93
{
    private const string Schema="trainslabz-user-session-registry/1";
    private const string Owner="TrainzLab.Build93.UserSessions";
    [System.Text.Json.Serialization.JsonSourceGenerationOptions(
        GenerationMode=System.Text.Json.Serialization.JsonSourceGenerationMode.Metadata,WriteIndented=true)]
    [System.Text.Json.Serialization.JsonSerializable(typeof(Ownership))]
    [System.Text.Json.Serialization.JsonSerializable(typeof(EnvelopeContext))]
    [System.Text.Json.Serialization.JsonSerializable(typeof(Manifest))]
    [System.Text.Json.Serialization.JsonSerializable(typeof(UserSessionBase93))]
    private sealed partial class PublicationJson98 : System.Text.Json.Serialization.JsonSerializerContext;

    internal static System.Text.Json.Serialization.Metadata.JsonTypeInfo<UserSessionBase93> BaseContract98
        =>PublicationJson98.Default.UserSessionBase93;
    private sealed record Ownership(string Schema,string Owner);
    private sealed record EnvelopeContext(string Path,string ManifestSha256);
    private sealed record Manifest(string Schema,string Owner,string UserId,UserSessionBase93 Base,Dictionary<string,string> Files);
    private readonly string state,originalRoot,cataloguePath;
    public string Root { get; }
    internal string State => state;
    private static readonly string[] Members={"source.json","catalogue.json","navigation.json","authoring.json","base.json","projection-entry.json","editor-context.json"};

    public UserSessionRegistry93(string stateDirectory,string originalAssetsRoot,string originalCataloguePath)
    {
        state=Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppLinkPolicy95.FromOwnerRoot(stateDirectory)));
        originalRoot=Path.TrimEndingDirectorySeparator(Path.GetFullPath(originalAssetsRoot));cataloguePath=Path.GetFullPath(originalCataloguePath);
        Root=PlayerDataLayout98.UserSessions(state);
        bool resolvedView = PreparedRuntimeScenes98.OwnsResolvedView98(state, originalRoot);
        if(Within(originalRoot,state)||Within(state,originalRoot)&&!resolvedView||!Within(originalRoot,cataloguePath)||
            Within(Root,originalRoot)||Within(originalRoot,Root)||
            state.Contains(".tzarc",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Registry requires a separate actual user-state root.");
        NoLinks(state);
    }
    internal static bool Within(string root,string path)=>string.Equals(root,path,StringComparison.OrdinalIgnoreCase)||path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    internal static void NoLinks(string path)
    {
        for(string? at=Path.GetFullPath(path);at is not null;at=Path.GetDirectoryName(at))
            if(AppLinkPolicy95.IsForeignAlias(at))
                throw new IOException("User registry cannot traverse a reparse alias.");
    }
    private static void Id(string id)
    {if(!Guid.TryParseExact(id,"N",out var value)||value.ToString("N")!=id)throw new InvalidDataException("User session ID is not canonical.");}
    private string OwnershipMarker98 => Path.Combine(Root, "registry93.json");

    private bool HasRegistryEntries98()
    {
        if (!Directory.Exists(Root)) return false;
        NoLinks(Root);
        foreach (string entry in Directory.EnumerateFileSystemEntries(Root))
        {
            if (Path.GetFileName(entry) != PartitionedNativeProfileImports98.StoreDirectory98 ||
                !Directory.Exists(entry)) return true;
            NoLinks(entry);
        }
        return false;
    }

    private void RequireOwnership(bool create)
    {
        NoLinks(Root);string marker=OwnershipMarker98;
        if(!File.Exists(marker)&&create)
        {
            if(HasRegistryEntries98()&&!File.Exists(marker))
                throw new IOException("Existing content root has no registry ownership marker.");
            Directory.CreateDirectory(Root);
            string stage=Path.Combine(Path.GetDirectoryName(Root)!,".registry93-"+Guid.NewGuid().ToString("N")+".pending");
            try
            {
                Write(stage,JsonSerializer.SerializeToUtf8Bytes(new Ownership(Schema,Owner),PublicationJson98.Default.Ownership));
                try { File.Move(stage,marker); }
                catch(IOException) when(File.Exists(marker)) { } // A simultaneous first publication may win.
            }
            finally
            {
                try { File.Delete(stage); }
                catch(Exception cleanup) when(cleanup is IOException or UnauthorizedAccessException)
                {
                    DebugLog.Add(DebugSeverity.Warning,"user-sessions","Registry marker stage retained: "+cleanup.Message);
                }
            }
        }
        var owner=JsonSerializer.Deserialize(Read(marker,4096),PublicationJson98.Default.Ownership);
        if(owner!=new Ownership(Schema,Owner))throw new InvalidDataException("Different user registry owner/schema.");
    }
    public IReadOnlyList<string> PublishedIds()
    {
        if (!File.Exists(OwnershipMarker98) && !HasRegistryEntries98() && !File.Exists(OwnershipMarker98))
            return Array.Empty<string>();
        RequireOwnership(false);
        string sessions=Path.Combine(Root,"user-sessions");NoLinks(sessions);
        if(!Directory.Exists(sessions))return Array.Empty<string>();
        var result=new List<string>();
        foreach(string directory in Directory.EnumerateDirectories(sessions))
        {
            string name=Path.GetFileName(directory);if(name.StartsWith(".stage-",StringComparison.Ordinal))continue;
            try
            {
                Id(name);NoLinks(directory);
                if(!File.Exists(Path.Combine(directory,"manifest.json")))
                    throw new InvalidDataException("Published session has no manifest.");
                result.Add(name);
            }
            catch(Exception error) when(error is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                DebugLog.Add(DebugSeverity.Warning,"user-sessions","Ignoring invalid publication directory "+name+": "+error.Message);
            }
        }
        return result.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    }
    public OpenedUserSession93 Publish(PreparedUserSession93 prepared,string editorEnvelope,IReadOnlySet<string> canonicalTargets)
        => PublishPinned98(prepared,editorEnvelope,canonicalTargets,null);

    internal OpenedUserSession93 PublishPinned98(PreparedUserSession93 prepared,string editorEnvelope,
        IReadOnlySet<string> canonicalTargets,string? expectedManifest)
    {
        Id(prepared.UserId);RequireOwnership(true);
        string destination=Path.Combine(Root,"user-sessions",prepared.UserId);
        NoLinks(destination);if(File.Exists(destination)||Directory.Exists(destination))throw new IOException("Preserve existing published version.");
        string envelope=Path.GetFullPath(editorEnvelope);
        if(!Within(state,envelope)||Within(Root,envelope))throw new InvalidDataException("Editor envelope must be separately saved under this user's state root.");
        var document=SurveyorAuthoringStore93.OpenPinned98(envelope,expectedManifest);
        var original=OriginalInputs(prepared.Base);
        var author=new SurveyorAuthoring93(document,false,true);author.BindCompiledRuleMetadata93(original.Catalogue,original.Source,prepared.Base.RuntimeSessionId);
        using var parsed=JsonDocument.Parse(original.Source);
        var pair=author.ProjectUserSession93(parsed.RootElement,prepared.DataPath);
        var fresh=UserSessionCatalogue93.Prepare(prepared.UserId,prepared.Base,original.Catalogue,original.Source,document,pair,
            PublishedIds().ToHashSet(StringComparer.Ordinal),canonicalTargets);
        if(fresh.CatalogueSha256!=prepared.CatalogueSha256||fresh.SourceDataSha256!=prepared.SourceDataSha256||fresh.Navigation().Write()!=prepared.Navigation().Write())
            throw new InvalidDataException("Prepared content differs from the actual saved editor envelope.");
        var bytes=new Dictionary<string,byte[]>(StringComparer.Ordinal)
        {
            ["source.json"]=fresh.SourceBytes(),["catalogue.json"]=fresh.CatalogueBytes(),
            ["navigation.json"]=Encoding.UTF8.GetBytes(fresh.Navigation().Write()),["authoring.json"]=author.Encode(),
            ["base.json"]=JsonSerializer.SerializeToUtf8Bytes(fresh.Base,BaseContract98),
            ["projection-entry.json"]=JsonSerializer.SerializeToUtf8Bytes(pair.CompiledEntry),
            ["editor-context.json"]=JsonSerializer.SerializeToUtf8Bytes(new EnvelopeContext(envelope,expectedManifest??
                SurveyorAuthoring93.Hash(Read(Path.Combine(envelope,"surveyor93.json"),8*1024*1024))),PublicationJson98.Default.EnvelopeContext)
        };
        string parent=Path.GetDirectoryName(destination)!;Directory.CreateDirectory(parent);NoLinks(parent);
        string stage=Path.Combine(parent,".stage-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        // Every failure leaves this stage for inspection; no finally-delete and
        // no fallback that overwrites an earlier published directory.
        foreach(var pairBytes in bytes)Write(Path.Combine(stage,pairBytes.Key),pairBytes.Value);
        var manifest=new Manifest(Schema,Owner,fresh.UserId,fresh.Base,bytes.ToDictionary(p=>p.Key,p=>SurveyorAuthoring93.Hash(p.Value),StringComparer.Ordinal));
        Write(Path.Combine(stage,"manifest.json"),JsonSerializer.SerializeToUtf8Bytes(manifest,PublicationJson98.Default.Manifest));
        var verified=OpenDirectory(stage,fresh.UserId,canonicalTargets);
        CommitPublicationDirectory98(parent, stage, destination);
        return verified;
    }

    private static void CommitPublicationDirectory98(string parent, string stage, string destination)
    {
        for (int retry = 0; ; retry++)
        {
            NoLinks(parent);
            NoLinks(stage);
            if (Directory.Exists(destination) || File.Exists(destination))
                throw new IOException("Concurrent publication already owns this ID; stage retained.");
            try
            {
                global::TrainzLab.Engine.Surveyor.SaveIntegration.SurveyorSaveArtifactFileSystem.MoveNewDirectory98(stage, destination);
                return;
            }
            catch (Exception error) when (OperatingSystem.IsWindows() && retry < 4 &&
                (error is IOException or UnauthorizedAccessException) &&
                (unchecked((uint)error.HResult) is 0x80070005u or 0x80070020u or 0x80070021u))
            {
                // An open child without delete sharing can reject the atomic rename.
                System.Threading.Thread.Sleep(25 << retry);
            }
        }
    }

    internal string RequirePublicationDirectory93(string userId)
    {
        Id(userId);RequireOwnership(false);
        string directory=Path.Combine(Root,"user-sessions",userId);
        NoLinks(directory);
        if(!File.Exists(Path.Combine(directory,"manifest.json")))
            throw new InvalidDataException("User publication is not registered.");
        return directory;
    }
    public OpenedUserSession93 Open(string userId,IReadOnlySet<string> canonicalTargets)
        =>OpenDirectory(RequirePublicationDirectory93(userId),userId,canonicalTargets);
    private OpenedUserSession93 OpenDirectory(string directory,string userId,IReadOnlySet<string> targets)
    {
        NoLinks(directory);byte[] manifestBytes=Read(Path.Combine(directory,"manifest.json"),64*1024);
        var manifest=JsonSerializer.Deserialize(manifestBytes,PublicationJson98.Default.Manifest)??throw new InvalidDataException("Missing user publication manifest.");
        if(manifest.Schema!=Schema||manifest.Owner!=Owner||manifest.UserId!=userId||manifest.Files is null||
            !manifest.Files.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(Members)||
            !Directory.EnumerateFileSystemEntries(directory).Select(Path.GetFileName).ToHashSet(StringComparer.Ordinal).SetEquals(Members.Append("manifest.json")))
            throw new InvalidDataException("User publication membership/owner/identity differs.");
        var files=Members.ToDictionary(n=>n,n=>Read(Path.Combine(directory,n),n=="catalogue.json"?32*1024*1024:8*1024*1024));
        foreach(var item in files)if(SurveyorAuthoring93.Hash(item.Value)!=manifest.Files[item.Key])throw new InvalidDataException("Published file hash differs: "+item.Key);
        var basis=JsonSerializer.Deserialize(files["base.json"],BaseContract98)??throw new InvalidDataException("Missing base provenance.");
        if(basis!=manifest.Base)throw new InvalidDataException("Manifest/base provenance differs.");
        var document=SurveyorAuthoring93.Decode(files["authoring.json"]);
        var envelope=JsonSerializer.Deserialize(files["editor-context.json"],PublicationJson98.Default.EnvelopeContext)??throw new InvalidDataException("Missing native editor envelope context.");
        envelope = envelope with { Path = PlayerDataLayout98.Relocate(state, AppLinkPolicy95.FromOwnerRoot(envelope.Path)) };
        if(!Within(state,Path.GetFullPath(envelope.Path))||Within(Root,Path.GetFullPath(envelope.Path))||
            SurveyorAuthoring93.Hash(Read(Path.Combine(envelope.Path,"surveyor93.json"),8*1024*1024))!=envelope.ManifestSha256)
            throw new InvalidDataException("Original saved editor envelope changed or escaped user state.");
        var actualDocument=SurveyorAuthoringStore93.Open(envelope.Path);
        if(JsonSerializer.Serialize(actualDocument,SurveyorAuthoring93.Json)!=JsonSerializer.Serialize(document,SurveyorAuthoring93.Json))
            throw new InvalidDataException("Publication and actual editor authoring differ.");
        var original=OriginalInputs(basis);using var entry=JsonDocument.Parse(files["projection-entry.json"]);
        var prepared=UserSessionCatalogue93.Prepare(userId,basis,original.Catalogue,original.Source,document,
            new(files["source.json"],entry.RootElement.Clone()),new HashSet<string>(),targets);
        if(!prepared.CatalogueBytes().AsSpan().SequenceEqual(files["catalogue.json"])||
            prepared.Navigation().Write()!=Encoding.UTF8.GetString(files["navigation.json"]))
            throw new InvalidDataException("Persisted catalogue/navigation differs from current guarded preparation.");
        var identity=new UserSessionSaveIdentity93(1,userId,prepared.RuntimeSessionId,manifest.Files["authoring.json"],prepared.SourceDataSha256,
            prepared.CatalogueSha256,manifest.Files["navigation.json"],SurveyorAuthoring93.Hash(manifestBytes),basis);
        return new(prepared,identity,Root,envelope.Path);
    }
    private (byte[] Catalogue,byte[] Source) OriginalInputs(UserSessionBase93 basis)
    {
        byte[] catalogue=ReadOriginal(cataloguePath,32*1024*1024);
        var parsed=JsonSerializer.Deserialize<CompiledSessionCatalog83>(catalogue,CompiledSessionCatalog83.JsonOptions)??throw new InvalidDataException("Missing current original catalogue.");parsed.ValidateOrThrow();
        var entries=parsed.Sessions.Where(s=>s.SessionId==basis.RuntimeSessionId).ToArray();if(entries.Length!=1)throw new InvalidDataException("Current original base session missing/ambiguous.");
        string relative=entries[0].DataPath;
        if(relative.Contains('\\')||relative.Contains(':')||relative.Contains(".tzarc",StringComparison.OrdinalIgnoreCase)||relative.Split('/').Any(p=>p is "" or "." or ".."))throw new InvalidDataException("Original data path escaped source owner.");
        string path=Path.GetFullPath(Path.Combine(originalRoot,relative));if(!Within(originalRoot,path))throw new InvalidDataException("Foreign original source path.");
        byte[] source=ReadOriginal(path,8*1024*1024);
        if(SurveyorAuthoring93.Hash(catalogue)!=basis.CatalogueSha256||SurveyorAuthoring93.Hash(source)!=basis.DataSha256)
            throw new InvalidDataException("Current original base bytes changed; explicitly re-prepare a new user version.");
        return(catalogue,source);
    }
    private static byte[] ReadOriginal(string path,int max)
    {using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);if(f.Length>max)throw new InvalidDataException("Bounded source extent exceeded.");byte[] b=new byte[checked((int)f.Length)];f.ReadExactly(b);return b;}
    private static byte[] Read(string path,int max){NoLinks(path);return ReadOriginal(path,max);}
    private static void Write(string path,byte[] data)
    {NoLinks(path);using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);file.Write(data);file.Flush(true);}
}
