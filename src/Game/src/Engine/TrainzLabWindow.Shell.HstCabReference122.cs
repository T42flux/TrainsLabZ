using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Acceptance-only hook: no fabricated train, interior, camera eye, body pose,
    // thermal state or physics tick. Nondefault authored camera records are
    // declared capture inputs, not recovered phone gestures/chooser proof.
    private void BuildHstCabReference122Scenario()
    {
        const string traincar="-1:100039",interior="-1:101168";
        TrainVehicle? car=null;int selectedAt=-1;double frozenClock=0;
        var observations=new List<object>();
        Dictionary<string,float[]> sourceCameras=new(StringComparer.Ordinal);
        string cameraManifest="",cameraManifestSha="";
        string directory=_options.ShellCaptureDir??throw new InvalidDataException("HST reference capture directory is required.");
        string stateDir=_options.StateDir??throw new InvalidDataException("Isolated HST reference state directory is required.");
        void Require(bool ok,string reason){if(!ok)throw new InvalidDataException(reason);}
        void Check(string label,bool ok,string? detail=null)
        {RecordShellCheck(label,ok,detail);Require(ok,label+": "+detail);}
        void Step(string label,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=label,Run=run,Done=done,MaxFrames=max});
        void AcceptSourceHelp(string label)=>Step(label,done:()=>
        {
            if(!_quickDriveTipOpen)return _quickDriveHelpQueue111.Count==0;
            LayoutShellControls();ShellSyntheticClick("quick-tip-accept");
            return !_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0;
        },max:30);
        float[] V(Vector3 v)=>[v.X,v.Y,v.Z];
        float[] Q(Quaternion q)=>[q.X,q.Y,q.Z,q.W];
        float[] M(Matrix4 m)=>[m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,
            m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44];

        Step("load ordinary British HST source session",()=>
        {
            Require(!File.Exists(Path.Combine(stateDir,"hst-cab-reference122.json")),"Preserve prior receipt; use a fresh isolated output.");
            _shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);
            BeginShellLoad(_shellMenu!.Sessions("british-midlands").First());
        });
        Step("wait real HST DriverSetup without skipping rules",done:()=>
        {
            if(_shellState==ShellStateKind.Error)throw new InvalidDataException(_shellMessage);
            if(_shellState!=ShellStateKind.Driver||_gslHost?.DirectSessionRuntime83 is not{} runtime)return false;
            string? id=_shellSession?.AuthoredProfileId??_scene?.Assets.RouteQuickDrive115?.RuntimeId;
            if(id is null||!runtime.Sessions.TryGetValue(id,out var session))return false;
            if(session.Rules.Values.Any(r=>r.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused))
                throw new InvalidDataException("Actual HST startup rule fault/refusal.");
            return session.Rules.Values.Any(r=>r.ClassName=="DriverSetupRule"&&r.State==CompiledSessionRuleState83.Ended);
        },max:4800);
        Step("freeze actual HST world, no declared physical placement",()=>
        {PauseShell("HST source camera reference122");frozenClock=_clock;});
        AcceptSourceHelp("accept actual initial HST source help");
        Step("close actual initial browser through source callback",done:()=>
        {
            if(!_quickDriveOpen&&!_quickDriveMinimized)return true;
            LayoutShellControls();ShellSyntheticClick(_quickDriveMinimized?"quickdrive-restore":"quick-close");
            return !_quickDriveOpen&&!_quickDriveMinimized;
        },max:30);
        AcceptSourceHelp("accept actual HST reopen source help");
        Step("select existing original Class43, never substitute another cab",()=>
        {
            Require(_sim?.NativeWorld is not null&&_scene?.Cabs is not null,"Real source world/catalogue required.");
            car=_sim!.NativeWorld!.MovementWorldOrder.Where(c=>c.Spec.Traincar==traincar)
                .OrderBy(c=>c.SourceKey,StringComparer.Ordinal).FirstOrDefault();
            Require(car is not null,"Actual British session contains no source Class43 -1:100039.");
            Require(_scene!.Cabs!.InteriorFor(car!.Name,car.Spec.Traincar)==interior,"Source Class43 interior identity mismatch.");
            var target=_sim.QuickDriveRouteTargets().Single(t=>_sim.TryQuickDriveRouteMembers(t,out var members)&&members.Contains(car));
            SelectQuickDriveRouteTarget(target);_activeSelectedVehicleKey=car.SourceKey;
            SelectDriverCamera("Internal View");UpdateInteriorCamera();selectedAt=_shellFrame;
            Check("HST exact source selected vehicle/interior",InteriorCameraActive&&InteriorCameraKuid==interior&&
                ReferenceEquals(_scene.CurrentCabView?.Controls?.Vehicle,car),car.SourceKey);
            var catalogue=_scene.Cabs.CatalogueFor(interior)!;
            string assets=_scene.Assets.AssetsDir;
            using var root=JsonDocument.Parse(File.ReadAllText(Path.Combine(assets,"manifest.json")));
            string catalog=Path.GetDirectoryName(Path.Combine(assets,root.RootElement.GetProperty("catalog").GetString()!))!;
            cameraManifest=Path.Combine(catalog,"cab","-1_101168","cab_manifest.json");
            using var authored=JsonDocument.Parse(File.ReadAllText(cameraManifest));
            Require(authored.RootElement.GetProperty("asset").GetProperty("kuid").GetString()==interior,"Foreign camera manifest.");
            Require(authored.RootElement.GetProperty("camera").GetProperty("default").GetString()=="camera2","Foreign source default camera.");
            foreach(var entry in authored.RootElement.GetProperty("camera").GetProperty("entries").EnumerateObject())
            {
                float[] values=entry.Value.EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                Require(values.Length==5&&values.All(float.IsFinite),"Invalid original authored camera record.");
                sourceCameras.Add(entry.Name,values);
            }
            Require(sourceCameras.Count==5&&Enumerable.Range(0,5).All(i=>sourceCameras.ContainsKey("camera"+i)),"Incomplete HST authored camera list.");
            cameraManifestSha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(cameraManifest))).ToLowerInvariant();
            Check("HST neutral is imported camera2, not a fitted eye",catalogue.CameraEntry=="camera2"&&
                catalogue.MainMesh=="class43_interior.pm"&&MathF.Abs(catalogue.EyeLocal.X-.42f)<1e-6f&&
                MathF.Abs(catalogue.EyeLocal.Y-.236f)<1e-6f&&MathF.Abs(catalogue.EyeLocal.Z+.226f)<1e-6f&&
                catalogue.CameraYawRad==0&&MathF.Abs(catalogue.CameraPitchRad+.157f)<1e-6f);
        });
        Step("wait actual HST GPU admission and draw",done:()=>_shellFrame>selectedAt&&
            _scene?.CabFor(interior) is{Visible:true,DrawCalls:>0});
        foreach(string sourceEntry in new[]{"camera2","camera0","camera1","camera3","camera4"})
        {
            Step("capture genuine HST3020 authored source "+sourceEntry,()=>
            {
                Require(_scene!.TryVehicleBodyFrame(car!.SourceConsistIndex,car.SourceVehicleIndex,out var body)&&
                    body.NativeOrientation.HasValue,"HST original physical body frame is unavailable.");
                var catalogue=_scene.Cabs!.CatalogueFor(interior)!;
                var cab=_scene.CabFor(interior)!;
                var controlOrientation=_sim!.PhysicalMembership?.ControlOrientation(car)??0;
                var attachment=_scene.Cabs.RenderAttachments!.CabFrame(car.Spec.Traincar,controlOrientation!=0);
                // The production owner only retains camera2. Use exact authored
                // nondefault records as explicit acceptance-boundary inputs to
                // the SAME native pose sampler and actual physical body frame.
                // Do not mutate the catalogue, model, source actor or saved UI.
                var ordinaryPose=_camera!.CapturePose();var ordinaryUp=_camera.Up;
                float[] source=sourceCameras[sourceEntry];
                float roll=_sim.NativeWorld is not null?NativeInteriorCameraPose.CabinRoll(
                    _sim.Sway(car).P2,car.BodyDynamics.WheelSpeed,car.BodyDynamics.Lateral):0;
                if(controlOrientation!=0)roll=-roll;
                var adjustment=NativeBodyEuler.FromAngles(new(0,roll,0),NativeBodyTrig.Sin,NativeBodyTrig.Cos);
                Vector3 local=NativeVehicleRenderPlacement.ToRender(attachment.NativePosition);
                Vector3 attachmentWorld=body.Position+Vector3.TransformVector(local,body.Rotation);
                var authoredPose=NativeInteriorCameraPose.Sample(NativeVehicleRenderPlacement.ToNative(attachmentWorld),
                    body.NativeOrientation!.Value,adjustment,new(source[0],source[1],source[2]),source[3],source[4]);
                Vector3 forward=Vector3.Normalize(authoredPose.ForwardRender);
                if(sourceEntry=="camera2")
                    Check("HST source camera2 independently agrees with ordinary camera owner",
                        Vector3.Distance(_camera.Position,NativeVehicleRenderPlacement.ToRender(authoredPose.Position))<1e-5f&&
                        Vector3.Distance(_camera.Forward,forward)<1e-5f&&Vector3.Distance(_camera.Up,Vector3.Normalize(authoredPose.UpRender))<1e-5f);
                else
                {
                    _camera.Position=NativeVehicleRenderPlacement.ToRender(authoredPose.Position);
                    _camera.Yaw=MathF.Atan2(forward.Z,forward.X);_camera.Pitch=MathF.Asin(Math.Clamp(forward.Y,-1,1));
                    _camera.Up=Vector3.Normalize(authoredPose.UpRender);_camera.Zoom=1;
                }
                var pose=_camera!.CapturePose();var up=_camera.Up;
                var logical=_shellReferenceSize;var scale=_ui!.Scale;var raster=_ui.RasterSize;
                int framebuffer=GL.GetInteger(GetPName.FramebufferBinding);int[] viewport=new int[4];GL.GetInteger(GetPName.Viewport,viewport);
                string path=Path.Combine(directory,"hst-reference122-"+sourceEntry+".png");
                Require(!File.Exists(path),"Preserve prior HST reference capture.");
                try
                {
                CaptureShellReferenceFrame(path,3020,1440,()=>
                {
                    _renderer!.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                    BuildLampDraws();_renderer.Draw(_scene,_camera,3020f/1440,_wireframe,_debugFlat,_lampDraws);
                },()=>DrawNativeDriverHud(3020,1440));
                int[] restored=new int[4];GL.GetInteger(GetPName.Viewport,restored);
                Check("HST FBO/viewport/logical scale restored "+sourceEntry,GL.GetInteger(GetPName.FramebufferBinding)==framebuffer&&
                    restored.SequenceEqual(viewport)&&_shellReferenceSize==logical&&_ui.Scale==scale&&_ui.RasterSize==raster);
                Check("HST source camera and paused physics preserved by FBO "+sourceEntry,
                    _camera.CapturePose()==pose&&_camera.Up==up&&_clock==frozenClock);
                Check("HST source mesh actually drawn at reference aspect "+sourceEntry,
                    _renderer!.CabBoundKuid==interior&&_renderer.CabDrawCalls==cab.DrawablePartCount&&
                    cab.DrawablePartCount>0&&cab.Parts.Where(p=>p.Visible&&p.Opacity>0).All(p=>cab.DrawnMeshIds.Contains(p.MeshId)));
                Check("HST translucent pane identities admitted "+sourceEntry,cab.TranslucentPartCount==3&&
                    cab.Parts.Where(p=>p.BakedWindowPane).All(p=>p.Opacity==.2f&&cab.DrawnMeshIds.Contains(p.MeshId)));
                observations.Add(new{input=sourceEntry,authoredSourceCamera=source,declaredNondefaultCamera=sourceEntry!="camera2",
                    sourceManifest=cameraManifest,sourceManifestSha256=cameraManifestSha,lookRadians=new[]{_interiorLookYaw,_interiorLookPitch},vehicle=car.SourceKey,vehicleName=car.Name,
                    traincar=car.Spec.Traincar,interior=InteriorCameraKuid,controlOrientation,
                    nativeBodyQuaternion=Q(body.NativeOrientation!.Value),bodyRenderPosition=V(body.Position),bodyRenderMatrix=M(body.Model),
                    nativeAttachmentPosition=V(attachment.NativePosition),nativeAttachmentOrientation=attachment.NativeOrientation,
                    ordinaryCameraEntry=catalogue.CameraEntry,sourceEyeNative=source.Take(3).ToArray(),sourceYaw=source[3],sourcePitch=source[4],
                    cameraPosition=V(_camera.Position),cameraUp=V(_camera.Up),cameraYaw=_camera.Yaw,cameraPitch=_camera.Pitch,
                    configuredFov=_camera.FovDegrees,effectiveFov=_camera.EffectiveFovDegrees,zoom=_camera.Zoom,
                    aspect=3020f/1440,viewMatrix=M(_camera.ViewMatrix),projectionMatrix=M(_camera.ProjectionMatrix(3020f/1440)),
                    cabModel=M(cab.Model),drawnMeshIds=cab.DrawnMeshIds.OrderBy(x=>x).ToArray(),clock=_clock,
                    viewport=new[]{3020,1440},path,sha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant()});
                }
                finally{_camera.RestorePose(ordinaryPose);_camera.Up=ordinaryUp;}
                Check("HST ordinary pose restored after authored capture "+sourceEntry,_camera.CapturePose()==ordinaryPose&&_camera.Up==ordinaryUp);
            });
        }
        Step("retain complete actual HST reference provenance",()=>
        {
            File.WriteAllText(Path.Combine(stateDir,"hst-cab-reference122.json"),JsonSerializer.Serialize(new{
                schema="hst-source-cab-reference122/1",assemblySha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(TrainzLabWindow).Assembly.Location))).ToLowerInvariant(),
                observations,qualification="Actual existing source HST Class43, native physical body/attachment and imported camera2; source world is paused, not declared/teleported. All5 camera inputs are exact authored source cameralist records; nondefault records are explicitly declared acceptance-boundary inputs to the existing native pose sampler, not recovered original phone gestures or production camera chooser proof. Genuine3020x1440 production reference FBO. Functional draw/admission/restoration checks are not whole-raster acceptance, natural motion/reversal/sway or audible proof."
            },new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
