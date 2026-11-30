using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Owning inputs, never coefficients or native after-images. Resource
/// identities must be logical IDs shared by actual owners, not native addresses
/// in normal saves. Branches and projection reflect the initialized owner state.</summary>
public sealed record NativeAuthoredRouteServices(
    IReadOnlyDictionary<uint,NativePortOwner> Owners,
    IReadOnlyDictionary<uint,NativeBridgePortOwner> Bridges,
    IReadOnlyDictionary<uint,sbyte> Branches,
    IReadOnlySet<uint> PreferredHandles,
    NativeTerrainProjection Projection);

/// <summary>Cold source initialization. Retained pre-capture sampling/control
/// history must be bound separately; it is not recreated by this constructor.</summary>
public sealed class NativeAuthoredRouteBinding
{
    public AuthoredRouteData Source { get; }
    public NativePortCurveCatalog Catalog { get; }
    public NativeAuthoredTrackRoute Route { get; }
    public NativeRouteResourceOwner? Resources { get; }
    public NativeRouteSectorOwner? Sectors { get; }
    public NativeRouteJunctionOwner? Junctions { get; private set; }

    /// <summary>Bind persistent live owners. Initial branches are read from the
    /// fingerprinted normal route bytes, not reset to zero or copied from a
    /// capture. Actual resource and terrain loaders retain their event ownership.
    /// The refresh receiver must be the production junction controller/registry.
    /// This factory does not claim to implement those loaders or UI permission.</summary>
    public static NativeAuthoredRouteBinding FromLiveScene(SceneAssets assets, byte[] routeBytes,
        NativeRouteResourceOwner resources, NativeRouteSectorOwner sectors,
        IReadOnlySet<uint> preferred, Action<uint,sbyte> refresh)
    {
        var source=assets.AuthoredRoute??throw new InvalidDataException("Missing original source route.");
        if (!ReferenceEquals(resources.Source,source) || !ReferenceEquals(sectors.Source,source))
            throw new InvalidDataException("Live route owners belong to another scene.");
        if (source.Links.Keys.Any(h=>!resources[h].Initialized))
            throw new InvalidDataException("Actual resource initialization events are incomplete.");
        var terrain=assets.AuthoredTerrain??throw new InvalidDataException("Missing original source terrain.");
        var specs=assets.SourceBridgeSpecifications??throw new InvalidDataException("Missing loaded source BridgeSpecs.");
        var inputs=NativeCompletionBindings93.BridgeInputs(assets,specs);
        var sourceProjection=new NativeSourceProjection(source,terrain,inputs,sectors.LoadedSectors);
        // Source definitions (+0xa8 and composite typed getters) are separate
        // from the resource assets at +0xc0. Do not retire BridgeSpecs when a
        // shape asset is removed. This cold factory retains scene-owned specs;
        // definition reload/retirement is a separate, not yet bound service.
        var bridges=source.Links.Values.ToDictionary(l=>l.Id,l=>new NativeBridgePortOwner(
            l.Kind=="rBkt"?inputs[l.Id].Height:null,
            source.CompositeParents.TryGetValue(l.Id,out uint parent)?inputs[parent].Height:null));
        var initial=source.Links.Keys.ToDictionary(h=>h,h=>resources[h].SourceOwner);
        var binding=new NativeAuthoredRouteBinding(source,new(initial,bridges,
            NativeRouteJunctionOwner.ReadInitialBranches(source,routeBytes),preferred,
            sectors.CreateProjection(sourceProjection.Owners)),resources,sectors);
        binding.Junctions=new(binding.Catalog,refresh);
        return binding;
    }

    /// <summary>Compute bridge/projection owners from normal loaded source
    /// specs/terrain. Resources, current branches/preferred handles and loaded
    /// sector admission remain actual owning inputs; no capture is read here.</summary>
    public static NativeAuthoredRouteBinding FromScene(SceneAssets assets,
        IReadOnlyDictionary<uint,NativePortOwner> resources,IReadOnlyDictionary<uint,sbyte> branches,
        IReadOnlySet<uint> preferred,IReadOnlySet<uint> loadedSectors)
    {
        var source=assets.AuthoredRoute??throw new InvalidDataException("Missing original source route.");
        var terrain=assets.AuthoredTerrain??throw new InvalidDataException("Missing original source terrain.");
        var specs=assets.SourceBridgeSpecifications??throw new InvalidDataException("Missing loaded source BridgeSpecs.");
        var bridgeInputs=NativeCompletionBindings93.BridgeInputs(assets,specs);
        var projection=new NativeSourceProjection(source,terrain,bridgeInputs,loadedSectors);
        var bridges=source.Links.Values.ToDictionary(l=>l.Id,l=>new NativeBridgePortOwner(
            l.Kind=="rBkt"?bridgeInputs[l.Id].Height:null,
            source.CompositeParents.TryGetValue(l.Id,out uint parent)?bridgeInputs[parent].Height:null));
        return new(source,new(resources,bridges,branches,preferred,projection.Projection));
    }

    public sbyte CycleBranch(uint knot)=>Catalog.CycleBranch(knot);

    /// <summary>Original 0x603220 events on the caller's exact ordered set.
    /// Branch/resource changes alone do not select or invalidate that set.</summary>
    public IReadOnlyList<bool> Invalidate(IReadOnlyList<uint> handles,Func<uint,IEnumerable<NativeCurveObserver>> observers)
    {
        ArgumentNullException.ThrowIfNull(observers);
        if(handles.Any(h=>!Source.Links.ContainsKey(h)))throw new InvalidDataException("Foreign source invalidation handle.");
        var results=new List<bool>(handles.Count);
        foreach(uint handle in handles)results.Add(Catalog.Invalidate(handle,observers(handle)));
        return results;
    }

    public NativeAuthoredRouteBinding(AuthoredRouteData source,NativeAuthoredRouteServices services)
        : this(source,services,null,null) { }

    private NativeAuthoredRouteBinding(AuthoredRouteData source,NativeAuthoredRouteServices services,
        NativeRouteResourceOwner? resources,NativeRouteSectorOwner? sectors)
    {
        ArgumentNullException.ThrowIfNull(source);ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Projection);
        static bool Keys<T>(IReadOnlyDictionary<uint,T> supplied,IEnumerable<uint> expected)
            =>supplied.Keys.ToHashSet().SetEquals(expected);
        if(!Keys(services.Owners,source.Links.Keys)||!Keys(services.Bridges,source.Links.Keys)||
            !Keys(services.Branches,source.Knots.Keys)||services.PreferredHandles.Any(h=>!source.Links.ContainsKey(h)))
            throw new InvalidDataException("Incomplete or cross-route authored initialization services.");
        var links=source.Links.ToDictionary(p=>p.Key,p=>
        {
            var owner=services.Owners[p.Key];
            if(owner.Flags!=p.Value.Flags||owner.HasComposite!=source.CompositeParents.ContainsKey(p.Key))
                throw new InvalidDataException("Authored flags/composite ownership disagree with loaded services.");
            return new NativePortLink(p.Key,p.Value.Start,p.Value.End,owner);
        });
        var knots=source.Knots.ToDictionary(p=>p.Key,p=>p.Value with {SelectedBranch=services.Branches[p.Key]});
        // Snapshot mutable service dictionaries; changing a caller's dictionary
        // does not silently publish a generation or alter the graph.
        Catalog=new(links,knots,services.Bridges.ToDictionary(p=>p.Key,p=>p.Value),services.PreferredHandles.ToHashSet(),resources);
        if (source.HighlandCurves98 is { } highland) Catalog.BindHighlandCurves98(highland);
        Route=new(links,Catalog,services.Projection);Source=source;
        Route.EnableContinuationMemo98();
        Resources=resources;Sectors=sectors;
    }

    public NativeSourceVehicleGeometry CreateGeometry(IReadOnlyList<NativeSourceVehicleGeometry.Vehicle> vehicles,
        IReadOnlySet<string>? detachedSources=null)
    {
        foreach(var vehicle in vehicles)
            if(!(detachedSources?.Contains(vehicle.Motion.Id)==true&&vehicle.Coordinate.Edge==-1&&
                  BitConverter.SingleToUInt32Bits(vehicle.Coordinate.Distance)==0&&!vehicle.Coordinate.Flipped)&&
                (vehicle.Coordinate.Edge<0||!Source.Links.ContainsKey((uint)vehicle.Coordinate.Edge)||
                !float.IsFinite(vehicle.Coordinate.Distance)||vehicle.Coordinate.Distance<0))
                throw new InvalidDataException("Invalid source vehicle coordinate domain.");
        return new(vehicles,Route,Route.SamplePoint);
    }
}
