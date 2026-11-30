using System.Collections.Frozen;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Completed support data, never a Lazy or a live network/provider.
/// Tangent is supplied by PreparedGeometry31; Position cannot query DirectionAt.</summary>
public sealed class PreparedSupport31
{
    private readonly float[] heads;
    private readonly FrozenDictionary<int,(uint Handle,uint Sector)> chunky;
    private readonly NativeSourceProjection? projection;
    private readonly object ownerIdentity;
    internal PreparedSupport31(object owner,float[] sourceHeads,
        IEnumerable<KeyValuePair<int,(uint Handle,uint Sector)>> sourceChunky,NativeSourceProjection? sourceProjection)
    {ownerIdentity=owner;heads=sourceHeads.ToArray();chunky=sourceChunky.ToFrozenDictionary();projection=sourceProjection;}
    public bool IsFor(PreparedGeometry31 geometry)=>ReferenceEquals(ownerIdentity,geometry.OwnerIdentity)&&heads.Length==geometry.EdgeCount;
    public Vector3 Position(Vector3 graphPosition,TrackPose pose,Vector3 direction)
    {
        float head=(uint)pose.Edge<(uint)heads.Length?heads[pose.Edge]:0;
        if(head<=0)return graphPosition;
        if(chunky.TryGetValue(pose.Edge,out var source))
        {
            uint sector=source.Sector;var local=new Vector3(graphPosition.X-(short)sector*720f,-graphPosition.Z-(short)(sector>>16)*720f,graphPosition.Y);
            float height=projection!.Projection.Project(source.Handle,ref sector,local).Z;
            return new(graphPosition.X,height+head,graphPosition.Z);
        }
        var side=Vector3.Cross(Vector3.UnitY,direction);if(side.LengthSquared<1e-10f)return graphPosition;
        side.Normalize();var up=Vector3.Cross(direction,side).Normalized();
        return graphPosition+Vector3.UnitY*SplineBuilder.TrackLift+up*head;
    }
}
