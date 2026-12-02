namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    public NativeTrackGraphContext? SourceTrackGraph {get;private set;}
    internal NativeTrackLineDefinition.Services SourceTrackDefinitionServices()
    {
        var route=AuthoredGeometry?.Route??throw new InvalidOperationException("Bind actual authored track geometry before its graph context.");
        return TrackDefinitionServices(route,TrackLineOwnerSpec);
    }
    internal static NativeTrackLineDefinition.Services TrackDefinitionServices(
        NativeAuthoredRouteBinding route,Func<uint,(int OwnerId,int SpecIndex,string SpecName)?> owner)
        =>new()
        {
            Stretch=handle=>
            {
                if(!route.Source.Links.TryGetValue(handle,out var link))return null;
                var specification=owner(handle);
                return new NativeTrackLineDefinition.Stretch(handle,link.Start,link.End,
                    route.Catalog.Build(handle).TraversalLength,
                    specification is {} spec?unchecked((uint)spec.OwnerId):0,
                    specification is {} named?unchecked((uint)named.SpecIndex):0,specification is not null);
            },
            PortCount=knot=>route.Source.Knots.TryGetValue(knot,out var value)?value.Handles.Count(h=>h!=uint.MaxValue):0,
            Neighbour=(knot,handle)=>route.Catalog.Neighbour(knot,handle),
        };
    internal void InitializeNativeTrackGraphContext(bool fresh,NativeTrackGraphContext.State? restored,
        NativeJunctionGraphBinding? junctions=null) =>
        InitializeNativeTrackGraphWithSceneryProof98(fresh,restored,junctions,null);

    internal void InitializeNativeTrackGraphWithSceneryProof98(bool fresh,NativeTrackGraphContext.State? restored,
        NativeJunctionGraphBinding? junctions,ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        if(!fresh&&restored is null){SourceTrackGraph=null;_worldPermission.RequesterKeys=null;return;}
        var pool=IdentityPool??throw new InvalidOperationException("Source graph requires the actual world identity registry.");
        _worldPermission.RequesterKeys=restored is not null?
            restored.RequesterKeys is {} savedKeys?NativeWorldRequesterKeyOwner.Restore(savedKeys.Owner):null:
            fresh?new():null;
        var services=new NativeTrackGraphContext.Services
        {
            Definition=SourceTrackDefinitionServices(),AllocateIdentity=pool.Allocate,Junctions=junctions,
            RequesterKeys=_worldPermission.RequesterKeys,RequestKey=SourcePermitRequesterKey,
            //1a8ed0 uses the actual same local-client+4/+c, not a hardcoded ready value.
            ClientReady=()=>_worldPermission.Active==0||_worldPermission.Unrestricted!=0,
            // Receiver registration lifetime, distinct from1a8ed0 permission admission.
            OwnerReceiverLive=graph=>ReferenceEquals(SourceTrackGraph,graph),
            Post=(source,destination,major,minor)=>
            {
                var router=SourcePostedRouter??throw new InvalidOperationException("Source graph packet has no initialized global router.");
                if(!router.Post(source,destination,major,minor))throw new InvalidOperationException("Original source graph packet was not posted.");
            },
            // TrackGraphLine's actual base GameObject virtual+c/+10 bodies
            //2ebc7c/2ebc80 are each BX LR; these are source no-ops.
            Restricted=_=>{},Unrestricted=_=>{},
            ReleaseReference=_=>
            {
                //1a8fb8->14e470 exits before any write for actual local client+4==0.
                if(_worldPermission.Active!=0)throw new NotSupportedException("Remote track record reference release14e470 requires its replication owner.");
            },
        };
        SourceTrackGraph=restored is not null?
            NativeTrackGraphContext.RestoreWithSceneryProof98(services,restored,sceneryAppend):new(services);
    }
}
