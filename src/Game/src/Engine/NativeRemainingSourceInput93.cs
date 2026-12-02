using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine;

/// <summary>One admission/preparation path for mixed native domains. The original
/// compiled source remains the package trust anchor; no current native bank is
/// normalized back to it to make admission pass.</summary>
public sealed class NativeRemainingSourceInput93
{
    private readonly Dictionary<string,byte[]> original;
    private readonly IReadOnlyDictionary<string,string> pins;
    public NativeDomainBundle93 Source {get;}
    public NativeEditorHydrationContract93 Hydration93 {get;}
    internal bool RouteOnly98 {get;}
    public string AssetsRoot {get;}
    public string MapId {get;}
    private readonly TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorProfileJunctionEdit98[] profilePoints98;
    private readonly HashSet<NativeDomainKey93>? stockMoves98;
    public NativeRemainingSourceInput93(string authenticatedSceneRoot,string map,IReadOnlyDictionary<string,byte[]> baseline,IReadOnlyDictionary<string,byte[]> current,IReadOnlyDictionary<string,string> authenticatedAbsolutePins,NativeTrainAuthoringSave93? trainAuthority=null,IReadOnlyList<NativeTrainStockSource93>? installedStock=null)
        : this(authenticatedSceneRoot, map, baseline, current, authenticatedAbsolutePins, trainAuthority, installedStock, null) { }

    internal NativeRemainingSourceInput93(string authenticatedSceneRoot, string map,
        IReadOnlyDictionary<string, byte[]> baseline, IReadOnlyDictionary<string, byte[]> current,
        IReadOnlyDictionary<string, string> authenticatedAbsolutePins, NativeTrainAuthoringSave93? trainAuthority,
        IReadOnlyList<NativeTrainStockSource93>? installedStock, string? localStockState, string? packagedAssetsRoot = null,
        IReadOnlyList<TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorProfileJunctionEdit98>? pointEdits98=null,
        IReadOnlyList<TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorStockJunctionMove98>? stockMoves=null,
        bool routeOnly98=false, bool localSessionTrains98=false)
    {
        RouteOnly98 = routeOnly98;
        AssetsRoot=Path.GetFullPath(authenticatedSceneRoot);MapId=map;original=baseline.ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);pins=new System.Collections.ObjectModel.ReadOnlyDictionary<string,string>(authenticatedAbsolutePins.ToDictionary(p=>Path.GetFullPath(p.Key),p=>p.Value,StringComparer.OrdinalIgnoreCase));
        // Authenticate every external donor against the existing complete source
        // pins, not a caller-provided hash inside its construction receipt.
        var authenticatedStock=new List<NativeTrainStockSource93>();
        string root=AssetsRoot.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
        string package=Path.TrimEndingDirectorySeparator(Path.GetFullPath(packagedAssetsRoot??AssetsRoot));
        foreach(var stock in installedStock??Array.Empty<NativeTrainStockSource93>())
        {
            if(Path.IsPathRooted(stock.InstalledMember)||stock.InstalledMember.Contains(".tzarc",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Native train donor is not an installed compatible logical member.");
            string path=stock.InstalledPath98??Path.GetFullPath(Path.Combine(root,stock.InstalledMember));
            byte[] bytes=(byte[])stock.NativeBytes.Clone();
            var exact = stock with { NativeBytes = bytes };
            bool packaged = UserSessionRegistry93.Within(package, path) &&
                pins.TryGetValue(path, out string? pin) && NativeDomainBytes93.Hash(bytes) == pin;
            if (!packaged && !LocalClass47Stock98.AuthenticatesInstalledDonor(localStockState, exact))
                throw new InvalidDataException("Native train stock donor is not authenticated by the installed full source pins: " + stock.InstalledMember);
            authenticatedStock.Add(exact);
        }
        Source=new(baseline,current,map==NativeRouteContent111.NewRoute97f1,routeOnly98,
            localSessionTrains98 ? trainAuthority?.LocalSessionTrainBank98 : null);
        profilePoints98=pointEdits98?.ToArray()??[];
        if (stockMoves is { Count:>0 })
            stockMoves98=stockMoves.Select(move=>new NativeDomainKey93(move.Session?"session/profile.obs":"route/mapfile.obs",move.Id)).ToHashSet();
        NativeProfileJunctions98.RequireStockOwners(original["route/mapfile.obs"],current["route/mapfile.obs"],profilePoints98);
        Hydration93=new NativeEditorHydrationContract93(original,Source.Capture(),trainAuthority,authenticatedStock,profilePoints98,routeOnly98,localSessionTrains98);
        SurveyorNativeRoute Decode(IReadOnlyDictionary<string,byte[]> files)
        {var catalogue=new SurveyorNativeCatalog();catalogue.Admit(files["route/config.chump"]);catalogue.Admit(files["session/config.chump"]);return new(files,catalogue,routeOnly98);}
        var before=Decode(original);var raw=current.Where(p=>p.Key!="port/surveyor-board-construction-v1.bin").ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);var after=Decode(raw);
        if(before.RouteId!=after.RouteId||before.SessionId!=after.SessionId)throw new InvalidDataException("Edited domains changed the selected original route/profile identities.");
        var encoded=after.EncodeFiles();if(encoded.Count!=raw.Count||raw.Any(p=>!encoded.TryGetValue(p.Key,out var bytes)||!p.Value.AsSpan().SequenceEqual(bytes)))throw new InvalidDataException("Complete edited native contribution did not roundtrip its actual codecs.");
        var owned=new HashSet<string>(new[]{"route/mapfile.obs","session/profile.obs","route/mapfile.trk","session/profile.trk","route/mapfile.lyr","session/profile.lyr","route/mapfile.trc","session/profile.dat","route/config.chump","session/config.chump","route/mapfile.gnd"},StringComparer.Ordinal);
        if(original.TryGetValue(SurveyorNativeBookmarks98.File,out var bookmarks))
        {
            SurveyorNativeBookmarks98.ValidateEdit(bookmarks,raw[SurveyorNativeBookmarks98.File]);
            owned.Add(SurveyorNativeBookmarks98.File);
        }
        foreach(var member in original)if(!member.Value.AsSpan().SequenceEqual(raw[member.Key])&&!owned.Contains(member.Key))throw new InvalidDataException("Edited native member has no actual source consumer: "+member.Key);
    }
    public SceneAssets PrepareScene93(SceneAssets actualOriginal,SceneAssets currentTrackSource,NativeAuthoredRouteBinding currentBinding,string actualSoundCataloguePath)
        => PrepareScene93(actualOriginal,currentTrackSource,currentBinding,actualSoundCataloguePath,false);

    internal SceneAssets PrepareScene93(SceneAssets actualOriginal,SceneAssets currentTrackSource,
        NativeAuthoredRouteBinding currentBinding,string actualSoundCataloguePath,bool retainLegacyFreshDwarfs98)
    {
        byte[] canonicalTrack = original["route/mapfile.trk"];
        bool sameOriginal = actualOriginal.AuthoredRoute is { } loaded &&
            (loaded.Sha256 == NativeDomainBytes93.Hash(canonicalTrack) ||
            NativeRouteContent111.IsCanonicalRosworthTrailer97f11(MapId, canonicalTrack, loaded.Sha256));
        if (Path.GetFullPath(actualOriginal.AssetsDir) != AssetsRoot || actualOriginal.MapId != MapId || !sameOriginal ||
            currentTrackSource.MapId != MapId || !ReferenceEquals(currentTrackSource.AuthoredRoute, currentBinding.Source) ||
            !ReferenceEquals(currentTrackSource.Meshes, actualOriginal.Meshes) || !ReferenceEquals(currentTrackSource.Materials, actualOriginal.Materials))
            throw new InvalidDataException("Mixed native source preparation needs its actual original/current scene owners.");
        string directory=Path.Combine(AssetsRoot,"maps",MapId);var docs=new NativeOriginalDocuments93(directory,pins);
        var resources=new NativeRuntimeSceneryTemplates93(Source,actualOriginal,Path.Combine(directory,"surveyor","resources"),Path.Combine(directory,"scenery_assembly.json"),actualSoundCataloguePath,pins);
        bool keepVerifiedLegacyMounts = RouteOnly98 || MapId == NativeRouteContent111.Rosworth;
        bool unchangedLegacyTrack = keepVerifiedLegacyMounts &&
            new[] { "route/mapfile.trk", "session/profile.trk" }
                .All(member => Source.Hashes[member] == NativeDomainBytes93.Hash(original[member]));
        var unchangedLegacyHosts = !unchangedLegacyTrack && keepVerifiedLegacyMounts
            ? UnchangedLegacyHosts98(canonicalTrack, actualOriginal.AuthoredRoute!, Source.CombinedTrack, currentBinding.Source)
            : null;
        var scenery = new NativeObsSceneProjection93(Source, actualOriginal.Placements, docs, currentBinding,
            resources.CaptureSet(), retainLegacyAttachmentPoses: unchangedLegacyTrack, installedSignalAssets98: actualOriginal,
            unchangedLegacyAttachmentHost98: unchangedLegacyHosts,stockJunctionMoves98:stockMoves98,
            retainLegacyFreshDwarfs98: retainLegacyFreshDwarfs98);
        var templates=QuickDriveVehicleTemplates.Load(actualOriginal,Path.Combine(AssetsRoot,"catalog","quickdrive_vehicle_templates.json"));
        var vehicles = new NativeVehicleSceneProjection93(Source, templates, currentBinding);
        Source.RequireHydration97f11(Hydration93);
        Hydration93.RequireNormalFactory93(vehicles);
        vehicles.ReportUnavailableOriginalConsists98("local-playtest-train-catalogue");
        var plan=new NativeRemainingScenePlan93(Source,scenery,vehicles);
        if (profilePoints98.Length!=0)
        {
            var native=currentTrackSource.NativeCompletion93??throw new InvalidDataException("Session points require the admitted current native route.");
            plan.ProfileJunctionBranches98=NativeProfileJunctions98.Bind(profilePoints98,native.Snapshot.RouteJunctions,native.Geometry);
        }
        return currentTrackSource.WithEditedDomains93(plan);
    }
    private static Func<uint,bool> UnchangedLegacyHosts98(byte[] original, AuthoredRouteData before,
        byte[] current, AuthoredRouteData after)
    {
        var originalLinks = new SurveyorNativeRecords(original,0,2);
        var currentLinks = new SurveyorNativeRecords(current,0,2);
        var beforeKnots = new SurveyorNativeRecords(original,originalLinks.EndOffset).Records.ToDictionary(row => row.Id);
        var afterKnots = new SurveyorNativeRecords(current,currentLinks.EndOffset).Records.ToDictionary(row => row.Id);

        bool SameRecord(int beforeTag, int afterTag)
        {
            int length = checked(20 + NativeDomainBytes93.Extent(original,beforeTag+12,original.Length-beforeTag-16));
            int currentLength = checked(20 + NativeDomainBytes93.Extent(current,afterTag+12,current.Length-afterTag-16));
            return length == currentLength &&
                original.AsSpan(beforeTag-4,length).SequenceEqual(current.AsSpan(afterTag-4,currentLength));
        }
        bool SameKnot(uint id) => beforeKnots.TryGetValue(id,out var old) && afterKnots.TryGetValue(id,out var next) &&
            SameRecord(old.Offset+4,next.Offset+4);
        bool SameLink(AuthoredRouteLink a, AuthoredRouteLink b) =>
            SameRecord(a.RecordOffset,b.RecordOffset) && SameKnot(a.Start) && SameKnot(a.End);

        return handle =>
        {
            if (!before.Links.TryGetValue(handle,out var old) || !after.Links.TryGetValue(handle,out var next) ||
                !SameLink(old,next)) return false;
            bool hadParent = before.CompositeParents.TryGetValue(handle,out uint oldParent);
            bool hasParent = after.CompositeParents.TryGetValue(handle,out uint nextParent);
            return hadParent == hasParent && (!hadParent || oldParent == nextParent &&
                SameLink(before.Links[oldParent],after.Links[nextParent]));
        };
    }

    public void RequireCurrentNative93(IReadOnlyDictionary<string,byte[]> actual){Source.RequireSame(actual);Hydration93.RequireCurrent(actual);}
}
