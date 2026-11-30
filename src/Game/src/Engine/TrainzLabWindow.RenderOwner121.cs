using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Called only by the finite Cab writer/reader, after its captured frame.
    // Read existing publications; no GL calls, model mutation or clock advance.
    private void WriteCabRenderOwner121(string phase)
    {
        if (System.Environment.GetEnvironmentVariable("TRAINZLAB_RENDER_OWNER121") != "1") return;
        if (_camera is null || _scene?.CurrentCabView is not { } view ||
            _scene.CabFor(view.InteriorKuid) is not { Visible: true } cab)
            throw new InvalidDataException("Cab draw-owner diagnostic requires the actual current drawn interior.");
        float[] V(Vector3 v) => [v.X, v.Y, v.Z];
        float[] M(Matrix4 m) => [m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,
            m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44];
        object Material(SceneMaterial m) => new { m.Id,m.Name,texture=m.Texture?.Path,
            color=new[]{m.BaseColor.X,m.BaseColor.Y,m.BaseColor.Z,m.BaseColor.W},
            m.Blend,m.AlphaCut,m.TextureAlphaIsOpacity,m.AdditiveGlow,m.DoubleSided };
        var projection=_camera.ProjectionMatrix(ClientSize.X/(float)ClientSize.Y);
        var viewProjection=_camera.ViewMatrix*projection;
        var frustum=Frustum.FromViewProj(viewProjection);
        var world=new List<object>();
        for (int ci=0;ci<_scene.Consists.Count;ci++)
        {
            var group=_scene.Consists[ci];
            for (int pi=0;pi<group.Parts.Count;pi++)
            {
                var draw=group.Parts[pi];
                int meshId=_scene.DiagnosticCatalogMeshId121(draw.Mesh);
                bool hostWindow=cab.HostConsistIndex==ci&&CabInterior.IsHostWindowGlass(draw.Material);
                var instances=_scene.VehicleAnimationDrawInstances(draw);
                world.Add(new {consist=ci,part=pi,vehicle=group.VehicleIndexForPart(pi),groupHidden=group.Hidden,
                    draw.Hidden,draw.Name,draw.IsBogey,meshId,model=M(draw.Model),
                    minimum=V(draw.WorldMin),maximum=V(draw.WorldMax),hostWindowExcluded=hostWindow,
                    frustumAdmitted=frustum.IntersectsAabb(draw.WorldMin,draw.WorldMax),material=Material(draw.Material),
                    animationInstances=instances?.Select(i=>new{model=M(i.Model),i.Opacity}).ToArray(),
                    sourceInstances=draw.SourceInstanceModels?.Select(M).ToArray()});
            }
        }
        var payload=new {schema="trainzlab-cab-draw-owner121/1",phase,process=System.Environment.ProcessId,
            assemblySha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(TrainzLabWindow).Assembly.Location))).ToLowerInvariant(),
            frame=_shellFrame,simulationSeconds=_sim?.FrameTime.Seconds,viewport=new[]{ClientSize.X,ClientSize.Y},
            camera=new {position=V(_camera.Position),forward=V(_camera.Forward),up=V(_camera.Up),
                _camera.Yaw,_camera.Pitch,_camera.EffectiveFovDegrees,_camera.Near,_camera.Far,
                view=M(_camera.ViewMatrix),projection=M(projection),viewProjection=M(viewProjection)},
            vehicle=view.Controls?.Vehicle.SourceKey,view.InteriorKuid,cabModel=M(cab.Model),
            cabParts=cab.Parts.Select(p=>new {p.MeshId,p.Name,p.ControlName,p.Visible,p.Opacity,
                actuallyDrawn=cab.DrawnMeshIds.Contains(p.MeshId),model=M(p.Model),
                minimum=V(p.WorldMin),maximum=V(p.WorldMax),material=Material(p.Material)}).ToArray(),world,
            qualification="Existing actual post-draw camera/cab matrices and catalogue identities. Cab actuallyDrawn uses real draw IDs. World rows are render-eligibility candidates, not a replacement GPU draw trace. No scene, clock, shader or GL state is changed."};
        File.WriteAllText(Path.Combine(_options.StateDir??".","cab-render-owner121-"+phase+".json"),
            JsonSerializer.Serialize(payload,new JsonSerializerOptions{WriteIndented=true}));
    }
}
