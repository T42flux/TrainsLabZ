using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    public sealed record CabView(CabHost Host,string InteriorKuid,Matrix4 Model,Vector3 BodyForward)
    {
        public CabControlRuntime? Controls {get;init;}
        public NativeCabAnimationOwner83? Animations83 {get;init;}
    }
    public CabView? CurrentCabView {get;set;}
    public bool InternalCameraRequested {get;set;}
    public string InternalCameraRefusal {get;set;}="";
    public bool RequestedCabHasNoInterior {get;set;}

    /// <summary>Read the actual displayed body, excluding each mesh's own local
    /// transform. This also works after dynamic admission and split membership.</summary>
    public bool TryVehicleBodyFrame(int consistIndex,int vehicleIndex,out VehicleTrackGeometry.Frame frame)
        =>TryVehicleBodyFrame(consistIndex,vehicleIndex,out frame,out _,false);
    /// <summary>Return the source mesh id of the SAME visible body draw used
    /// for this frame. It is not the current manager index or a guessed LOD.</summary>
    public bool TryVehicleBodyFrame(int consistIndex,int vehicleIndex,out VehicleTrackGeometry.Frame frame,out int bodyMeshId)
        =>TryVehicleBodyFrame(consistIndex,vehicleIndex,out frame,out bodyMeshId,true);
    private bool TryVehicleBodyFrame(int consistIndex,int vehicleIndex,out VehicleTrackGeometry.Frame frame,out int bodyMeshId,bool includeBodySource)
    {
        frame=default;bodyMeshId=-1;
        if((uint)consistIndex>=(uint)Consists.Count)return false;
        var group=Consists[consistIndex];
        if(group.Hidden||(uint)vehicleIndex>=(uint)group.VehiclePartStarts.Length)return false;
        int start=group.VehiclePartStarts[vehicleIndex],count=group.VehiclePartCounts[vehicleIndex];
        var draw=group.Parts.Skip(start).Take(count).FirstOrDefault(p=>!p.IsBogey&&!p.Hidden);
        if(draw is null)return false;
        if(includeBodySource)
        {
            int ordinal=group.Parts.IndexOf(draw)-start;
            bodyMeshId=ConsistSource(consistIndex).Vehicles[vehicleIndex].Parts[ordinal].MeshId;
        }
        Matrix4 model=(draw.BoneMatrix*draw.LocalModel).Inverted()*draw.Model;
        Quaternion native;
        if(_nativeActors.TryGetValue((consistIndex,vehicleIndex),out var actor)&&actor.Published>0)
            native=actor.State.Orientation;
        else
        {
            var q=model.ExtractRotation();native=new(q.X,-q.Z,q.Y,q.W);
        }
        frame=new(model.Row3.Xyz,NativeVehicleRenderPlacement.Rotation(native)){NativeOrientation=native};
        return float.IsFinite(frame.Position.X)&&float.IsFinite(frame.Position.Y)&&float.IsFinite(frame.Position.Z);
    }
}
