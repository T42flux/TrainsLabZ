using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Explicit render fixture only. A null value is the ordinary VM producer;
    // this never writes an aspect into the native signal/traffic policy.
    private IReadOnlyList<GslSignalState>? _lightingReviewStates;

    private void BuildLightingRepairReview(Action<string,Action?,Func<bool>?,int> stepRaw,
        Action<string> capture,Action<string,Func<bool>,Func<string>?> assertRaw,
        Action<int,string> waitFrames,Action<ShellStateKind,string,int> waitState)
    {
        void Step(string name,Action action)=>stepRaw(name,action,null,900);
        void Check(string name,Func<bool> pass,Func<string>? detail=null)=>assertRaw(name,pass,detail);
        Vector3[] front=Array.Empty<Vector3>();Vector3[] rear=Array.Empty<Vector3>();
        float headOn=0,headOff=0,beamHigh=0,beamLow=0;
        float nightOn=0,nightOff=0;Vector3 beamSurface=default;
        Vector3 ditch=default;float ditchOn=0,ditchOff=0;SignalLampDraw? ditchDraw=null;
        bool coupledDitchBlocked=false,qrIsolated=false;string qrIsolationReason="";
        int signal=-1;Vector3 red=default,green=default;
        SignalLampDraw[] visible=Array.Empty<SignalLampDraw>();
        IReadOnlyList<NativeSurfaceGpuResult> surfaceResults=Array.Empty<NativeSurfaceGpuResult>();
        Step("read actual production GPU vertex lighting against original ARM",()=>
            surfaceResults=Renderer.VerifyNativeSurfaceShader());
        Check("production GPU vertex shader matches all64 original packed-color vectors",()=>
            surfaceResults.Count==64&&surfaceResults.All(r=>r.Passed),
            ()=>System.Text.Json.JsonSerializer.Serialize(surfaceResults));
        Step("load isolated lighting route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        waitState(ShellStateKind.Driver,"lighting route",4800);
        Step("freeze world and frame real SAR930 attachments",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;
            PauseShell("lighting render acceptance");
            ClearLightingReviewPower();
            SelectActiveTrain(0);
            Train train=ActiveShellTrain()!;train.Headlight=true;train.Highbeam=true;
            BuildLampDraws();
            var lamps=_lampDraws.Where(l=>l.Headlight).ToArray();
            front=lamps.Select(l=>l.Center).ToArray();
            if(front.Length==0)throw new InvalidDataException("Starting SAR930 has no original headlight emitter");
            Vector3 center=front.Aggregate(Vector3.Zero,(a,b)=>a+b)/front.Length;
            Vector3 face=lamps[0].Facing!.Value;
            _driverCameraMode="Lighting render fixture";ResetFreeCameraState();
            _camera!.Position=center+face*8f;_camera.LookAt(center);
            _cameraService.Adopt(_camera);
        });
        waitFrames(4,"headlight draw");
        Check("frontmost locomotive uses its two real lamp attachments",()=>front.Length==2&&
            MathF.Abs((front[0]-front[1]).Length-.2224235f)<.002f,
            ()=>$"count {front.Length}, separation {(front.Length==2?(front[0]-front[1]).Length:0):F6} m; source SAR930 ATCH 0/1");
        Step("measure actual headlight pixel",()=>
        {
            headOn=LightingPixel(front[0]).Length;
            beamHigh=_lampDraws.Where(l=>l.Headlight).Select(l=>l.Intensity).First();
        });
        capture("sar930-original-attachment-headlights-on");
        Step("dim actual train highbeam",()=>ActiveShellTrain()!.Highbeam=false);
        waitFrames(3,"dim beam");
        Step("measure dim emitter",()=>beamLow=_lampDraws.Where(l=>l.Headlight).Select(l=>l.Intensity).First());
        Check("highbeam state changes rendered intensity separately from power",()=>
            ActiveShellTrain()!.Headlight&&beamHigh>beamLow&&beamLow>0);
        Check("dim headlight retains distinct native range and cone factors",()=>
            _lampDraws.Where(l=>l.Headlight&&l.SurfaceLight).All(l=>l.SurfaceRangeScale==.25f&&l.SurfaceConeScale==.5f));
        capture("sar930-original-attachment-headlights-dim");
        Step("switch headlights off",()=>ActiveShellTrain()!.Headlight=false);
        waitFrames(3,"headlight off");
        Step("measure unlit bulb pixel",()=>headOff=LightingPixel(front[0]).Length);
        Check("power removes coronas and surface light contribution",()=>
            !_lampDraws.Any(l=>l.Headlight)&&headOn>headOff+.03f,
            ()=>$"RGB-vector length on {headOn:F4}, off {headOff:F4}");
        capture("sar930-original-attachment-headlights-off");
        Step("frame night ground under the original headlight emitters",()=>
        {
            Train train=ActiveShellTrain()!;train.Headlight=true;train.Highbeam=true;
            BuildLampDraws();var lamps=_lampDraws.Where(l=>l.Headlight).ToArray();
            Vector3 center=front.Aggregate(Vector3.Zero,(a,b)=>a+b)/front.Length;
            Vector3 face=lamps[0].Facing!.Value;
            Vector3 side=Vector3.Normalize(Vector3.Cross(face,Vector3.UnitY));
            beamSurface=center+face*20f;
            beamSurface.Y=_scene!.Assets.Terrain.SampleSurfaceHeight(beamSurface.X,beamSurface.Z)
                ??throw new InvalidDataException("Headlight surface sample outside route terrain");
            _environment.SetTimeOfDay(23,"isolated headlight surface render fixture");
            _camera!.Position=center+face*7f+side*10f+Vector3.UnitY*9f;
            _camera.LookAt(beamSurface);_cameraService.Adopt(_camera);
        });
        waitFrames(4,"night light on");
        Step("measure lit night surface",()=>nightOn=LightingPixel(beamSurface).Length);
        capture("sar930-night-surface-headlight-on");
        Step("turn the same night beam off",()=>ActiveShellTrain()!.Headlight=false);
        waitFrames(4,"night light off");
        Step("measure unlit night surface",()=>nightOff=LightingPixel(beamSurface).Length);
        Check("headlight illuminates actual ground at night",()=>nightOn>nightOff+.015f,
            ()=>$"same ground RGB length on {nightOn:F4}, off {nightOff:F4}");
        capture("sar930-night-surface-headlight-off");
        Step("restore source daytime after night rendering fixture",()=>
            _environment.SetTimeOfDay(10,"isolated lighting fixture restored source starting hour"));
        Step("exercise original physical-control end receiver without moving body",()=>
        {
            Train train=ActiveShellTrain()!;
            train.Headlight=true;train.Highbeam=true;
            FlipLightingReviewOrientation(train);
            BuildLampDraws();rear=_lampDraws.Where(l=>l.Headlight).Select(l=>l.Center).ToArray();
        });
        Check("opposite physical end never invents single-cab SAR930 rear lamps",()=>rear.Length==0,
            ()=>"Explicit native control-orientation receiver fixture; opposite emitter count "+rear.Length);
        Step("restore source SAR930 control orientation after isolated render input",()=>
            FlipLightingReviewOrientation(ActiveShellTrain()!));
        Step("select actual dual-ended source SAR930 for positive reverse",()=>
        {
            ClearLightingReviewPower();
            TrainSim sim=_sim??throw new InvalidDataException("Lighting route simulation unavailable");
            int index=sim.Trains.FindIndex(t=>t.Vehicles.Count==1&&t.Vehicles[0].Spec.Traincar=="-1:100778");
            if(index<0)throw new InvalidDataException("Original dual-ended SAR930 fixture absent");
            SelectActiveTrain(index);Train train=ActiveShellTrain()!;
            train.Headlight=true;train.Highbeam=true;
            BuildLampDraws();front=_lampDraws.Where(l=>l.Headlight).Select(l=>l.Center).ToArray();
            FlipLightingReviewOrientation(train);
            BuildLampDraws();rear=_lampDraws.Where(l=>l.Headlight).Select(l=>l.Center).ToArray();
        });
        Check("physical-control orientation selects actual other dual-ended lamp end",()=>front.Length==2&&rear.Length==2&&
            rear.All(p=>front.All(q=>(p-q).Length>10f)),()=>string.Join(";",rear.Select(p=>p.ToString())));
        Step("restore dual-ended source orientation before native contact operation",()=>
            FlipLightingReviewOrientation(ActiveShellTrain()!));
        Step("check native coupled QR2100 rear-end lamp gate",()=>
        {
            ClearLightingReviewPower();
            TrainSim sim=_sim??throw new InvalidDataException("Lighting route simulation unavailable");
            int index=sim.Trains.FindIndex(t=>t.Vehicles.Any(v=>v.Spec.Traincar=="-1:100754"));
            if(index<0)throw new InvalidDataException("Original QR2100 auxiliary fixture absent");
            SelectActiveTrain(index);Train train=ActiveShellTrain()!;train.Headlight=true;train.Highbeam=true;
            BuildLampDraws();
            coupledDitchBlocked=train.Vehicles[0].SourceGeometry!.Motion.Rear is not null&&
                !_lampDraws.Any(l=>l.Headlight&&!l.SurfaceLight);
        });
        Check("coupled rear contact blocks QR2100 rear auxiliary",()=>coupledDitchBlocked);
        Step("uncouple actual QR2100 before rendering its free rear auxiliary",()=>
        {
            Train train=ActiveShellTrain()!;
            qrIsolated=_sim!.TrySplit(train,1,out _,out qrIsolationReason);
            if(!qrIsolated)throw new InvalidDataException(qrIsolationReason);
            FlipLightingReviewOrientation(train);BuildLampDraws();
            var aux=_lampDraws.Where(l=>l.Headlight&&!l.SurfaceLight).ToArray();
            if(aux.Length!=1)throw new InvalidDataException("QR2100 must expose its one authored a.ditch0");
            ditchDraw=aux[0];ditch=aux[0].Center;
            _camera!.Position=ditch+aux[0].Facing!.Value*8f;_camera.LookAt(ditch);_cameraService.Adopt(_camera);
        });
        Check("actual uncoupling exposes QR2100 source rear attachment",()=>qrIsolated,
            ()=>qrIsolationReason);
        waitFrames(3,"source auxiliary lamp drawn");
        Check("QR2100 auxiliary uses native warm corona without extra beam",()=>ditchDraw is {} d&&
            !d.SurfaceLight&&(d.Color-new Vector3(1,.8f,.8f)).Length<.0001f);
        Step("measure QR2100 auxiliary corona",()=>ditchOn=LightingPixel(ditch).Length);
        capture("qr2100-source-auxiliary-steady");
        Step("switch QR2100 lamp power off",()=>ActiveShellTrain()!.Headlight=false);
        waitFrames(3,"auxiliary off");
        Step("measure unlit auxiliary",()=>ditchOff=LightingPixel(ditch).Length);
        Check("auxiliary power removes actual GPU corona",()=>!_lampDraws.Any(l=>l.Headlight)&&ditchOn>ditchOff+.03f,
            ()=>$"RGB-vector length on {ditchOn:F4}, off {ditchOff:F4}");
        Step("reverse QR2100 to end with no source auxiliary",()=>
        {Train train=ActiveShellTrain()!;train.Headlight=true;FlipLightingReviewOrientation(train);BuildLampDraws();});
        Check("no invented auxiliary on QR2100 opposite end",()=>!_lampDraws.Any(l=>l.Headlight&&!l.SurfaceLight));
        Step("frame actual BR2 signal and retain real VM view first",()=>
        {
            ClearLightingReviewPower();
            signal=_gslHost!.Signals.First(s=>s.Kuid=="-12:5603").Index;
            SetFixture(9,true,true);
            BuildLampDraws();visible=_lampDraws.ToArray();
            Vector3 p=visible.Aggregate(Vector3.Zero,(a,l)=>a+l.Center)/visible.Length;
            Vector3 face=visible[0].Facing!.Value;
            _camera!.Position=p+face*7f+Vector3.UnitY*.4f;_camera.LookAt(p+Vector3.UnitY*.5f);
            _cameraService.Adopt(_camera);
            _lightingReviewStates=null;
        });
        waitFrames(3,"real script lighting");capture("signal-real-vm-aspect");
        Step("render source red aspect fixture",()=>SetFixture(0,true,true));
        waitFrames(3,"red emitter");
        Step("record red emitter",()=>{visible=_lampDraws.ToArray();red=visible.Single().Center;});
        Check("red aspect lights exactly its one source attachment",()=>visible.Length==1&&visible[0].TexturePath is not null);
        Check("signal draw uses original ARM radius and optical state",()=>visible.Length==1&&
            visible[0].Size==.15f&&visible[0].Corona is {Growth:3,DistanceScale:30,MinimumDistance:.1f,MaximumDistance:600});
        Check("signal draw retains native ATCH pitch through scenery yaw",()=>visible.Length==1&&
            visible[0].Facing is {} direction&&MathF.Abs(direction.Y-(-.05958924f))<.00001f,
            ()=>"Original b02cc4/13023c: BR2 a.light7 localfacing y=-0.05958923869");
        capture("signal-source-red");
        Step("render source green aspect fixture",()=>SetFixture(8,true,true));
        waitFrames(3,"green emitter");
        Step("record green emitter",()=>{visible=_lampDraws.ToArray();green=visible.Single().Center;});
        Check("green and red use distinct real bulb positions",()=>visible.Length==1&&
            (green-red).Length>.6f&&MathF.Abs((green-red).Length-.6187208f)<.002f,
            ()=>$"native BR2 attachment separation {(green-red).Length:F6} m");
        capture("signal-source-green");
        Step("render source calling-on mask",()=>SetFixture(9,true,true));
        waitFrames(3,"three lamp aspect");
        Check("calling-on aspect renders red and both white lamps independently",()=>
            _lampDraws.Count==3&&_lampDraws.Select(l=>l.Center).Distinct().Count()==3);
        capture("signal-source-three-lamp-mask");
        Step("render source diverging mask",()=>SetFixture(2,true,true));
        waitFrames(3,"six lamp aspect");
        Check("diverging aspect retains all six lamps",()=>_lampDraws.Count==6&&
            _lampDraws.Select(l=>l.Center).Distinct().Count()==6);
        capture("signal-source-six-lamp-mask");
        Step("make decided signal explicitly dark",()=>SetFixture(2,true,false));
        waitFrames(3,"dark signal");
        Check("LightSignal false suppresses every lamp",()=>_lampDraws.Count==0);
        capture("signal-source-dark");
        Step("leave signal undecided",()=>SetFixture(2,false,true));
        waitFrames(3,"undecided signal");
        Check("undecided signal creates no invented aspect",()=>_lampDraws.Count==0);
        Step("return render owner to real VM",()=>_lightingReviewStates=null);

        void SetFixture(int aspect,bool decided,bool lit)
        {
            _lightingReviewStates=_gslHost!.Signals.Select(s=>new GslSignalState{
                Index=s.Index,State=aspect,Decided=s.Index==signal&&decided,Lit=lit}).ToArray();
        }
    }

    private void ClearLightingReviewPower()
    {
        // The native false->false setter is a no-op. Exercise two real state
        // changes to clear per-car overrides in freshly split managers as well.
        foreach(var train in _sim!.Trains){train.Headlight=true;train.Headlight=false;}
    }

    // This fixture drives the exact input of original0x536e08 directly. It
    // deliberately does not claim that Train.Reverse's separate application
    // command has already been proved to publish this native receiver.
    private void FlipLightingReviewOrientation(Train train)
    {
        var physical=_sim!.PhysicalMembership??throw new InvalidDataException("Lighting review requires actual native owners.");
        var orientations=_sim.Trains.SelectMany(t=>t.Vehicles).Distinct()
            .ToDictionary(v=>v,v=>physical.ControlOrientation(v));
        foreach(var car in train.Vehicles)orientations[car]=(byte)(1-orientations[car]);
        physical.RestoreControlOrientation(orientations);
    }

    private Vector3 LightingPixel(Vector3 p)
    {
        Vector4 clip=Vector4.TransformRow(new Vector4(p,1),_camera!.ViewMatrix*
            _camera.ProjectionMatrix(ClientSize.X/(float)ClientSize.Y));
        if(clip.W<=0)throw new InvalidOperationException("Lighting sample behind camera");
        int x=(int)((clip.X/clip.W*.5f+.5f)*ClientSize.X);
        int y=(int)((clip.Y/clip.W*.5f+.5f)*ClientSize.Y);
        if(x<1||y<1||x>=ClientSize.X-1||y>=ClientSize.Y-1)
            throw new InvalidOperationException("Lighting sample outside viewport");
        byte[] pixels=new byte[3*3*3];
        GL.PixelStore(PixelStoreParameter.PackAlignment,1);
        GL.ReadBuffer(ReadBufferMode.Front);
        GL.ReadPixels(x-1,y-1,3,3,PixelFormat.Rgb,PixelType.UnsignedByte,pixels);
        GL.ReadBuffer(ReadBufferMode.Back);
        Vector3 sum=Vector3.Zero;
        for(int i=0;i<pixels.Length;i+=3)sum+=new Vector3(pixels[i],pixels[i+1],pixels[i+2]);
        return sum/(255f*9);
    }
}
