namespace TrainzLab.Engine;

/// <summary>Build the native track-object registry from AUTHORED authority.
///
/// This is the distinction the handoff draws and the reason GameplayNativeQueries cannot
/// serve: that path keys registry nodes off the FITTED TrackNetwork's drivable edges and
/// derives entry coordinates from FITTED poses via the route's FromPose. Both are
/// application-domain artefacts. Here the nodes are the authored route's own links, keyed
/// by the link id, and each entry uses its vehicle's CURRENT authored coordinate.
/// The original seed validates durable identity; it must not overwrite current
/// movement. This registry describes the source route rather than a tessellation.
///
/// The route passed to the registry is NativeAuthoredRouteBinding.Route, the native
/// handle/arc domain, not a network-backed implementation.
///
/// A member with no authored coordinate is REFUSED rather than given a fitted one: the
/// whole point of this registry is that it does not silently fall back to the fitted
/// domain, and a fallback here would be invisible downstream.</summary>
public static class NativeSourceRegistryFactory
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<NativeTrackObjectRegistry,RegistrationServices> RegistrationOwners=new();
    /// <summary>Actual context/phase/listener owners for source registration.
    /// These receivers are mandatory; constructing entry metadata alone does
    /// not put an object into the intrusive registry queried by the iterator.</summary>
    public sealed class RegistrationServices
    {
        public required Func<int,bool> HasContext { get; init; }
        public required Action<string,string> Phase { get; init; }
        public required Action<int,bool> Context { get; init; }
        public required Action<string> Notify { get; init; }
    }

    public static NativeTrackObjectRegistry Build(NativeAuthoredRouteBinding route,
        IReadOnlyList<TrainVehicle> members,RegistrationServices registration,
        IReadOnlyList<NativeAuthoredPlacement>? trackObjects=null,
        Func<TrainVehicle,bool>? validateAdditionalIdentity=null,
        Func<TrainVehicle,bool>? admitDetached=null)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(registration);
        var nodes=new Dictionary<int,NativeTrackObjectRegistry.Node>();
        foreach(var link in route.Source.Links.Values)
        {
            if(link.Id>int.MaxValue)
                throw new InvalidDataException("Authored link identity does not fit the registry node key.");
            nodes[(int)link.Id]=new(){HasContext=registration.HasContext((int)link.Id)};
        }
        var entries=new Dictionary<string,NativeTrackObjectRegistry.Entry>();
        foreach(var car in members)
        {
            var coordinate=car?.SourceGeometry?.Coordinate
                ??throw new InvalidDataException(
                    "Native registry requires authored source coordinates; a fitted pose is not authored authority.");
            bool detached=coordinate.Edge==-1&&BitConverter.SingleToUInt32Bits(coordinate.Distance)==0&&
                !coordinate.Flipped&&admitDetached?.Invoke(car!)==true;
            if(!detached&&!nodes.ContainsKey(coordinate.Edge))
                throw new InvalidDataException(
                    "Authored vehicle coordinate references a link outside the authored route.");
            if(!float.IsFinite(coordinate.Distance))
                throw new InvalidDataException("Authored registry coordinate distance is not finite.");
            if(car!.AuthoredSeed is {} seed)route.Source.ValidateSeed(seed);
            else if(validateAdditionalIdentity?.Invoke(car)!=true)
                throw new InvalidDataException("Native registry requires a durable source seed or validated original-template identity.");
            if(!entries.TryAdd(car.SourceKey,new(){Coordinate=coordinate,HasRegistry=!detached&&car.SourceGeometry!.Motion.MotionBlockerWord<1}))
                throw new InvalidDataException("Duplicate authored registry vehicle identity.");
        }
        // Authored route objects are registry entries too: the same authored link/distance
        // the object owns, in the same node table the iterator walks. This is what makes the
        // manager main scanner walk signals/speedboards/tracksides and not only vehicles.
        var authored=new List<NativeAuthoredPlacement>();
        if(trackObjects is not null)
            foreach(var trackObject in trackObjects)
            {
                if(string.IsNullOrEmpty(trackObject.Id))
                    throw new InvalidDataException("An authored registry object has no id.");
                int edge=trackObject.Coordinate.Edge;
                if(!nodes.ContainsKey(edge))
                    throw new InvalidDataException(
                        "Authored registry object '"+trackObject.Id+"' references link "+edge+
                        " outside the authored route.");
                if(!float.IsFinite(trackObject.Coordinate.Distance)||trackObject.Coordinate.Distance<0f)
                    throw new InvalidDataException(
                        "Authored registry object '"+trackObject.Id+"' has an invalid distance.");
                if(!entries.TryAdd(trackObject.Id,new(){Coordinate=trackObject.Coordinate,HasRegistry=true}))
                    throw new InvalidDataException(
                        "Duplicate authored registry object id '"+trackObject.Id+"'.");
                authored.Add(trackObject);
            }
        var registry=new NativeTrackObjectRegistry(route.Route,nodes,entries);
        RegistrationOwners.Add(registry,registration);
        // Validate the full population above before publishing registrations.
        // Publish owns Registered/Owner and intrusive links, plus the actual
        // context and listener requests; no success-only defaults are supplied.
        foreach(var member in members)
            registry.Publish(member.SourceKey,false,phase=>registration.Phase(member.SourceKey,phase),
                registration.Context,registration.Notify);
        foreach(var trackObject in authored)
            registry.Publish(trackObject.Id,false,phase=>registration.Phase(trackObject.Id,phase),
                registration.Context,registration.Notify);
        return registry;
    }

    internal static NativeQuickDriveAdmissionStep PrepareQuickDriveAppend(NativeTrackObjectRegistry registry,
        IReadOnlyDictionary<string,NativeTrackCoordinate> additional)
    {
        if(!RegistrationOwners.TryGetValue(registry,out var services)||registry.Entries is not IDictionary<string,NativeTrackObjectRegistry.Entry> entries||
            additional.Any(p=>entries.ContainsKey(p.Key)||!registry.Nodes.ContainsKey(p.Value.Edge)||!float.IsFinite(p.Value.Distance)))
            throw new InvalidDataException("New registry entries require their actual mutable source-registration owners.");
        var oldEntries=entries.Values.Select(e=>(Entry:e,e.Coordinate,e.HasRegistry,e.Next,e.Previous,e.Owner,e.Registered)).ToArray();
        var oldNodes=registry.Nodes.Values.Select(n=>(Node:n,n.First,n.Last)).ToArray();
        var rows=additional.ToDictionary(p=>p.Key,p=>new NativeTrackObjectRegistry.Entry{Coordinate=p.Value,HasRegistry=true},StringComparer.Ordinal);
        return new(()=>
        {
            foreach(var row in rows)entries.Add(row.Key,row.Value);
            foreach(var row in rows)
                registry.Publish(row.Key,false,phase=>services.Phase(row.Key,phase),services.Context,services.Notify);
        },()=>
        {
            foreach(var row in rows)entries.Remove(row.Key);
            foreach(var saved in oldEntries)
            {
                saved.Entry.Coordinate=saved.Coordinate;saved.Entry.HasRegistry=saved.HasRegistry;
                saved.Entry.Next=saved.Next;saved.Entry.Previous=saved.Previous;
                saved.Entry.Owner=saved.Owner;saved.Entry.Registered=saved.Registered;
            }
            foreach(var saved in oldNodes){saved.Node.First=saved.First;saved.Node.Last=saved.Last;}
        });
    }

    internal static void RetireVehicle(NativeTrackObjectRegistry registry,string identity)
    {
        if(!registry.Entries.TryGetValue(identity,out var entry)||!entry.HasRegistry)return;
        if(!RegistrationOwners.TryGetValue(registry,out var services))
            throw new InvalidDataException("Vehicle retirement lost its source registry listener/context owners.");
        entry.HasRegistry=false;
        registry.Publish(identity,false,phase=>services.Phase(identity,phase),services.Context,services.Notify);
    }

    internal static RegistrationServices RegistrationOwner(NativeTrackObjectRegistry registry)
        =>RegistrationOwners.TryGetValue(registry,out var owner)?owner:
            throw new InvalidDataException("Source registry has no retained registration context/listener owner.");

    /// <summary>Retain only immutable iterator metadata for a production consumer.
    /// The composition publishes a new roster array on QuickDrive append/rollback;
    /// registry replacement and authored-object replacement also invalidate it.
    /// Coordinates, intrusive links, selected branches and listener effects are
    /// always read through the live registry/route. Every scan still owns a fresh
    /// NativeTrackObjectIterator.State; no query result is cached.</summary>
    public static Func<NativeTrackObjectIterator> RetainIterator(
        NativeAuthoredRouteBinding route,Func<NativeTrackObjectRegistry> registry,
        Func<IReadOnlyList<TrainVehicle>> members,
        Func<IReadOnlyList<NativeAuthoredPlacement>> trackObjects,
        Func<NativeTrackObjectRegistry,NativeSignalQueryMetadata83?>? boundaryMetadata=null)
    {
        NativeTrackObjectRegistry? retainedRegistry=null;
        IReadOnlyList<TrainVehicle>? retainedMembers=null;
        IReadOnlyList<NativeAuthoredPlacement>? retainedObjects=null;
        int memberCount=-1,objectCount=-1;
        NativeTrackObjectIterator? retained=null;
        return () =>
        {
            var currentRegistry=registry();var currentMembers=members();var currentObjects=trackObjects();
            if(retained is null||!ReferenceEquals(retainedRegistry,currentRegistry)||
                !ReferenceEquals(retainedMembers,currentMembers)||!ReferenceEquals(retainedObjects,currentObjects)||
                memberCount!=currentMembers.Count||objectCount!=currentObjects.Count)
            {
                var metadata=boundaryMetadata?.Invoke(currentRegistry);
                var next=BuildIterator(route,currentRegistry,currentMembers,currentObjects,
                    sourceBoundaries:metadata?.Queue,boundaryClassifications:metadata?.Words,sourceMetadata:metadata);
                retainedRegistry=currentRegistry;retainedMembers=currentMembers;retainedObjects=currentObjects;
                memberCount=currentMembers.Count;objectCount=currentObjects.Count;retained=next;
            }
            return retained;
        };
    }

    /// <summary>Build the authored track-object iterator over an authored registry.
    ///
    /// Classifications carry the vehicle bit for vehicles and each authored object's own
    /// recovered word (signal 0x1805, rail end 0x9805, speedboard 0x2005). The iterator's own
    /// code maps bit 1 to Observe("vehicle", id) and returns candidates carrying it; every one
    /// of those words includes the returned bit from the capture, so the route objects are
    /// walked exactly like the original's registry entries. The 0x20000 seeking bit is not
    /// set for any of them, preserving the decoded double distance update.
    ///
    /// Existing manager callers retain their historical empty boundary adapter.
    /// A source query supplies the actual knot auxiliary +14 object and the
    /// JunctionBase listener's +4c primary object. This is distinct from the
    /// auxiliary member array used for cross-stretch facing; endpoint proximity
    /// is not an input to the native four-entry queue.</summary>
    public static NativeTrackObjectIterator BuildIterator(NativeAuthoredRouteBinding route,
        NativeTrackObjectRegistry registry,IReadOnlyList<TrainVehicle> members,
        IReadOnlyList<NativeAuthoredPlacement>? trackObjects=null,
        Func<int,string?>? contextOwner=null,Action<string,string>? observe=null,
        IReadOnlyDictionary<uint,NativeTrackObjectIterator.Boundary>? sourceBoundaries=null,
        IReadOnlyDictionary<string,ulong>? boundaryClassifications=null,
        NativeSignalQueryMetadata83? sourceMetadata=null)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(members);
        var classifications=new Dictionary<string,ulong>();
        foreach(var car in members)classifications[car.SourceKey]=1UL;
        if(trackObjects is not null)
            foreach(var trackObject in trackObjects)
            {
                if(classifications.ContainsKey(trackObject.Id))
                    throw new InvalidDataException(
                        "Authored track object '"+trackObject.Id+"' collides with a vehicle key.");
                classifications[trackObject.Id]=trackObject.Classification;
            }
        if(boundaryClassifications is not null)
            foreach(var row in boundaryClassifications)
                if(!classifications.TryAdd(row.Key,row.Value))
                    throw new InvalidDataException("Source boundary owner collides with a registry object.");
        var nodes=sourceMetadata?.NodesFor(route,registry,sourceBoundaries,boundaryClassifications);
        if(nodes is null)
        {
            var built=new Dictionary<int,NativeTrackObjectIterator.Node>();
            foreach(var link in route.Source.Links.Values)
                built[(int)link.Id]=new(link.Start,link.End,"link:"+link.Id);
            nodes=built;
        }
        var boundaries=sourceBoundaries??new Dictionary<uint,NativeTrackObjectIterator.Boundary>();
        return new(route.Route,registry.Lookup,classifications,nodes,boundaries)
            {ContextOwner=contextOwner,Observe=observe};
    }
}
