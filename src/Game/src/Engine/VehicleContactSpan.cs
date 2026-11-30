using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>TrainCar 0x540e30 caches the normalized span of its two contacts;
/// 0x51e578 supplies the vertical component to the physics controller.
/// TrainCarSpec 0x5cba98/0x5cbb24 selects a.bog0/a.bog1, not mesh extremes.</summary>
public static class VehicleContactSpan
{
    /// <summary>Body fitting needs only the longitudinal contact. Actual parts
    /// retain live offset reads; an original attachment is a value snapshot,
    /// just like the previous temporary ConsistPartData carrying that offset.</summary>
    public readonly struct BodyContact
    {
        private readonly ConsistPartData? part;
        private readonly float originalZ;
        internal BodyContact(ConsistPartData part){this.part=part;originalZ=0;}
        internal BodyContact(Vector3 point){part=null;originalZ=point.Z;}
        public float Z=>part is {} owner?owner.Offset.Z:originalZ;
    }

    public static (BodyContact? Front,BodyContact? Rear) SelectBodyContacts(
        IReadOnlyList<ConsistPartData> parts)
    {
        ConsistPartData? a=null,b=null;
        for(int i93=0;i93<parts.Count;i93++)
        {
            var p=parts[i93];
            if(!p.IsBogey)continue;
            if(a is null&&p.Name.StartsWith("bogey0_",StringComparison.OrdinalIgnoreCase))a=p;
            if(b is null&&p.Name.StartsWith("bogey1_",StringComparison.OrdinalIgnoreCase))b=p;
        }
        for(int i93=0;i93<parts.Count;i93++)
        {
            var p=parts[i93];
            if(p.IsBogey||p.OriginalContact0 is not Vector3 front||
                p.OriginalContact1 is not Vector3 rear)continue;
            BodyContact first=a is null?new(front):new(a),last=b is null?new(rear):new(b);
            return first.Z>=last.Z?(first,last):(last,first);
        }
        if(a is not null&&b is not null)
            return a.Offset.Z>=b.Offset.Z?(new(a),new(b)):(new(b),new(a));
        a=null;b=null;
        for(int i93=0;i93<parts.Count;i93++)
        {
            var p=parts[i93];
            if(!p.IsBogey)continue;
            if(a is null||p.Offset.Z>a.Offset.Z)a=p;
            if(b is null||p.Offset.Z<b.Offset.Z)b=p;
        }
        return(a is null?null:new BodyContact(a),b is null?null:new BodyContact(b));
    }

    public static (ConsistPartData? Front,ConsistPartData? Rear) Select(
        IReadOnlyList<ConsistPartData> parts)
    {
        ConsistPartData? a=null,b=null;
        foreach(var p in parts)
        {
            if(!p.IsBogey)continue;
            if(a is null && p.Name.StartsWith("bogey0_",StringComparison.OrdinalIgnoreCase))a=p;
            if(b is null && p.Name.StartsWith("bogey1_",StringComparison.OrdinalIgnoreCase))b=p;
        }
        foreach(var p in parts)
        {
            if(p.IsBogey || p.OriginalContact0 is not Vector3 front ||
                p.OriginalContact1 is not Vector3 rear)continue;
            // Contacts exist independently of whether a bogie mesh is present.
            a??=new(){Name="original-contact0",IsBogey=true,Offset=front};
            b??=new(){Name="original-contact1",IsBogey=true,Offset=rear};
            return a.Offset.Z>=b.Offset.Z?(a,b):(b,a);
        }
        if(a is not null && b is not null)
            return a.Offset.Z>=b.Offset.Z?(a,b):(b,a);
        // Legacy/synthetic parts have no attachment ordinal. Preserve their
        // existing extent fit; do not silently pick a single duplicated mesh.
        a=null;b=null;
        foreach(var p in parts)
        {
            if(!p.IsBogey)continue;
            if(a is null || p.Offset.Z>a.Offset.Z)a=p;
            if(b is null || p.Offset.Z<b.Offset.Z)b=p;
        }
        return (a,b);
    }

    public static float NormalizeVertical(Vector3 span)
    {
        // Preserve original float sum order in Trainz axes (x, -GL z, GL y).
        float lengthSquared=span.Z*span.Z+span.X*span.X+span.Y*span.Y;
        if(lengthSquared==0)return 0;
        float length=MathF.Sqrt(lengthSquared);
        return span.Y/(lengthSquared*(1f/length));
    }

    public static float Sample(TrackNetwork network,TrainVehicle vehicle)
    {
        if(vehicle.ContactFrontZ is not float front || vehicle.ContactRearZ is not float rear || front-rear<.1f)
            return network.DirectionAt(vehicle.Pose).Y;
        float noseSign=vehicle.Reversed?1:-1;
        var a=network.Advance(vehicle.Pose,noseSign*front);
        var b=network.Advance(vehicle.Pose,noseSign*rear);
        // Return the gradient in the +spine frame. Vehicle facing and travel
        // direction are separate; Integrate applies travel sign exactly once.
        return NormalizeVertical(network.PositionAt(a)-network.PositionAt(b))*noseSign;
    }
}
