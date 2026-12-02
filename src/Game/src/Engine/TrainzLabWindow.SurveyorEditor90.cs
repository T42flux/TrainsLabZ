#if TRAINZLAB_SURVEYOR_90S1
using System.ComponentModel;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine.Surveyor.Backend19;
using TrainzLab.Engine.Surveyor.CoreOperations18;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.LayerIntegration;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend21;
using TrainzLab.Engine.Surveyor.Backend22;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Platform;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private SurveyorEditorSession? _surveyorEditor90;
    private NativeSessionRandom? _surveyorRandom98;
    private SurveyorEditorDesktop? _surveyorDesktop90;
    private SurveyorS1Catalog? _surveyorResources90;
    private SurveyorDormantSceneryScope26? _surveyorDormantResources26;
    private SurveyorTrainVisibility90? _surveyorTrainVisibility90;
    private bool _surveyorDiscard90,_surveyorDiscardAuthorized90,_surveyorWindowClose90;
    private bool _surveyorPointer90,_surveyorCamera90;
    private readonly SurveyorNativeNavigation93 _surveyorNativeNavigation93=new();
    private string? _surveyorHostCapture90, _surveyorToolFeedback98;
    private Vector4 _surveyorRuleTapBounds98;
    private SvDialog96? _surveyorRuleTapDialog98;
    private string _surveyorIntakeMessage90="";
    private SurveyorContent90? _surveyorPending90,_surveyorCurrentContent90;
    private ShellSession? _surveyorSceneSession90;
    private string? _surveyorReopen90;
    private readonly Dictionary<string,(long Stamp,long Length,SurveyorContent90? Content,string? Error)> _surveyorDescriptors90=new(StringComparer.Ordinal);
    private sealed record SurveyorContent90(string Bundle,string Resources,string SceneObs,string SceneGround,string SceneTrack,
        string Mapping,string Assembly,string SceneProfile,string SceneAssetsRoot,int User,IReadOnlyDictionary<string,string> Pins,bool SessionScope=false,byte Layer=0,string? VerifiedPackagedOriginal22=null,SurveyorAuthoringDocument93? Authoring93=null,string? AuthoringEnvelope93=null,SurveyorRecoveryMetadata93? Recovery93=null,string? OriginalBundle28=null,bool RouteOnly98=false,bool HighlandCheckpoint98=false,ClassicRouteEditorSource98? ClassicSource98=null,string? ClassicLocalSessionId98=null,string? ClassicSessionDraftBaseManifest98=null);
    private sealed class SurveyorDiscardOwner90 : IDisposable
    {
        private SurveyorEditorSession? _editor;
        internal SurveyorDiscardOwner90(SurveyorEditorSession editor)=>_editor=editor;
        public void Dispose(){var actual=_editor;_editor=null;actual?.DiscardAndClose();}
    }
    // fix-20261103: StateDir is null unless --state-dir is passed; use the same default as saves.
    private string SurveyorStateRoot90=>Path.GetFullPath(_options.StateDir??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TrainzLab"));
    private bool SurveyorOverlayOwnsInput98=>_shellSettingsOpen||_driverSettingsOpen||_sourceHelpOpen78||AchievementsOwnsInput98;
    private bool SurveyorTextOwnsInput90=>_shellState==ShellStateKind.Surveyor&&!SurveyorOverlayOwnsInput98&&
        !_surveyorDiscard90&&(_surveyorDesktop90 is{TextEntryActive90:true}||SurveyorDialogTextOwns96);
    private static bool SurveyorInputFailure90(Exception error)=>error is IOException or UnauthorizedAccessException or InvalidDataException or FormatException or OverflowException or InvalidOperationException or ArgumentException or NotSupportedException or KeyNotFoundException or JsonException or AggregateException;
    private static string SurveyorMember90(string root,string relative)
    {
        string name=relative.Replace('\\','/');
        if(name.StartsWith('/')||name.Contains(':')||name.Split('/').Any(s=>s is "" or "." or ".."))throw new InvalidDataException("Unsafe packaged editor member.");
        string directory=Path.GetFullPath(root),path=Path.GetFullPath(Path.Combine(directory,name.Replace('/',Path.DirectorySeparatorChar)));
        for(var info=new DirectoryInfo(Path.GetDirectoryName(path)!);info is not null&&info.FullName.Length>=directory.Length;info=info.Parent)
            if(info.Exists&&(info.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(info))throw new IOException("Packaged editor content cannot follow linked directories.");
        if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Packaged editor content cannot follow linked files.");
        return path;
    }
    private ShellSession? SurveyorBrowserSession90(bool routeBrowser)
    {
        var selected = ResolveSurveyorBrowserSession98(routeBrowser ? _shellSessions.FirstOrDefault() : _browserSession);
        // A route-only Free Drive has no profile bank to edit. Route editing
        // can use an installed fresh editor profile, while Edit Session still
        // operates on the specific saved or authored profile the player chose.
        if (routeBrowser && selected is not null && TryClassicRouteEditor98(selected.RouteId) is { } classic)
            return classic.Create();
        return routeBrowser && selected is { RouteQuickDrive115: true }
            ? PackagedFreshSession98(selected.RouteId) ??
              (selected.RouteId == HighlandProfile4Placement98.Map
                  ? _shellSessions.FirstOrDefault(session => HighlandProfile4Session98.Matches(session.RouteId, session.AuthoredProfileId ?? ""))
                  : null) ?? selected
            : selected;
    }
    private readonly Dictionary<string, (long Stamp, long Length, ClassicRouteEditorSource98 Source)> _classicEditorSources98
        = new(StringComparer.Ordinal);

    private ClassicRouteEditorSource98? TryClassicRouteEditor98(string mapId)
    {
        string map = SurveyorMember90(_options.AssetsDir, "maps/" + mapId);
        string descriptor = SurveyorMember90(map, ClassicRouteEditorSource98.Descriptor);
        var info = new FileInfo(descriptor);
        if (!info.Exists) return null;
        if (_classicEditorSources98.TryGetValue(descriptor, out var cached) &&
            cached.Stamp == info.LastWriteTimeUtc.Ticks && cached.Length == info.Length)
            return cached.Source;
        using var content = JsonDocument.Parse(File.ReadAllBytes(descriptor));
        var source = ReadClassicRouteEditor98(mapId, map, content.RootElement);
        _classicEditorSources98[descriptor] = (info.LastWriteTimeUtc.Ticks, info.Length, source);
        return source;
    }

    private static ClassicRouteEditorSource98 ReadClassicRouteEditor98(string mapId, string map, JsonElement descriptor)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(SurveyorMember90(map, "manifest.json")));
        return ClassicRouteEditorSource98.Read(mapId, manifest.RootElement, descriptor);
    }

    private ShellSession? ResolveSurveyorBrowserSession98(ShellSession? selected)
        =>selected is { RouteId: NativeRouteContent111.Rosworth }&&selected.Id==RosworthFreeDrive922.SessionId
            ?RosworthEditorSession97f11()??selected:selected;

    private ShellSession? RosworthEditorSession97f11()
    {
        string map = NativeRouteContent111.Rosworth;
        string path = Path.Combine(_options.AssetsDir, "maps", map, "surveyor", "default-session", "source.json");
        if (!File.Exists(path)) return null;
        using var source = JsonDocument.Parse(File.ReadAllBytes(path));
        var row = source.RootElement;
        string profile = row.GetProperty("id").GetString()!;
        return new ShellSession { Id=profile, AuthoredProfileId=profile, RouteId=map,
            SourceIdentity=row.GetProperty("kuid").GetString()!, Name=row.GetProperty("name").GetString()!,
            State="playable", Kind="authored" };
    }
    private SurveyorContent90 ReadSurveyorContent90(ShellSession session,bool verifyBytes)
        => ReadSurveyorContent90(session, verifyBytes, out _);

    private static Dictionary<string,string> ReadSurveyorDescriptorPins98(string assets,JsonElement members,bool verifyBytes)
    {
        var pins = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

        (string Name,string Path,string Digest) ReadDescriptor(JsonElement row)
        {
            string name = row.GetProperty("path").GetString() ??
                throw new InvalidDataException("Missing editor member path.");
            string digest = row.GetProperty("sha256").GetString() ?? "";
            string path = SurveyorMember90(assets,name);
            if (digest.Length != 64 || digest.Any(c => !Uri.IsHexDigit(c)))
                throw PinError(name);
            return (name,path,digest.ToLowerInvariant());
        }
        static InvalidDataException PinError(string name)
            => new("Editor content is missing or has duplicate/unpinned members: "+name);
        static void VerifyBytes((string Name,string Path,string Digest) pin)
        {
            using var stream = File.OpenRead(pin.Path);
            if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(pin.Digest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Editor member hash changed: "+pin.Name);
        }

        int workers = verifyBytes && OperatingSystem.IsWindows() && members.GetArrayLength() >= 512
            ? Math.Min(4,RoutePreparation926.Workers) : 1;
        using var timing = verifyBytes ? new LoadTiming($"Surveyor browser packaged pins ({workers} workers)") : null;
        if (workers == 1)
        {
            foreach (var row in members.EnumerateArray())
            {
                var pin = ReadDescriptor(row);
                if (!pins.TryAdd(pin.Path,pin.Digest) || !File.Exists(pin.Path)) throw PinError(pin.Name);
                if (verifyBytes) VerifyBytes(pin);
            }
            return pins;
        }

        var rows = members.EnumerateArray().ToArray();
        var candidates = new (string Name,string Path,string Digest)?[rows.Length];
        var errors = new Exception?[rows.Length];
        System.Threading.Tasks.Parallel.For(0,rows.Length,
            new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers }, index =>
            {
                try
                {
                    var pin = ReadDescriptor(rows[index]);
                    candidates[index] = pin;
                    if (!File.Exists(pin.Path)) throw PinError(pin.Name);
                    VerifyBytes(pin);
                }
                catch (Exception error) when (SurveyorInputFailure90(error) || error is UnauthorizedAccessException)
                {
                    errors[index] = error;
                }
            });
        for (int index = 0; index < rows.Length; index++)
        {
            if (candidates[index] is { } pin && !pins.TryAdd(pin.Path,pin.Digest))
                throw PinError(pin.Name);
            if (errors[index] is { } error)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        }
        return pins;
    }

    private SurveyorContent90 ReadSurveyorContent90(ShellSession session,bool verifyBytes,
        out SurveyorNativeRoute? verifiedBundle)
    {
        verifiedBundle = null;
        string assets=Path.GetFullPath(_options.AssetsDir),map=Path.Combine(assets,"maps",session.RouteId);
        bool routeOnly98 = session.Kind == ClassicRouteEditorSource98.Kind;
        bool firstSave98 = NorthbayFirstSaveEditor98.Matches(session);
        string descriptor=SurveyorMember90(map,routeOnly98 ? ClassicRouteEditorSource98.Descriptor :
            firstSave98 ? NorthbayFirstSaveEditor98.Descriptor :
            NativeRouteContent111.EditorDescriptor97f11(session.RouteId,session.AuthoredProfileId));
        string cacheKey=descriptor+"/"+session.SourceIdentity;var info=new FileInfo(descriptor);
        long stamp=info.Exists?info.LastWriteTimeUtc.Ticks:0,length=info.Exists?info.Length:-1;
        if(!verifyBytes&&_surveyorDescriptors90.TryGetValue(cacheKey,out var cached)&&cached.Stamp==stamp&&cached.Length==length)
        {if(cached.Content is{}ready)return ready;throw new InvalidDataException(cached.Error);}
        // Only positive immutable descriptor admissions are cached. Begin always
        // hashes every pinned member again, so a file change cannot be hidden.

        using var document=JsonDocument.Parse(File.ReadAllBytes(descriptor));var root=document.RootElement;
        if(root.GetProperty("schema").GetString()!="trainslabz-surveyor-content/1"||root.GetProperty("mapId").GetString()!=session.RouteId)
            throw new InvalidDataException("Editor descriptor does not match the selected converted map.");
        var profiles=root.GetProperty("profiles").EnumerateArray().Where(p=>p.GetProperty("sourceIdentity").GetString()==session.SourceIdentity).ToArray();
        if(profiles.Length!=1)throw new InvalidDataException("No unique native editor bundle for this selected source profile.");
        var profile=profiles[0];
        var classic = routeOnly98 ? ReadClassicRouteEditor98(session.RouteId, map, root) : null;
        if (classic is not null && !classic.Matches(session))
            throw new InvalidDataException("The selected map-only working source differs from the registered route.");
        var pins = ReadSurveyorDescriptorPins98(assets,root.GetProperty("files"),verifyBytes);
        string Required(JsonElement owner,string field)
        {
            string path=SurveyorMember90(assets,owner.GetProperty(field).GetString()??"");
            if(!pins.ContainsKey(path))throw new InvalidDataException("Editor input is not pinned: "+field);return path;
        }
        string bundle=SurveyorMember90(assets,profile.GetProperty("bundle").GetString()??"");
        string resources=SurveyorMember90(assets,root.GetProperty("resources").GetString()??"");
        string[] required={"route/config.chump","route/mapfile.obs","route/mapfile.gnd","route/mapfile.trk","route/mapfile.trc","route/mapfile.lyr","session/config.chump","session/profile.obs","session/profile.trk","session/profile.lyr"};
        required = required.Append(routeOnly98 ? "session/profile.rlr" : "session/profile.dat").ToArray();
        foreach(string member in required)if(!pins.ContainsKey(SurveyorMember90(bundle,member)))throw new InvalidDataException("Full native editor bundle is not packaged: "+member);
        string sceneProfile = SurveyorMember90(bundle,"session/profile.dat");
        if (routeOnly98)
        {
            if (File.Exists(sceneProfile)) throw new InvalidDataException("Map-only Surveyor cannot open a session DAT.");
            sceneProfile = Required(root, "routeOnlyEvidence98");
            if (!pins.ContainsKey(SurveyorMember90(map, "manifest.json")) || pins[sceneProfile] != classic!.EvidenceSha)
                throw new InvalidDataException("The Classic map-only route or working-layer source is unpinned.");
            if (root.TryGetProperty("routeOnlyPoints98", out _))
                _=Required(root, "routeOnlyPoints98");
        }
        if (firstSave98)
        {
            string stateLedger = Required(root, "northbayFirstSaveState98");
            if (profile.GetProperty("runtimeSessionId").GetString() != NorthbayFirstSaveEditor98.Runtime ||
                profile.GetProperty("profileSha256").GetString() != NorthbayFirstSaveState98.ProfileSha ||
                pins[sceneProfile] != NorthbayFirstSaveState98.ProfileSha ||
                pins[stateLedger] != NorthbayFirstSaveState98.StateSha ||
                stateLedger != SurveyorMember90(map, NorthbayFirstSaveEditor98.Ledger))
                throw new InvalidDataException("The Northbay editor descriptor names a different first-save cohort.");
        }
        string sceneAssets=assets;
        if(root.TryGetProperty("sceneAssetsRoot",out var contextField))
        {
            sceneAssets=SurveyorMember90(assets,contextField.GetString()??"");
            string manifest=SurveyorMember90(sceneAssets,"manifest.json");
            if(!Directory.Exists(sceneAssets)||!pins.ContainsKey(manifest))throw new InvalidDataException("Separate editor asset context is missing its pinned production manifest.");
        }
        if (NativeRouteContent111.IsFreshSession98(session.RouteId, session.AuthoredProfileId))
        {
            string freshCatalogue = SurveyorMember90(sceneAssets, "catalog/m5/" +
                NativeRouteContent111.SessionFile(session.RouteId, session.AuthoredProfileId));
            string freshPlacements = SurveyorMember90(sceneAssets,
                NativeRouteContent111.EditorPlacementIndex97f11(session.RouteId, session.AuthoredProfileId));
            if (!pins.ContainsKey(freshCatalogue) || !pins.ContainsKey(freshPlacements))
                throw new InvalidDataException("Fresh Session catalogue and placement index must be pinned to the actual scene context.");
        }
        string? verifiedOriginal22=null;
        if(verifyBytes)
        {
            using var timing = new LoadTiming("Surveyor browser native bundle admission");
            var decoded = SurveyorEditorContent.LoadBundle(bundle,routeOnly98).Bundle;
            if (classic is not null && (decoded.RouteId.ToString() != classic.RouteKuid ||
                decoded.SessionId.ToString() != classic.WorkingIdentity + ":0" ||
                decoded.SessionObjects.Records.Count != 0 || decoded.SessionTrack.RawLinks.Count != 0 ||
                decoded.SessionTrack.RawKnots.Count != 0))
                throw new InvalidDataException("The packaged Classic source differs from its empty working profile.");
            var original22 = decoded.EncodeFiles();
            if(original22.ContainsKey(SurveyorBoardConstruction22.RelativeFile))throw new InvalidDataException("A saved construction handoff is not a packaged-original bundle.");
            var verifiedDigests = new Dictionary<string, byte[]>(original22.Count, StringComparer.Ordinal);
            foreach(var member in original22)
            {
                string path=SurveyorMember90(bundle,member.Key);
                byte[] digest = SHA256.HashData(member.Value);
                if(!pins.TryGetValue(path,out string? expected)||!Convert.ToHexString(digest).Equals(expected,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Packaged native member set includes an unpinned or changed input: "+member.Key);
                verifiedDigests.Add(member.Key, digest);
            }
            verifiedOriginal22 = SurveyorBoardConstruction22.NativeFingerprintFromVerifiedDigests98(original22, verifiedDigests);
            verifiedBundle = decoded;
        }
        var result=new SurveyorContent90(bundle,resources,Required(root,"sceneObs"),Required(root,"sceneGround"),Required(root,"sceneTrack"),Required(root,"mapping"),Required(root,"assembly"),sceneProfile,sceneAssets,root.GetProperty("user").GetInt32(),pins,VerifiedPackagedOriginal22:verifiedOriginal22,OriginalBundle28:bundle,RouteOnly98:routeOnly98,ClassicSource98:classic);
        _surveyorDescriptors90[cacheKey]=(stamp,length,result,null);return result;
    }
    private bool CanOpenSurveyor90(bool routes)
    {
        _surveyorIntakeMessage90="";
        try
        {
            if(SurveyorBrowserSession90(routes) is not{}session)return false;
            _=ReadSurveyorContent90(session,false);
            return true;
        }
        catch(Exception error)when(SurveyorInputFailure90(error)){_surveyorIntakeMessage90=error.Message;return false;}
    }
    private void BeginSurveyor90(bool routes) => BeginSurveyorSource98(routes, null);

    private void BeginSurveyorSource98(bool routes, ShellSession? explicitSource) =>
        BeginSurveyorSourceWithIntent98(routes, explicitSource, editSession: false);

    private void BeginSurveyorSourceWithIntent98(bool routes, ShellSession? explicitSource, bool editSession, string? localSessionId98 = null)
    {
        try
        {
            if(_shellState is not(ShellStateKind.Routes or ShellStateKind.Sessions)||_shellLoad is not null)throw new InvalidOperationException("Select content in the route/session browser first.");
            var session=explicitSource??SurveyorBrowserSession90(routes)??throw new InvalidOperationException("No selected source profile.");
            if (NorthbayFirstSaveEditor98.Matches(session))
            {
                if (routes || !editSession)
                    throw new InvalidOperationException("Use Edit Session for this exact original Northbay save.");
                if (NorthbayRouteEditorResume98.Read(_options.StateDir, sessionScope: true) is { } firstSave)
                {
                    ReopenSurveyorBundleScoped98(firstSave.Path, true, firstSave.ManifestSha256);
                    return;
                }
            }
            if (routes && session.Kind == ClassicRouteEditorSource98.Kind &&
                NorthbayRouteEditorResume98.Read(_options.StateDir, map: session.RouteId) is { } saved)
            {
                ReopenSurveyorBundleWithCheckpoint98(saved.Path, false, saved.ManifestSha256,
                    highlandCheckpoint: false, expectedClassicMap: session.RouteId);
                return;
            }
            bool highlandEdit = (routes || editSession) && HighlandEditorCheckpoint98.Matches(session);
            if (highlandEdit && HighlandEditorCheckpoint98.ReadScoped(_options.StateDir, !routes) is { } highland)
            {
                ReopenSurveyorBundleWithCheckpoint98(highland.Path, !routes, highland.ManifestSha256, highlandCheckpoint: true);
                return;
            }
            var content = ReadSurveyorContent90(session, true, out var verifiedBundle);
            if (verifiedBundle is null) throw new InvalidDataException("Verified editor bundle is missing.");
            var layers = new SurveyorLayerDocument(verifiedBundle.OriginalFile("route/mapfile.lyr"),
                verifiedBundle.OriginalFile("session/profile.lyr"));
            bool scope=!routes;var sourceLayers=layers.Rows(scope?2:1);
            byte layer=(sourceLayers.FirstOrDefault(l=>(layers.EffectiveFlags(l.Slot)&6)==0)??sourceLayers.FirstOrDefault())?.Slot
                ??throw new InvalidOperationException("The selected native bank has no actual layer.");
            // The ordinary loader builds the selected content's actual meshes and
            // terrain. Editor adoption occurs before any Driver host is started.
            _surveyorPending90=content with{SessionScope=scope,Layer=layer,HighlandCheckpoint98=highlandEdit,
                ClassicLocalSessionId98=localSessionId98};
            try{BeginShellLoad(session);}catch{_surveyorPending90=null;throw;}
        }
        catch(Exception error)when(SurveyorInputFailure90(error)){_shellMessage="Editor entry refused: "+error.Message;}
    }
    private bool EnterLoadedSurveyor90()
    {
        if(_surveyorPending90 is not{}content)return false;
        _surveyorPending90=null;
        // This snapshot belongs to the current editor admission only. Native
        // files and larger resource cohorts keep the streaming verification path.
        const int resourceByteLimit98 = 4 * 1024 * 1024;
        var pathComparer98 = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var pathComparison98 = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        Dictionary<string,byte[]>? verifiedResources98 = content.VerifiedPackagedOriginal22 is not null &&
            content.AuthoringEnvelope93 is null ? new(pathComparer98) : null;
        string? resourceRoot98 = verifiedResources98 is null ? null :
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(content.Resources)) + Path.DirectorySeparatorChar;
        int retainedBytes98 = 0;
        long verificationStart98 = System.Diagnostics.Stopwatch.GetTimestamp();
        bool IsResourcePin(KeyValuePair<string,string> pin)
            => verifiedResources98 is not null && pin.Key.StartsWith(resourceRoot98!, pathComparison98);

        void VerifyPin(KeyValuePair<string,string> pin, bool resource)
        {
            using var stream = File.OpenRead(pin.Key);
            byte[] digest;
            if (resource && stream.Length is > 0 && stream.Length <= resourceByteLimit98 - retainedBytes98)
            {
                byte[] bytes = new byte[checked((int)stream.Length)];
                stream.ReadExactly(bytes);
                if (stream.ReadByte() != -1)
                    throw new IOException("Original editor inputs changed during Scene loading: " + pin.Key);
                digest = SHA256.HashData(bytes);
                verifiedResources98!.Add(pin.Key, bytes);
                retainedBytes98 += bytes.Length;
            }
            else digest = SHA256.HashData(stream);
            if (!Convert.ToHexString(digest).Equals(pin.Value, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Original editor inputs changed during Scene loading: " + pin.Key);
        }

        int workers = OperatingSystem.IsWindows() && content.Pins.Count >= 512
            ? Math.Min(4, RoutePreparation926.Workers) : 1;
        if (workers == 1)
        {
            foreach (var pin in content.Pins) VerifyPin(pin, IsResourcePin(pin));
        }
        else
        {
            var pins = content.Pins.ToArray();
            var errors = new Exception?[pins.Length];
            System.Threading.Tasks.Parallel.For(0, pins.Length,
                new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers }, index =>
                {
                    if (IsResourcePin(pins[index])) return;
                    try { VerifyPin(pins[index], resource: false); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                    { errors[index] = error; }
                });
            // Retain the original resource order and byte budget, and report
            // the first invalid member in descriptor order on the owner thread.
            for (int index = 0; index < pins.Length; index++)
            {
                if (errors[index] is { } error)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
                if (IsResourcePin(pins[index])) VerifyPin(pins[index], resource: true);
            }
        }
        if (verifiedResources98 is not null)
            Console.WriteLine($"loading: Surveyor final pin verification: {System.Diagnostics.Stopwatch.GetElapsedTime(verificationStart98).TotalMilliseconds:F1} ms; retained {verifiedResources98.Count} members, {retainedBytes98} bytes; {workers} pin workers");
        if(_scene is null||_camera is null||_sim is not null||_gslHost is not null||_surveyorEditor90 is not null||_scene.SurveyorScenery is not null)
            throw new InvalidOperationException("Editor needs exclusive completed Scene ownership before Driver adoption.");
        if(content.AuthoringEnvelope93 is{}envelope93)
        {
            var (current93, nativeDirectory93) = SurveyorAuthoringStore93.OpenEnvelope98(envelope93,
                content.ClassicSessionDraftBaseManifest98);
            if (content.ClassicSessionDraftBaseManifest98 is not null)
            {
                if (content is not { RouteOnly98: true, SessionScope: true, ClassicSource98: { } classic,
                        ClassicLocalSessionId98: { } id, Authoring93: { } draft } ||
                    Path.GetFullPath(nativeDirectory93) != content.Bundle ||
                    current93.ClassicLocalSessionId98 is not null || !classic.Matches(current93) ||
                    draft.ClassicLocalSessionId98 != id || !classic.Matches(draft))
                    throw new InvalidDataException("The local draft no longer matches its original map checkpoint.");
                current93 = ApplyClassicSessionDraft98(current93, draft);
            }
            if(content.Authoring93 is null||SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(current93,SurveyorAuthoring93.Json))!=SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(content.Authoring93,SurveyorAuthoring93.Json)))
                throw new IOException("Saved authoring cohort changed during editor loading.");
        }
        Console.WriteLine("surveyor: loading native editor banks");
        using var editorIntakeTiming97f11 = new LoadTiming("Surveyor editor intake");
        var loaded=SurveyorEditorContent.LoadBundle(content.Bundle,content.RouteOnly98);
        if(_scene.Assets.MapId=="british-midlands"&&!Path.GetFullPath(content.SceneAssetsRoot).Equals(Path.GetFullPath(_options.AssetsDir),StringComparison.OrdinalIgnoreCase))
            _=NativeMapTerrainSource.LoadReviewedBuiltinBritishEditor(Path.Combine(content.SceneAssetsRoot,"maps","british-midlands"));
        byte[] obs=File.ReadAllBytes(content.SceneObs),mapping=File.ReadAllBytes(content.Mapping);
        var bindings=new SurveyorSceneBindings(obs,mapping,SurveyorSceneBindings.Hash(obs),SurveyorSceneBindings.Hash(mapping));
        Console.WriteLine("surveyor: native scenery bindings ready");
        var actualEditorAssets26=_scene.Assets;
        var dormant26=new SurveyorDormantSceneryScope26(actualEditorAssets26,()=>_scene is{}actual&&ReferenceEquals(actual.Assets,actualEditorAssets26)&&_sim is null&&_gslHost is null&&_nativeSession is null);
        SurveyorSimpleSceneryCatalog18.Result intake;
        static T PreparePaletteInput98<T>(string name, Func<T> read)
        {
            using var timing = new LoadTiming("Surveyor palette " + name);
            return read();
        }
        try
        {
            intake=SurveyorSimpleSceneryCatalog18.LoadVerifiedPackagedDormantEditor98(content.Resources,content.Assembly,
                new SurveyorNativeRecords(loaded.Bundle.OriginalFile("route/mapfile.obs"),0,9),
                new SurveyorNativeRecords(loaded.Bundle.OriginalFile("session/profile.obs"),0,9),_scene.Assets.Meshes,dormant26,
                new TrainzLab.Engine.Surveyor.ManagedS1.SurveyorWideInputs97(bindings,_scene.Assets.Placements,_scene.SurveyorStaticDay97,_scene.SurveyorDrawnYaw97,
                    new SurveyorNativeRecords(obs,0,9).Records.Select(r=>r.Id).ToHashSet()){AnimationPart97f11=_scene.SurveyorSceneryPartAt97f11,
                        TracksidePlacementFrames98=PreparePaletteInput98("trackside frames", () =>
                            NativeTracksideHeading98.SourcePlacementFrames(actualEditorAssets26)),
                        LocalScenery98=actualEditorAssets26.LocalAddons98.Scenery,
                        LocalSceneryNames98=actualEditorAssets26.LocalAddons98.SceneryNames98.Keys,
                        CompoundPalette98=PreparePaletteInput98("compound assets", () =>
                            TrainzLab.Engine.Surveyor.ManagedS1.InstalledSurveyorCompounds98.Palette(actualEditorAssets26)),
                        BuiltInMeshCount98=_scene.Assets.LocalAddons98.BuiltInMeshCount98,
                        AnimatedScenery98=PreparePaletteInput98("animated assets", () =>
                            InstalledAnimatedScenery98.Resolve(actualEditorAssets26)),
                        InstalledTrackside98=PreparePaletteInput98("trackside catalogue", () =>
                            InstalledTrackObjects98.Picker(actualEditorAssets26, _options.AssetsDir)),
                        SceneSessionIds=new SurveyorNativeRecords(File.ReadAllBytes(SurveyorMember90(content.OriginalBundle28??content.Bundle,"session/profile.obs")),0,9).Records.Select(r=>r.Id).ToHashSet()}, verifiedResources98); // build97: full object palette
        }
        catch{dormant26.Dispose();throw;}
        finally { verifiedResources98?.Clear(); }
        SurveyorEditorSession? editor=null;SurveyorTrainVisibility90? visibility=null;
        SurveyorEditorEnvironment28? environment28=null;bool createdEnvironmentAudio28=false;
        try
        {
            Console.WriteLine("surveyor: original object palette ready");
            if (_scene.Assets.MapId == NativeRouteContent111.Rosworth && content.AuthoringEnvelope93 is not null)
                GpuUploadQueue.CollectCompletedBuildPhase();
            SurveyorJunctionResource27? junction28=null;
            bool constructingJunction28=true;string? unavailableJunction28=null;
            try
            {
                try
                {
                    junction28=SurveyorJunctionResource27.Load(loaded.Bundle.OriginalFile("route/config.chump"),content.Resources,content.Assembly,_scene.Assets.Meshes,
                        ()=>_scene is{}actual28&&ReferenceEquals(actual28.Assets,actualEditorAssets26)&&_sim is null&&_gslHost is null&&_nativeSession is null&&(constructingJunction28||editor is{JunctionFactoryOwnerActive27:true}));
                }
                catch(NotSupportedException actualProviderGap28){unavailableJunction28=actualProviderGap28.Message;}
            editor=new(_scene,loaded.Bundle,loaded.Catalog,intake.Catalog,bindings,obs,File.ReadAllBytes(content.SceneGround),File.ReadAllBytes(content.SceneTrack),!content.SessionScope,!content.RouteOnly98 || content.ClassicLocalSessionId98 is not null,content.VerifiedPackagedOriginal22,content.Authoring93,junction28,File.ReadAllBytes(SurveyorMember90(content.OriginalBundle28??content.Bundle,"session/profile.obs")),File.ReadAllBytes(SurveyorMember90(content.OriginalBundle28??content.Bundle,"route/mapfile.trc")),content.RouteOnly98 ? null : File.ReadAllBytes(SurveyorMember90(content.OriginalBundle28??content.Bundle,"session/profile.dat")),
                originalProfileObsDirectory98: loaded.Bundle.Track.IsPartitioned
                    ? SurveyorMember90(content.OriginalBundle28 ?? content.Bundle, "source/session") : null,
                routeOnlySourceSha98: content.ClassicSource98?.EvidenceSha,
                classicLocalSessionId98: content.ClassicLocalSessionId98);
            }
            finally{constructingJunction28=false;}
            if(unavailableJunction28 is not null)editor.SetJunctionProviderUnavailable27(unavailableJunction28);
            if (_scene.Assets.NorthbayFirstSave98 is null)
            {
                using (new LoadTiming("Surveyor initial train preview"))
                    editor.InitializeNativeTrainUi93();
                visibility=new SurveyorTrainVisibility90(_scene,editor,content.RouteOnly98
                    ? Array.Empty<byte>() : File.ReadAllBytes(content.SceneProfile));
            }
            else if (_scene.Consists.Count != 0)
                throw new InvalidDataException("The exact Northbay first save has no serialized train population.");
            environment28=CreateSurveyorEnvironment28(editor,content,out createdEnvironmentAudio28,dormant26);
            _surveyorRandom98 ??= new NativeSessionRandom(unchecked((uint)Environment.TickCount));
            var desktop=new SurveyorEditorDesktop(editor,content.SessionScope,content.Layer,_surveyorRandom98);
            desktop.BindEditorTools97f11(content.AuthoringEnvelope93 ?? content.Bundle, obs,
                SurveyorMember90(content.OriginalBundle28 ?? content.Bundle, "session/profile.obs"));
            var preferences=SurveyorPreferences93.LoadForEditor98(Path.Combine(PlayerDataLayout98.Settings(_options.StateDir), "preferences93.json"));
            desktop.BindPreferences93(preferences);
            if(preferences.PersistenceError98 is { } unreadablePreferences)
                DebugLog.Add(DebugSeverity.Warning,"surveyor-settings",unreadablePreferences);
            InitializeSurveyorRecovery93(editor,desktop,content);
            if (content.ClassicSessionDraftBaseManifest98 is not null) editor.SetCheckpointPublicationPending98(true);
            desktop.BindLocalContent90(new SurveyorLocalSaveAs19(Path.Combine(PlayerDataLayout98.LocalRoutes(_options.StateDir), "native"),
                content.User, PlayerDataLayout98.LegacyNativeBundles(_options.StateDir)));
            // Native bundle requests are drained after pointer dispatch, never reentrantly.
            _surveyorCurrentContent90=content;_surveyorSceneSession90=_shellSession;
            _surveyorResources90=intake.Catalog;_surveyorDormantResources26=dormant26;_surveyorEditor90=editor;_surveyorDesktop90=desktop;_surveyorTrainVisibility90=visibility;_surveyorEnvironment28=environment28;
            _shellLoad=null;_shellSimClock=0;_shellRuleTimer=0;
            SetShellState(ShellStateKind.Surveyor,"source-backed-editor");
            if(content.AuthoringEnvelope93 is not null&&editor.SavedOpeningView98 is { } opening)
            {
                BindSurveyorDesktop96(desktop);
                ApplySurveyorBookmarkOrbit98(opening,showCompass:false);
            }
            else PlaceSurveyorStartCamera94();
            foreach (var missing in intake.UnsupportedResources)
                DebugLog.Add(DebugSeverity.Warning, "surveyor-catalog", $"{missing.Key}: {missing.Reason}");
            _shellMessage=editor.SurveyorTrainProjection98?.UnavailableOriginalConsists98.Count > 0
                ? "Original consists with unavailable traincars are retained. See the Debug Log for exact KUIDs."
                : intake.UnsupportedResources.Count==0?"":intake.UnsupportedResources.Count+" advanced scenery resources remain read-only; existing placements are retained.";
            ApplySurveyorCreateRoute94();
            ApplyBlankRoute97f1(); // build97-fix1
            return true;
        }
        catch(Exception error)
        {
            using var failed=new SurveyorOwnedResources21();failed.Own(dormant26);failed.Own(intake.Catalog);
            if(createdEnvironmentAudio28&&_audio is{}audio28){failed.Own(audio28);_audio=null;}
            if(editor is not null)failed.Own(new SurveyorDiscardOwner90(editor));
            if(visibility is not null)failed.Own(visibility);
            if(environment28 is not null)failed.Own(environment28);
            RestoreSurveyorBorrowedClock93();
            _surveyorAutosave93=null;
            failed.Abort(error);throw;
        }
    }
    private void LayoutSurveyorEditor90(float width,float height)
    {
        var desktop=_surveyorDesktop90??throw new InvalidOperationException("Missing live editor controller.");
        desktop.NavigationHelpRequested93=OpenSurveyorNavigationHelp93;
        if(_surveyorDiscard90)
        {
            if(desktop.OriginalMode93){LayoutSurveyorExit98(width,height,desktop);return;}
            _shellPanels.Add(new(0,0,width,height,new Vector4(0,0,0,.7f)));
            AddControl(new UiControl{Id="editor-host:continue",Text="Continue editing",X=width/2-220,Y=height/2,W=210,H=42,OnClick=CancelSurveyorExit98});
            AddControl(new UiControl{Id="editor-host:discard",Text="Discard and exit",X=width/2+10,Y=height/2,W=210,H=42,Enabled=!_svExitWaitingForManual98,OnClick=()=>{if(_surveyorReopen90 is{}reopen){ReopenRequestedSurveyor98(reopen);return;}bool close=_surveyorWindowClose90;_surveyorDiscardAuthorized90=true;SetShellState(ShellStateKind.MainMenu,"editor-confirmed-discard");if(close)Close();}});
            return;
        }
        desktop.UiDensity93=SurveyorOriginalDensity93(width);bool original93=desktop.OriginalMode93;
        foreach(var row in desktop.Layout(width,height))
        {string id=row.Id;AddControl(new UiControl{Id=id,Text=row.Label,X=row.X,Y=row.Y,W=row.Width,H=row.Height,Enabled=row.Enabled,Selected=row.Selected,HitOnly=original93,OnClick=()=>{desktop.Activate(id);_shellMessage=desktop.Status;}});}
        LayoutSurveyorOriginalHost93(desktop,width,height);
        if(original93){if(desktop.Status.Length>0)_shellMessage=desktop.Status;LayoutSurveyorNavigationHelp93(width,height);LayoutSurveyorDialog96(width,height,SurveyorOriginalDensity93(width));return;}
        float scale=MathF.Min(width/1258,height/720);
        AddControl(new UiControl{Id="editor-host:save",Text="Save copy",X=690*scale,Y=54*scale,W=100*scale,H=30*scale,Enabled=_surveyorEditor90 is{InStroke:false,HasFault:false},OnClick=SaveSurveyorCopy90});
        AddControl(new UiControl{Id="editor-host:exit",Text="Exit editor",X=798*scale,Y=54*scale,W=110*scale,H=30*scale,OnClick=RequestCloseSurveyor90});
        string[] camera={"Forward","Back","Left","Right","Up","Down","Look left","Look right","Look up","Look down","Zoom in","Zoom out"};
        for(int i=0;i<camera.Length;i++)
            AddControl(new UiControl{Id="editor-camera:"+i,Text=camera[i],X=(12+(i%6)*112)*scale,Y=height-(78-(i/6)*36)*scale,W=106*scale,H=30*scale});
        if(desktop.Status.Length>0)_shellMessage=desktop.Status;
        LayoutSurveyorNavigationHelp93(width,height);
    }
    private void RequestOpenSurveyorBundle90(string chosenDirectory)
    {
        string path=Path.GetFullPath(chosenDirectory);
        // Decode the ACTUAL files before asking this owner to retire. A missing,
        // malformed or wrong-format directory never discards a live edit.
        _=ResolveSurveyorSavedContext22(path);
        var editor=_surveyorEditor90??throw new InvalidOperationException("No current editor to replace.");
        _surveyorDesktop90!.EndTextEntry90();_surveyorDesktop90.FocusLost();
        if(!editor.HasFault) _surveyorDesktop90.PublishEditorTools97f11();
        if(editor.HasFault||editor.HasUnsavedChanges)
        {_surveyorReopen90=path;_surveyorDiscard90=true;_surveyorDesktop90.SetModal(true);_shellMessage="Continue editing, or discard current changes and open the chosen original bundle.";return;}
        if (!HoldSurveyorExitForManualSave98(editor,false,path)) ReopenRequestedSurveyor98(path);
    }
    private void ReopenSurveyorBundle90(string directory) => ReopenSurveyorBundleScoped98(directory, null);

    private void EditPublishedSurveyorSession98(ShellSession session)
    {
        try
        {
            string envelope = UserSessionSourceCoordinator93.PublishedEditorEnvelope98(
                UserSessionSourceCoordinator93.StateRoot(_options.StateDir), _options.AssetsDir, session);
            ReopenSurveyorBundleScoped98(envelope, true);
        }
        catch (Exception error) when (SurveyorInputFailure90(error))
        {
            _shellMessage = "Editor entry refused: " + error.Message;
        }
    }

    private void ReopenSurveyorBundleScoped98(string directory, bool? sessionScope, string? expectedManifest = null) =>
        ReopenSurveyorBundleWithCheckpoint98(directory, sessionScope, expectedManifest, highlandCheckpoint: false);

    private void ReopenSurveyorBundleWithCheckpoint98(string directory, bool? sessionScope, string? expectedManifest,
        bool highlandCheckpoint, string? expectedClassicMap = null, string? expectedClassicSession = null)
    {
        var resolved=ResolveSurveyorSavedContextWithCheckpoint98(directory, sessionScope, expectedManifest, highlandCheckpoint, expectedClassicMap, expectedClassicSession);
        EnterResolvedSurveyorCheckpoint98(resolved);
    }

    private void EnterResolvedSurveyorCheckpoint98(SurveyorSavedContext22 resolved)
    {
        _surveyorDiscardAuthorized90=true;
        if (resolved.SourceSession.RouteId == NativeRouteContent111.Rosworth && _scene is { } scene &&
            _surveyorSceneSession90 is { } current && current.RouteId == resolved.SourceSession.RouteId &&
            current.SourceIdentity == resolved.SourceSession.SourceIdentity)
        {
            try
            {
                // Disposal restores the original terrain, scenery and train
                // visibility on the same pinned scene. Reopen allocates one
                // editor owner and never constructs a second copy of the route.
                if (_surveyorEditor90 is { HasFault: false } currentEditor) currentEditor.CaptureReopenGeometry97f11(scene);
                CloseSurveyorEditor90();
                GpuUploadQueue.CollectCompletedBuildPhase();
                _surveyorPending90 = resolved.Content;
                if (!EnterLoadedSurveyor90()) throw new InvalidOperationException("Saved Surveyor owner did not enter.");
            }
            catch (Exception error) when (SurveyorInputFailure90(error) || error is OutOfMemoryException)
            {
                ShellLoadDiagnostics.Report(current.RouteId, current.SourceIdentity, "Reopening saved Surveyor", error);
                _surveyorDiscardAuthorized90 = true;
                SetShellState(ShellStateKind.Error, "Saved editor could not reopen: " + error.Message);
            }
            finally
            {
                scene.ReopenTrack97f11 = null;
                scene.ReopenTerrain97f11 = null;
            }
            return;
        }
        SetShellState(ShellStateKind.MainMenu,"replace-source-editor");
        if (resolved.SourceSession.RouteId == NativeRouteContent111.Rosworth)
            GpuUploadQueue.CollectCompletedBuildPhase();
        _surveyorPending90=resolved.Content; // saved origin remains explicit, never derives original authority
        try{BeginShellLoad(resolved.SourceSession);}catch{_surveyorPending90=null;throw;}
    }
    private void SaveSurveyorCopy90() => SaveSurveyorCopy98();

    private bool IsHighlandEditorCheckpoint98() =>
        _surveyorCurrentContent90 is { HighlandCheckpoint98: true } &&
        _surveyorEditor90 is { HighlandRetainedRuleRows98: not null } &&
        HighlandEditorCheckpoint98.Matches(_surveyorSceneSession90);

    private sealed record PendingHighlandCheckpoint98(string Envelope, string Manifest, long Generation, bool SessionScope);
    private PendingHighlandCheckpoint98? _pendingHighlandCheckpoint98;

    private string PublishHighlandCheckpoint98(PendingHighlandCheckpoint98 pending, bool retry)
    {
        HighlandEditorCheckpoint98.WriteScoped(_options.StateDir, pending.Envelope, pending.Manifest, retry, pending.SessionScope);
        _surveyorEditor90!.SetCheckpointPublicationPending98(false);
        _pendingHighlandCheckpoint98 = null;
        _svLatestManualSave98 = null;
        _shellMessage = pending.SessionScope ? "Steaming Chips editor session saved." : "Highland Valley Industries route saved.";
        return pending.Envelope;
    }

    private string? SaveSurveyorCopy98()
    {
        try
        {
            var desktop=_surveyorDesktop90??throw new InvalidOperationException("No editor to save.");
            bool highland = IsHighlandEditorCheckpoint98();
            bool sessionScope = _surveyorCurrentContent90?.SessionScope == true;
            if (highland && _pendingHighlandCheckpoint98 is { } pending && pending.SessionScope == sessionScope &&
                desktop.CanReuseManualSave98(pending.Generation))
                return PublishHighlandCheckpoint98(pending, retry: true);
            if (_surveyorCurrentContent90 is { ClassicSource98: { } localSource, ClassicLocalSessionId98: { } localId } &&
                _localSessionPublication98 is { } localSave && localSave.Save.LocalSessionId98 == localId &&
                desktop.CanReuseManualSave98(localSave.Generation))
                return PublishClassicLocalSession98(localSource, localSave);
            RefreshSurveyorMinimaps96(); // build96
            string parent=Path.Combine(PlayerDataLayout98.LocalRoutes(_options.StateDir), "surveyor");Directory.CreateDirectory(parent);
            string destination=Path.Combine(parent,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff",System.Globalization.CultureInfo.InvariantCulture));
            var receipt=desktop.SaveNewDirectory(destination);_shellMessage="Editor bundle written: "+receipt.Destination;
            if (_surveyorCurrentContent90?.ClassicSource98 is { } classic)
            {
                if (_surveyorCurrentContent90.ClassicLocalSessionId98 is { } id)
                {
                    var save = new RouteOnlyPlaytestSave98(Path.GetFileName(receipt.Destination), receipt.EnvelopeManifestSha25698!, id);
                    var publication = new LocalSessionPublication98(receipt.Destination, save, _surveyorEditor90!.ManualSaveGeneration93);
                    _localSessionPublication98 = publication;
                    _surveyorEditor90.SetCheckpointPublicationPending98(true);
                    return PublishClassicLocalSession98(classic, publication);
                }
                NorthbayRouteEditorResume98.Write(parent, receipt.Destination, receipt.EnvelopeManifestSha25698!, map: classic.Map);
                _svLatestManualSave98 = null;
                _shellMessage = classic.Name + " route saved.";
                return receipt.Destination;
            }
            if (_scene?.Assets.NorthbayFirstSave98 is not null)
            {
                NorthbayRouteEditorResume98.Write(parent, receipt.Destination, receipt.EnvelopeManifestSha25698!, sessionScope: true);
                _svLatestManualSave98 = null;
                _shellMessage = "Northbay County editor session saved.";
                return receipt.Destination;
            }
            if (highland)
            {
                var checkpoint = new PendingHighlandCheckpoint98(receipt.Destination, receipt.EnvelopeManifestSha25698!,
                    _surveyorEditor90!.ManualSaveGeneration93, sessionScope);
                _pendingHighlandCheckpoint98 = checkpoint;
                _surveyorEditor90.SetCheckpointPublicationPending98(true);
                return PublishHighlandCheckpoint98(checkpoint, retry: false);
            }
            OnManualSurveyorEnvelopeSaved93(receipt.Destination,receipt.EnvelopeManifestSha25698!);
            _svLatestManualSave98=new(receipt.Destination,_surveyorEditor90!.ManualSaveGeneration93,_surveyorEditor90.Revision);
            return receipt.Destination;
        }
        catch(Exception error)when(SurveyorInputFailure90(error))
        {
            string prefix = _pendingHighlandCheckpoint98 is { } pending
                ? "Editor save retained at " + pending.Envelope + ". Checkpoint update refused: "
                : "Save refused: ";
            ReportSurveyorDriverError98(prefix,error);
            return null;
        }
    }
    private void HandleSurveyorBack98()
    {
        _surveyorNativeNavigation93.Block();
        CancelSurveyorThumbsticks93();
        if (_surveyorDesktop90?.DismissAdvancedFilterOverlay98() == true) return;
        if (_svDialog96 is { Focus: not null } dialog) { dialog.Focus=null; return; }
        if (_svDialog96 is { OpenEnvironmentDrop350: not null } environment)
        { environment.OpenEnvironmentDrop350=null; return; }
        if (_svMenuOpen93) { _svMenuOpen93=false; return; }
        RequestCloseSurveyor90();
    }
    private void RequestCloseSurveyor90()
    {
        if(_surveyorEditor90 is not{}editor)return;
        if(_svDialog96 is not null){CloseSurveyorDialog96(false);return;} // build96
        if(_surveyorNavigationHelp93){CloseSurveyorNavigationHelp93();return;}
        var desktop=_surveyorDesktop90!;
        if(_surveyorDiscard90){CancelSurveyorExit98();return;}
        if(desktop.TextEntryActive90){desktop.EndTextEntry90();return;}
        desktop.FocusLost();_surveyorPointer90=false;_surveyorHostCapture90=null;
        if(!editor.HasFault) desktop.PublishEditorTools97f11();
        if(editor.HasFault||editor.HasUnsavedChanges)
        {_surveyorDiscard90=true;desktop.SetModal(true);_shellMessage=editor.HasFault?"Repair publication or explicitly discard the failed edit.":"Save a copy, continue editing, or explicitly discard changes.";return;}
        if (!HoldSurveyorExitForManualSave98(editor,false)) CompleteCleanSurveyorExit98(editor,false);
    }
    private void RetireSurveyorDialogs98(SurveyorOwnedResources21 retired)
    {
        // Modeless dialogs can still be open when F2 replaces the editor.
        // Retire their state without invoking callbacks bound to the old scene.
        if (_svDialog96 is { RouteThumbnailView97f11: { } thumbnail } dialog)
        {
            retired.Own(thumbnail);
            dialog.RouteThumbnailView97f11 = null;
        }
        _svDialog96 = _svMiniMapMinimized98 = _svEnvironmentMinimized97f4 = null;
        _svMiniMapMinimizedDesktop98 = _svEnvironmentMinimizedDesktop97f4 = null;
        _svDialogDrag96 = null;
        _svDialogHits96.Clear();
        _svDialogScroll97f12.Clear();
        ResetSurveyorMiniMapTouch350();
        foreach (var tile in _svMinimapTiles96.Values) retired.Own(tile.Image);
        _svMinimapTiles96.Clear();
    }

    private void CloseSurveyorEditor90(bool applicationTeardown=false)
    {
        var editor=_surveyorEditor90;
        if(editor is not null&&!applicationTeardown&&!_surveyorDiscardAuthorized90&&(editor.HasFault||editor.HasUnsavedChanges))
            throw new InvalidOperationException("Confirm discarding editor changes before replacing this Scene.");
        CloseSurveyorNavigationHelp93();
        _surveyorAutosave93=null;
        _surveyorNativeNavigation93.Reset();
        CancelSurveyorThumbsticks93();
        try
        {
            using var retired=new SurveyorOwnedResources21();
            RetireSurveyorDialogs98(retired);
            if(_surveyorDormantResources26 is{}dormant26)retired.Own(dormant26);
            if(_surveyorResources90 is{}resources)retired.Own(resources);
            if(editor is not null)retired.Own(new SurveyorDiscardOwner90(editor));
            if(_surveyorTrainVisibility90 is{}visibility)retired.Own(visibility);
            if(_surveyorEnvironment28 is{}environment28)retired.Own(environment28);
        }
        finally
        {
            ClearSurveyorPlacementPiece97f11();
            ClearSurveyorWorldHelpers98();
            ClearSurveyorLivePreview97f11(); // build97-fix11
            RestoreSurveyorBorrowedClock93();
            // A failed retirement cannot leave an already-disposed controller
            // reachable as a live editor. All errors still propagate to Error.
            _surveyorEnvironment28=null;_surveyorTrainVisibility90=null;_surveyorResources90=null;_surveyorDormantResources26=null;_surveyorEditor90=null;_surveyorDesktop90=null;
            _svBound96 = null;
            _surveyorPointer90=_surveyorCamera90=_surveyorDiscard90=_surveyorDiscardAuthorized90=false;
            _surveyorHostCapture90=null;_surveyorRuleTapDialog98=null;_surveyorOrderDrag98=null;_surveyorOrderScroll98=null;_surveyorPending90=null;_surveyorWindowClose90=false;
            _localSessionPublication98=null;_surveyorCurrentContent90=null;_surveyorSceneSession90=null;_surveyorReopen90=null;
            ClearSurveyorDriverRequest98();
            _svLatestManualSave98=null;
            _pendingHighlandCheckpoint98=null;
            ClearSurveyorExitSave98();
        }
    }
    private readonly MobileTouchGesture136 _svModalTouch98=new();
    private bool SuppressSurveyorModalTouch98()
    {
        bool suppress=_svModalTouch98.SuppressTap;
        foreach(var sample in _pointerRouter.TouchFrame136)
        {
            _svModalTouch98.Accept(sample,false);
            suppress|=_svModalTouch98.SuppressTap;
        }
        if(_svModalTouch98.Count==0)_svModalTouch98.Cancel();
        return suppress;
    }
    private bool ProcessSurveyorPointer90()
    {
        if(_shellState!=ShellStateKind.Surveyor||_surveyorDesktop90 is not{}desktop||_camera is null)return false;
        // Global overlays use the common pointer dispatcher. Do not consume their
        // queued Down/Up as editor clicks or clear their Settings draft. FocusLost
        // cancels the real editor stroke; it does NOT dismiss editor-owned modals.
        if(SurveyorOverlayOwnsInput98)
        {
            desktop.FocusLost();desktop.EndTextEntry90();
            _surveyorPointer90=_surveyorCamera90=false;_surveyorHostCapture90=null;_surveyorRuleTapDialog98=null;_surveyorOrderDrag98=null;_surveyorOrderScroll98=null;
            _surveyorNativeNavigation93.Block();CancelSurveyorThumbsticks93();
            _svDialogDrag96=null;
            ResetSurveyorTouch97f4(); // build97-fix4
            _svModalTouch98.Cancel();
            return false;
        }
        if (!IsFocused || _pointerRouter.Cancelled)
        {
            desktop.FocusLost(); desktop.EndTextEntry90(); ResetSurveyorTouch97f4(); _svModalTouch98.Cancel();
            _surveyorPointer90 = false; _surveyorHostCapture90 = null; _surveyorRuleTapDialog98 = null;
            _surveyorOrderDrag98 = null; _surveyorOrderScroll98 = null;
            _svDialogDrag96=null;
            return true;
        }
        float wheel = MouseState.ScrollDelta.Y;
        if (wheel != 0 && !_svMenuOpen93 && !ScrollSurveyorDialog97f12(UiPointer, wheel) && !SurveyorDialogBlocksWorld97f11 &&
            UiControlAt(UiPointer)?.Id.StartsWith("editor-host:sv96dlg", StringComparison.Ordinal) != true)
            desktop.ScrollList97f11(UiPointer.X, UiPointer.Y, wheel);
        // build97-fix4: the gesture tracker cannot see touches while a dialog owns the screen; reset it so no phantom
        // contact survives (it turned every later tap into a two-finger camera gesture on phones).
        if(SurveyorDialogBlocksWorld97f11)
        {
            ResetSurveyorTouch97f4();
            if(SuppressSurveyorModalTouch98())
            {
                _surveyorHostCapture90=null;_surveyorRuleTapDialog98=null;
                _surveyorOrderDrag98=null;_surveyorOrderScroll98=null;
                _surveyorToolFeedback98=null;_svDialogDrag96=null;
                _shellClickConsumed=true;return true;
            }
        }
        else
        {
            _svModalTouch98.Cancel();
            if(ProcessSurveyorMiniMapTouch350()||ProcessSurveyorTouch96(desktop))
            {_svDialogDrag96=null;return true;}
        }
        if (_pointerRouter.SecondaryPressed && !SurveyorDialogBlocksWorld97f11)
            desktop.ContextAdvancedBookmark98(UiPointer.X,UiPointer.Y);
        var samples=_pointerRouter.PrimaryFrame87;Vector2 final=_pointerRouter.Pixel;bool finalDown=_pointerRouter.Down;bool dispatched=false;
        void Dispatch(Vector2 pixel,bool pressed,bool down,bool released,bool sampled=true)
        {
            if(ClientSize.X<=0||ClientSize.Y<=0)return;
            desktop.BindActualPointerView90(_camera,pixel,new Vector2(ClientSize.X,ClientSize.Y));
            Vector2 ui=UiPointer;
            if(down||released)
                UpdateSurveyorDialogDrag96(ui,pressed);
            if(!down)_svDialogDrag96=null;
            UiControl? host=_shellControls.LastOrDefault(c=>(c.Id.StartsWith("editor-host:",StringComparison.Ordinal)||c.Id.StartsWith("editor-camera:",StringComparison.Ordinal)||IsRestoreControl98(c.Id))&&ui.X>=c.X&&ui.Y>=c.Y&&ui.X<c.X+c.W&&ui.Y<c.Y+c.H);
            if(pressed&&host is null&&_svMenuOpen93)
            {
                _svMenuOpen93=false;
                _surveyorPointer90=false;
                _surveyorToolFeedback98=null;
                return;
            }
            if(pressed&&host is null&&_svDialog96 is { OpenEnvironmentDrop350:not null } environment)
            {
                environment.OpenEnvironmentDrop350=null;
                _surveyorPointer90=false;
                _surveyorToolFeedback98=null;
                return;
            }
            if(pressed) _surveyorToolFeedback98 = host is null ? UiControlAt(ui)?.Id : null;
            if(released) _surveyorToolFeedback98 = null;
            if(pressed&&host is not null)
            {
                if (host.Id.StartsWith("editor-camera:", StringComparison.Ordinal)) desktop.YieldEditPointerToCamera98();
                else desktop.FocusLost();
                desktop.EndTextEntry90();_surveyorPointer90=false;
                _surveyorHostCapture90=host.Enabled?host.Id:null;
                // Build 98: the original calendar (0x6c9ba0) chooses a day on press, not on release.
                if(host.Enabled&&host.Id.StartsWith("editor-host:sv96dlg:date-d",StringComparison.Ordinal))
                {_surveyorHostCapture90=null;host.OnClick?.Invoke();return;}
                CaptureSurveyorOrder98(_surveyorHostCapture90,ui);
                _surveyorRuleTapDialog98=_pointerRouter.IsTouch&&host.Enabled&&
                    host.Id.StartsWith("editor-host:sv96dlg:property:",StringComparison.Ordinal)?_svDialog96:null;
                _surveyorRuleTapBounds98=new(host.X,host.Y,host.X+host.W,host.Y+host.H);
                return;
            }
            if(_surveyorHostCapture90 is{}capture)
            {
                if(TrackSurveyorOrder98(ui,released,sampled))
                {
                    _surveyorRuleTapDialog98=null;
                    if(released)_surveyorHostCapture90=null;
                    return;
                }
                if(_surveyorRuleTapDialog98 is not null)
                {
                    var bounds=_surveyorRuleTapBounds98;
                    var nearest=new Vector2(Math.Clamp(ui.X,bounds.X,bounds.Z),Math.Clamp(ui.Y,bounds.Y,bounds.W));
                    if((ui-nearest).Length*_ui!.Scale>PointerRouter.JunctionTapSlopPixels) _surveyorRuleTapDialog98=null;
                }
                if(released)
                {
                    _surveyorHostCapture90=null;
                    if(_surveyorRuleTapDialog98 is not null&&ReferenceEquals(_surveyorRuleTapDialog98,_svDialog96))
                        host=_shellControls.LastOrDefault(control=>control.Id==capture);
                    _surveyorRuleTapDialog98=null;
                    if(host is {Enabled:true}&&host.Id==capture)host.OnClick?.Invoke();
                }
                return;
            }
            if(_surveyorDiscard90)return;
            var ray=SurveyorWorldRay.FromCamera(_camera,pixel,Vector2.Zero,new Vector2(ClientSize.X,ClientSize.Y));
            UpdateSurveyorBrush98(desktop,host is null && ui.X < desktop.EditorPanelLeft93,ray);
            bool nativeCameraPointerCovered = desktop.NativeCameraMoveActive98 && (host is not null || !SurveyorWorldPoint96(ui));
            if(pressed)
            {
                if (desktop.BeginAdvancedFilterDrag98(ui.X,ui.Y,_shellWall.Elapsed.TotalSeconds)) return;
                _surveyorPointer90=desktop.PointerDown(ui.X,ui.Y,ray);
            }
            else if(down&&_surveyorPointer90&&!nativeCameraPointerCovered)desktop.PointerMove96(ui.X,ui.Y,ray);
            if (released)
            {
                bool filterDrop = desktop.EndAdvancedFilterDrag98(ui.X,ui.Y);
                filterDrop |= desktop.EndAdvancedBookmarkPointer98(ui.X,ui.Y,
                    _pointerRouter.IsTouch && _shellWall.Elapsed.TotalSeconds - desktop.AdvancedBookmarkPressed98 >= PointerRouter.TouchHoldSeconds);
                if (_surveyorPointer90 && !filterDrop)
                {
                    if (nativeCameraPointerCovered) desktop.PointerUp();
                    else desktop.PointerRelease97f11(ui.X, ui.Y, ray);
                }
                _surveyorPointer90 = false;
            }
            if(desktop.Status.Length>0)_shellMessage=desktop.Status;
            PromptLockedLayer97f4(desktop,pressed); // build97-fix4: original "unlock and show this layer?" prompt
        }
        try
        {
            foreach(var sample in samples)
            {
                if(sample.Button!=PointerButton.Primary||sample.Phase==PointerPhase.Cancel)continue;
                bool down=sample.Phase==PointerPhase.Down||sample.Phase!=PointerPhase.Up&&(dispatched?_pointerRouter.Down:_pointerRouter.PrimaryDownAtFrameStart87);
                var dialogBefore=_svDialog96;
                var editorLayoutBefore = desktop.PointerLayoutOwner98;
                bool menuBefore=_svMenuOpen93, discardedBefore=_surveyorDiscard90;
                int paneBefore=dialogBefore?.Pane??0;
                string? dropBefore=dialogBefore?.OpenEnvironmentDrop350;
                int listBefore = dialogBefore?.ListScroll ?? 0;
                int dropScrollBefore = dialogBefore?.EnvironmentDropScroll350 ?? 0;
                bool? okayBefore = dialogBefore?.OkEnabled;
                _pointerRouter.ReplayUiPrimary87(sample.Pixel,down,sample.PointerId);
                Dispatch(sample.Pixel,sample.Phase==PointerPhase.Down,down,sample.Phase==PointerPhase.Up);
                dispatched=true;
                if(_shellState!=ShellStateKind.Surveyor||SurveyorOverlayOwnsInput98)break;
                if(editorLayoutBefore != desktop.PointerLayoutOwner98 ||
                    !ReferenceEquals(dialogBefore,_svDialog96)||menuBefore!=_svMenuOpen93||
                    discardedBefore!=_surveyorDiscard90||paneBefore!=(_svDialog96?.Pane??0)||
                    dropBefore!=_svDialog96?.OpenEnvironmentDrop350 ||
                    listBefore != (_svDialog96?.ListScroll ?? 0) ||
                    dropScrollBefore != (_svDialog96?.EnvironmentDropScroll350 ?? 0) ||
                    okayBefore != _svDialog96?.OkEnabled)
                    LayoutShellControls();
            }
            if(!dispatched)Dispatch(final,false,finalDown,false,false);
            _surveyorEditor90?.FlushSplineMovePublication98();
        }
        catch(Exception error)when(SurveyorInputFailure90(error))
        {
            DebugLog.Add(DebugSeverity.Error, "surveyor-input", error.ToString());
            _shellMessage="Editor input refused: "+error.Message;desktop.FocusLost();_surveyorPointer90=false;_surveyorHostCapture90=null;_surveyorOrderDrag98=null;_surveyorOrderScroll98=null;_svDialogDrag96=null;
            if(_surveyorEditor90 is null)SetShellState(ShellStateKind.Error,"Editor retirement failed: "+error.Message);
        }
        finally{_pointerRouter.ReplayUiPrimary87(final,finalDown);}
        if(desktop.RequestedOpenBundle90 is{}open)
        {desktop.ClearRequestedOpenBundle90();try{RequestOpenSurveyorBundle90(open);}catch(Exception error)when(SurveyorInputFailure90(error)){_shellMessage="Open refused: "+error.Message;}}
        _shellClickConsumed=true;return true;
    }
    private bool HandleSurveyorText90(string text)
        =>SurveyorTextOwnsInput90&&(HandleSurveyorDialogText96(text)||
            _surveyorDesktop90 is{}textDesktop96&&textDesktop96.TextInput90(text));
    private bool HandleSurveyorKey90(Keys key,bool control,bool shift)
    {
        if(!SurveyorTextOwnsInput90)return false;
        if(HandleSurveyorDialogKey96(key,control,shift))return true;
        if(_surveyorDesktop90 is not{TextEntryActive90:true})return true;
        if(key is Keys.Enter or Keys.KeyPadEnter){_surveyorDesktop90!.EndTextEntry90();return true;}
        var mapped=SettingsEditorDesktopKey(key,control,shift);
        if(mapped.Mapped)_surveyorDesktop90!.TextKey90(mapped.Code,mapped.Flags);
        return true;
    }
    private void UpdateSurveyorCamera90(float seconds)
    {
        if (SurveyorDriverLoading98) return;
        _scene?.AdvanceSurveyorAnimationClock97f11(seconds);
        RenderSurveyorPreviews96(); // build96: 3D preview boxes, drawn here (update phase, outside the UI batch)
        if(_shellState!=ShellStateKind.Surveyor||_surveyorDesktop90 is not{}desktop||_camera is null){_surveyorNativeNavigation93.Block();CancelSurveyorThumbsticks93();return;}
        desktop.AdvanceDrawer98(seconds);
        bool cameraButton=_surveyorHostCapture90?.StartsWith("editor-camera:",StringComparison.Ordinal)==true;
        if (!IsFocused || _pointerRouter.Cancelled || ExceptionModal98 || desktop.ModalOpen || desktop.TextEntryActive90 || _surveyorDiscard90 ||
            _svMenuOpen93 || _shellSettingsOpen || _driverSettingsOpen ||
            AchievementsOwnsInput98 || SourceHelpOwnsInput78 || _surveyorNavigationHelp93 ||
            _surveyorEditor90 is not { HasFault: false } || (_surveyorHostCapture90 is not null && !cameraButton))
        {
            _surveyorCamera90 = false;
            _surveyorNativeNavigation93.Block();
            CancelSurveyorThumbsticks93();
            SuspendSurveyorRoamInput98(seconds,
                IsFocused && _surveyorEditor90 is { HasFault: false });
            return;
        }
        if(KeyboardState.IsKeyDown(Keys.LeftControl)||KeyboardState.IsKeyDown(Keys.RightControl))
        {_surveyorNativeNavigation93.Block();CancelSurveyorThumbsticks93();try{if(KeyboardState.IsKeyPressed(Keys.Z)&&_surveyorEditor90!.CanUndo)desktop.Undo();if(KeyboardState.IsKeyPressed(Keys.Y)&&_surveyorEditor90!.CanRedo)desktop.Redo();}catch(Exception error)when(SurveyorInputFailure90(error)){_shellMessage=error.Message;}return;}
        // Share the visible F2 Driver command and keep the existing modal,
        // focus and held-edit input restrictions above this dispatch.
        if (_surveyorHostCapture90 is null && !_surveyorPointer90 &&
            _surveyorEditor90 is { InStroke:false } && KeyboardState.IsKeyPressed(Keys.F2))
        {
            _surveyorNativeNavigation93.Block();
            CancelSurveyorThumbsticks93();
            StartDriverFromSurveyor96();
            return;
        }
        // build96 (user): moving around in the Surveyor is the same as free roam (same native roaming camera).
        _surveyorCamera90=false;
        UpdateSurveyorRoam96(seconds,cameraButton);
    }
    protected override void OnClosing(CancelEventArgs args)
    {
        if(_surveyorNavigationHelp93)CloseSurveyorNavigationHelp93();
        // A system close during the ordinary Quit prompt must also close the app
        // after the player confirms. Leave route replacement prompts with their own action.
        if (!_surveyorDiscardAuthorized90 && _surveyorDiscard90 &&
            _surveyorReopen90 is null && _pendingBlankRoute97f1 is null)
            _surveyorWindowClose90 = true;
        if (!_surveyorDiscardAuthorized90 && _surveyorEditor90 is { HasFault:false, HasUnsavedChanges:false } pendingEditor &&
            _surveyorDesktop90?.HasUnpublishedEditorTools97f11 != true && HoldSurveyorExitForManualSave98(pendingEditor,true))
        {
            args.Cancel=true;
            return;
        }
        if(_surveyorEditor90 is{}editor&&!_surveyorDiscardAuthorized90&&
            (editor.HasFault||editor.HasUnsavedChanges||_surveyorDesktop90?.HasUnpublishedEditorTools97f11==true))
        {
            args.Cancel=true;
            if (!_surveyorDiscard90)
            {
                _surveyorDesktop90!.EndTextEntry90();
                RequestCloseSurveyor90();
                if (_surveyorDiscard90) _surveyorWindowClose90 = true;
            }
            return;
        }
        base.OnClosing(args);
    }
}
#endif
