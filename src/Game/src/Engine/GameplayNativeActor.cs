using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Renderer adapter for recovered actor publication and mesh
/// activation. Scene owns actual shared GPU meshes; no native pointer, fake
/// acquisition ticket or original asynchronous lifetime is manufactured.</summary>
public sealed class GameplayNativeActor
{
    public NativeActorPublicationState State { get; } = new(){Frame=new(),Orientation=Quaternion.Identity};
    public NativeMeshAdmissionState Admission { get; }
    private readonly Action<int,bool> _visibility;
    public int Published { get; private set; }
    public int SpecificationPolicy { get; private set; }
    public GameplayNativeActor(int parts,Action<int,bool> visibility)
    {
        _visibility=visibility;
        var mesh=new NativeMeshActivationState();
        for(int i=0;i<parts;i++)
        {
            mesh.Entries.Add(new(){Flags=8,SpecTag=-1});
            var frame=new NativeActorFrameState();State.Frame.Children.Add(frame);
            State.Frame.HierarchyChildren.Add(frame);
        }
        Admission=new(){Mesh=mesh,HasSpecification=parts>0};
    }
    public void SetVisible(bool visible)
    {
        if(visible)
            NativeMeshAdmission.Request(Admission,()=>NativeMeshActivation.Enable(Admission.Mesh,
                policy=>SpecificationPolicy=policy,index=>_visibility(index,true)));
        else
        {
            // A scene hide is an explicit application owner request, not a
            // reconstructed native countdown/portal acquisition transition.
            Admission.RequestMask=0;
            NativeMeshActivation.Disable(Admission.Mesh,policy=>SpecificationPolicy=policy,
                (index,_,_)=>_visibility(index,false));
        }
    }
    public Matrix4 Publish(VehicleTrackGeometry.Frame body,Action<Matrix4> refreshAttachments)
    {
        if(body.NativeOrientation is not {} orientation)
        {refreshAttachments(body.Model);return body.Model;}
        Matrix4 model=NativeActorPublication.Publish(State,
            NativeVehicleRenderPlacement.ToNative(body.Position),orientation,
            (Owner:this,Refresh:refreshAttachments),static (actor,context)=>
        {
            Matrix4 currentModel=NativeVehicleRenderPlacement.Rotation(actor.Orientation)*
                Matrix4.CreateTranslation(NativeVehicleRenderPlacement.ToRender(actor.LocalPosition));
            // Same ticket/flag/selector/eligibility/distance checks; exact one
            // attachment update, now carried by value rather than closures.
            NativeActorResourceRefresh.Refresh(context.Owner.Admission.Resources,1,255,0,_=>true,
                _=>throw new InvalidOperationException("Unexpected unmanaged scene ticket"),
                _=>throw new InvalidOperationException("Unexpected unmanaged scene acquisition"),
                (Model:currentModel,Refresh:context.Refresh),static attachment=>attachment.Refresh(attachment.Model));
            return currentModel;
        });
        Published++;return model;
    }
    public void Retire()
    {
        SetVisible(false);
        NativeMeshAdmission.ClearPending(Admission,
            _=>throw new InvalidOperationException("Unexpected unmanaged scene ticket"),()=>SetVisible(false));
    }
}
