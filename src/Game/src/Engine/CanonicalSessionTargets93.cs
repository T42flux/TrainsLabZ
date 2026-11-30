using System.Collections.ObjectModel;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed record CanonicalSessionTargetSnapshot93(string MapId,string BaseProfileId,string SourceSha256,
    IReadOnlyDictionary<string,SessionNavigationLocation93> Targets,IReadOnlyList<string> Unavailable);
public sealed record CanonicalRouteTargetSnapshot93(string RouteSourceSha256,
    IReadOnlyDictionary<string,SessionNavigationLocation93> Targets,IReadOnlyList<string> Unavailable);

/// <summary>Pre-host admission snapshot from actual admitted scene/profile and its
/// ViewerSim actors. Not user authoring input, and not moving-world telemetry.</summary>
public static class CanonicalSessionTargets93
{
    public static CanonicalRouteTargetSnapshot93 CaptureRouteSource(string mapDirectory, string expectedNativeTrackSha256)
        => CaptureRouteSource(mapDirectory, expectedNativeTrackSha256, null);

    private static bool MatchesOriginalRosworthTrack97f11(string map, byte[]? canonical, string expectedHash, string actualHash)
        => canonical is not null && string.Equals(NativeDomainBytes93.Hash(canonical), expectedHash, StringComparison.OrdinalIgnoreCase) &&
            NativeRouteContent111.IsCanonicalRosworthTrailer97f11(map, canonical, actualHash);

    private static CanonicalRouteTargetSnapshot93 CaptureRouteSource(string mapDirectory, string expectedNativeTrackSha256,
        byte[]? originalRosworthTrack)
    {
        var route=AuthoredRouteData.LoadOptional(mapDirectory)??throw new InvalidDataException("No actual admitted route source for target snapshot.");
        if (!route.Sha256.Equals(expectedNativeTrackSha256, StringComparison.OrdinalIgnoreCase) &&
            !MatchesOriginalRosworthTrack97f11(Path.GetFileName(mapDirectory), originalRosworthTrack, expectedNativeTrackSha256, route.Sha256))
            throw new InvalidDataException("Target route source differs from reviewed native track bytes.");
        var source=TracksideObjectSource.Load(mapDirectory,route);
        if(source.ForeignHandles.Count!=0)throw new InvalidDataException("Canonical target source has foreign authored handles.");
        var targets=new Dictionary<string,SessionNavigationLocation93>(StringComparer.Ordinal);var unavailable=new List<string>();
        foreach(var item in source.Objects)
        {
            if(item.WorldPosition.Length!=3){unavailable.Add("route:"+item.Id+": source has no world position triple");continue;}
            var p=item.WorldPosition;var position=new SessionNavigationLocation93(p[0],p[1],p[2]);
            if(!double.IsFinite(position.X)||!double.IsFinite(position.Y)||!double.IsFinite(position.Z)||!targets.TryAdd("route:"+item.Id,position))throw new InvalidDataException("Invalid/duplicate canonical source target.");
            if(item.Kind=="signal"&&!targets.TryAdd("signal:"+item.Id,position))throw new InvalidDataException("Duplicate canonical signal alias.");
        }
        if(source.WithoutAuthoredHandle>0)unavailable.Add(source.WithoutAuthoredHandle+" non-track-coordinate route objects are not fabricated as targets");
        return new(route.Sha256,new ReadOnlyDictionary<string,SessionNavigationLocation93>(targets),unavailable.AsReadOnly());
    }
    public static CanonicalSessionTargetSnapshot93 Capture(SceneAssets assets,TrainSim? viewer,UserNativeEnvelopeResult93 nativeAdmission)
    {
        if(!nativeAdmission.CanPrepareDriverSource)throw new InvalidOperationException("Native envelope contains an unconverted domain.");
        nativeAdmission.Track93?.PrimeActualSource(assets);
        var basis=nativeAdmission.Base;
        if(!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(assets.AssetsDir)),nativeAdmission.SceneAssetsRoot,StringComparison.OrdinalIgnoreCase)||
            assets.MapId!=basis.RuntimeRouteId||assets.AuthoredSession is not{}selected||selected.Id!=basis.RuntimeSessionId||
            selected.SourceSha256!=basis.SourceSha256||!UserNativeEnvelopeAdmission93.SameBase(selected.Kuid,basis.NativeProfileKuid))
            throw new InvalidDataException("Canonical targets require the actual selected packaged scene/profile context.");
        var targets=new Dictionary<string,SessionNavigationLocation93>(StringComparer.Ordinal);var unavailable=new List<string>();
        void Add(string key,SessionNavigationLocation93 position)
        {
            if(!double.IsFinite(position.X)||!double.IsFinite(position.Y)||!double.IsFinite(position.Z)||!targets.TryAdd(key,position))
                throw new InvalidDataException("Canonical source target is duplicated or has nonfinite coordinates: "+key);
        }
        foreach(var item in assets.AuthoredObjects)
        {var p=item.SerializedPosition;Add("route:"+item.RouteObjectId,new(p.X,p.Y,p.Z));if(item.Kind=="signal")Add("signal:"+item.RouteObjectId,new(p.X,p.Y,p.Z));}
        if(assets.AuthoredRoute is{}route)
        {
            string expected=nativeAdmission.OriginalMembers["route/mapfile.trk"];
            string effective=ReferenceEquals(assets.UserTrackInput93,nativeAdmission.Track93)&&nativeAdmission.Track93 is{}track?track.Proof.CurrentSha256:expected;
            // Publication still owns the original editor Scene with its
            // separately published render edits. Only the later Driver source
            // view carries NativeCompletion93; never pretend that view already
            // exists at the earlier canonical-original target discovery phase.
            if(nativeAdmission.Topology93 is{}topology&&assets.NativeCompletion93 is not null)
            {
                var current=NativeCompletionBindings93.Require(assets);
                if(!ReferenceEquals(current.Snapshot,topology.Snapshot))throw new InvalidDataException("Canonical targets use another admitted native topology contribution.");
                effective=current.Composition.GraphSha256;
                foreach(var actor in current.Junctions.Current)
                {var p=actor.Actor.Position;Add(actor.ActorKey,new(p.SectorX*720d+p.X,p.Z,-(p.SectorY*720d+p.Y)));}
            }
            byte[]? canonical = assets.MapId == NativeRouteContent111.Rosworth
                ? File.ReadAllBytes(Path.Combine(nativeAdmission.OriginalBundle, "route", "mapfile.trk")) : null;
            if (!route.Sha256.Equals(effective, StringComparison.OrdinalIgnoreCase) &&
                (assets.NativeCompletion93 is not null || effective != expected ||
                    !MatchesOriginalRosworthTrack97f11(assets.MapId, canonical, expected, route.Sha256)))
                throw new InvalidDataException("Loaded scene route differs from its exact original/current typed native track source.");
            var source = CaptureRouteSource(Path.Combine(assets.AssetsDir, "maps", assets.MapId), expected, canonical);
            foreach(var item in source.Targets)Add(item.Key,item.Value);
            unavailable.AddRange(source.Unavailable);
        }
        else unavailable.Add("No admitted authored route source");
        if(viewer is null)unavailable.Add("No actual ViewerSim vehicle population");
        else foreach(var car in viewer.Trains.Where(t=>!t.Consumed).SelectMany(t=>t.Vehicles).Distinct())
        {
            int consist=car.SourceConsistIndex,index=car.SourceVehicleIndex;
            if(consist<0||consist>=assets.Consists.Count||index<0||index>=assets.Consists[consist].Vehicles.Count)
            {unavailable.Add("vehicle:"+car.SourceKey+": no source ordinal");continue;}
            var actual=assets.Consists[consist].Vehicles[index];
            if(car.AuthoredSeed is not{}seed||seed.ProfileSha256!=basis.SourceSha256||seed!=actual.AuthoredSeed)
            {unavailable.Add("vehicle:"+car.SourceKey+": source seed/profile not admitted");continue;}
            var p=actual.Position;Add("vehicle:"+car.SourceKey,new(p.X,p.Y,p.Z));
        }
        return new(assets.MapId,selected.Id,selected.SourceSha256,new ReadOnlyDictionary<string,SessionNavigationLocation93>(targets),unavailable.AsReadOnly());
    }
}
