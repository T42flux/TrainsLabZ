using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private CabControlRuntime? _cabPointerOwner;
    private CabControlRuntime.Control? _cabPointerControl;
    private CabControlRuntime.Control? _cabHoverControl;
    private Vector2 _cabPointerPosition;
    private readonly CabTouchDrag91 _cabTouchDrag91=new();
    public string CabPointerControl=>_cabPointerControl?.Name??"";
    public int CabPointerNotifications {get;private set;}

    // The port adapter picks the actual placed source triangles, including
    // authored invisible collision proxies. It forwards vertical pixel deltas
    // to the original1f71f8 operator; original compiled UserSetControl owns the
    // setting. Touch axis/padding is an explicit port usability policy, not a
    // claim of original native picking fidelity. Rendering is unchanged.
    private bool HandleCabControlPointer(Vector2 point,UiControl? uiHit,bool pressed,bool down,bool accessSurface=false,CabControlRuntime.Control? accessControl=null)
    {
        var owner=_scene?.CurrentCabView?.Controls;
        bool active=(_shellState is ShellStateKind.Driver or ShellStateKind.Paused)&&
            InteriorCameraActive&&owner is not null&&CurrentCabPointerOwner89(owner)&&
            (accessSurface?CabAccessOwnerAuthorized89(owner!):!DriverUiOwnsInput)&&_gslHost is {Available:true};
        if(_cabPointerControl is {} held)
        {
            _shellClickConsumed=true;
            if(!active||!ReferenceEquals(owner,_cabPointerOwner)||!held.Visible||held.Locked||!held.PointerInteractive||
                _cabAccessCapture89!=accessSurface||(accessSurface&&!CabAccessControlAuthorized89(owner!,held)))
            {ReleaseCabControlPointer89();return true;}
            if(!down){ReleaseCabControlPointer89(clearHover:false);return true;}
            Vector2 delta=(point-_cabPointerPosition)*(_ui?.Scale??1f);_cabPointerPosition=point;
            try
            {
                if(held.ApplyPointerDelta(_cabTouchDrag91.Consume(delta,_pointerRouter.IsTouch)))
                {
                    if(!ReferenceEquals(_cabPointerControl,held)||!CurrentCabPointerOwner89(owner!)||
                        !ReferenceEquals(owner,_scene?.CurrentCabView?.Controls)||
                        (accessSurface&&!CabAccessControlAuthorized89(owner!,held)))
                    {ReleaseCabControlPointer89();return true;}
                    var power92=ReadCabPower92(owner!.Vehicle);
                    _gslHost!.OriginalCabUserControl(owner.Vehicle.SourceKey,held.Name,held.Target);
                    FollowPhysicalCabInput92(owner.Vehicle,power92);
                    CabPointerNotifications++;
                }
            }
            catch(Exception error)when(error is InvalidDataException or IOException or InvalidOperationException or TimeoutException)
            {CabPointerFailure89(error);ReleaseCabControlPointer89();}
            return true;
        }
        // Restored source stores can retain a pressed flag, but a cold PC
        // process has no captured physical pointer. Reconcile it on release.
        if(active&&!down&&owner is not null)foreach(var stale in owner.Controls.Values)stale.Pressed=false;
        CabControlRuntime.Control? hovered=null;
        try
        {
            if(active&&accessSurface)hovered=accessControl;
            else if(active&&uiHit is null)TryPickCabControl(point*(_ui?.Scale??1f),owner!,out hovered);
            if(!ReferenceEquals(hovered,_cabHoverControl))
            {_cabHoverControl?.SetHovered(false);_cabHoverControl=hovered;hovered?.SetHovered(true);}
        }
        catch(Exception error)when(error is InvalidDataException or IOException or InvalidOperationException or TimeoutException)
        {
            CabPointerFailure89(error);ReleaseCabControlPointer89();
            if(active&&pressed&&uiHit is null){_shellClickConsumed=true;_junctionTap.Cancel();}
            return active&&uiHit is null;
        }
        if(!active||!pressed||(!accessSurface&&uiHit is not null))return false;
        _shellClickConsumed=true;_junctionTap.Cancel();
        if(hovered is {} control)
        {
            if(accessSurface&&!CabAccessControlAuthorized89(owner!,control)){ReleaseCabControlPointer89();return true;}
            _cabAccessCapture89=accessSurface;_cabPointerOwner=owner;_cabPointerControl=control;_cabPointerPosition=point;_cabTouchDrag91.Begin();
            try
            {
                control.BeginPointer();
                if(accessSurface&&(!ReferenceEquals(_cabPointerControl,control)||!CabAccessControlAuthorized89(owner!,control)))ReleaseCabControlPointer89();
                else if(!down)ReleaseCabControlPointer89(clearHover:false);
            }
            catch(Exception error)when(error is InvalidDataException or IOException or InvalidOperationException or TimeoutException)
            {CabPointerFailure89(error);ReleaseCabControlPointer89();}
        }
        // A cab-panel tap cannot select an exterior train through the cockpit.
        return true;
    }

    private bool TryPickCabControl(Vector2 pixel,CabControlRuntime owner,out CabControlRuntime.Control? selected)
    {
        if(TryPickCabControlExact91(pixel,owner,out selected))return true;
        if(!_pointerRouter.IsTouch||!_pointerRouter.Pressed||!CurrentCabPointerOwner89(owner))return false;
        // Primary touch Down only: a small nearby ray bundle hits the SAME real
        // authored triangles/proxies. No expanded geometry or decorative target.
        // Both touch preflight and UI capture use this function, preventing a
        // near-hit cab press from first becoming a camera gesture.
        float radius=CabTouchDrag91.HitRadius(ClientSize.Y);
        foreach(float ring in new[]{radius/3f,radius*2f/3f,radius})
        for(int index=0;index<8;index++)
        {
            float angle=index*(MathF.PI/4f);Vector2 sample=pixel+new Vector2(MathF.Cos(angle),MathF.Sin(angle))*ring;
            if(sample.X<0||sample.Y<0||sample.X>=ClientSize.X||sample.Y>=ClientSize.Y)continue;
            if(TryPickCabControlExact91(sample,owner,out selected))return true;
        }
        selected=null;return false;
    }
    private bool TryPickCabControlExact91(Vector2 pixel,CabControlRuntime owner,out CabControlRuntime.Control? selected)
    {
        selected=null;
        if(_camera is null||_scene?.CabFor(owner.Source.Kuid) is not {Visible:true} cab)return false;
        if(DesktopCabInteraction16.Enabled&&(!CurrentCabPointerOwner89(owner)||!ReferenceEquals(_scene?.CurrentCabView?.Controls,owner)))return false;
        float width=Math.Max(1,ClientSize.X),height=Math.Max(1,ClientSize.Y);
        float tan=MathF.Tan(MathHelper.DegreesToRadians(_camera.EffectiveFovDegrees)*.5f);
        Vector3 right=Vector3.Normalize(Vector3.Cross(_camera.Forward,_camera.Up));
        Vector3 up=Vector3.Normalize(Vector3.Cross(right,_camera.Forward));
        Vector3 ray=Vector3.Normalize(_camera.Forward+right*((pixel.X/width*2-1)*tan*width/height)+up*((1-pixel.Y/height*2)*tan));
        float nearest=float.PositiveInfinity;
        foreach(var part in cab.Parts)
        {
            CabControlRuntime.Control? control=null;
            if(part.ControlName is {} name)owner.Controls.TryGetValue(name,out control);
            if(!part.Visible||control is {Visible:false}||control is {TestsCollisions:false})continue;
            bool proxy=control?.CollisionParent is not null;
            var target=proxy&&owner.Controls.TryGetValue(control!.CollisionParent!,out var parent)?parent:control;
            if(DesktopCabInteraction16.Enabled)
            {target=DesktopCabInteraction16.EligibleTarget(control,owner.Controls);if(target is null)continue;}
            if(part.Opacity<=0&&!proxy)continue;
            var inverse=part.Model.Inverted();
            Vector3 origin=Vector4.TransformRow(new(_camera.Position,1),inverse).Xyz;
            Vector3 direction=Vector4.TransformRow(new(ray,0),inverse).Xyz;
            if(!RayVehicleBox(origin,direction,part.LocalMin,part.LocalMax,out float box)||box>nearest)continue;
            var mesh=part.SourceGeometry;
            Vector3 Vertex(uint index)
            {
                int at=checked((int)index*MeshData.VertexStrideFloats);
                return new(mesh.Vertices[at],mesh.Vertices[at+1],mesh.Vertices[at+2]);
            }
            for(int index=0;index+2<mesh.Indices.Length;index+=3)
            {
                Vector3 a=Vertex(mesh.Indices[index]),b=Vertex(mesh.Indices[index+1]),c=Vertex(mesh.Indices[index+2]);
                if(!CabPointerTriangle(origin,direction,a,b,c,out float distance)||distance>=nearest)continue;
                nearest=distance;
                selected=target is {PointerInteractive:true,Locked:false,Visible:true}?target:null;
            }
        }
        cab.CollisionProxies89.Pick(_camera.Position,ray,owner.Controls,ref nearest,ref selected,RayVehicleBox,CabPointerTriangle);
        return selected is not null;
    }
    private static bool CabPointerTriangle(Vector3 origin,Vector3 ray,Vector3 a,Vector3 b,Vector3 c,out float distance)
    {
        distance=0;var e1=b-a;var e2=c-a;var p=Vector3.Cross(ray,e2);float determinant=Vector3.Dot(e1,p);
        if(MathF.Abs(determinant)<1e-9f)return false;
        float inverse=1/determinant;var t=origin-a;float u=Vector3.Dot(t,p)*inverse;
        if(u<0||u>1)return false;
        var q=Vector3.Cross(t,e1);float v=Vector3.Dot(ray,q)*inverse;
        if(v<0||u+v>1)return false;
        distance=Vector3.Dot(e2,q)*inverse;return distance>=0;
    }
}
