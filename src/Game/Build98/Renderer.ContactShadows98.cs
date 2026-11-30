using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private const int ShadowInstanceFloats98 = 10;
    private float[] _shadowInstances98 = new float[256 * ShadowInstanceFloats98];
    private int _shadowCount98, _shadowCapacity98;
    private int _shadowVao98, _shadowQuad98, _shadowVbo98;
    private Shader? _shadowShader98;
    private readonly List<ShadowBogie98> _shadowBogies98 = new(4);
    public bool Shadows98 { get; set; } = true;
    private record struct ShadowBogie98(Vector3 Offset, Vector3 Position, Vector3 HalfSize);

    // Contact shadows are a port feature. Sizes, offsets, and opacity are art
    // parameters. The track plane itself uses the same support data as the car.
    private const string ShadowVertex98 = """
        #version 430 core
        layout(location=0) in vec2 aQuad;
        layout(location=1) in vec3 iCenter;
        layout(location=2) in vec3 iSide;
        layout(location=3) in vec3 iForward;
        layout(location=4) in float iStrength;
        uniform mat4 uViewProj;
        out vec2 vQuad;
        out vec3 vWorld;
        flat out float vStrength;
        void main()
        {
            vQuad = aQuad;
            vWorld = iCenter + aQuad.x * iSide + aQuad.y * iForward;
            vStrength = iStrength;
            gl_Position = uViewProj * vec4(vWorld, 1.0);
        }
        """;

    private const string ShadowFragment98 = """
        #version 430 core
        in vec2 vQuad;
        in vec3 vWorld;
        flat in float vStrength;
        uniform vec3 uCamera;
        uniform vec3 uForward;
        uniform float uFogDensity;
        uniform float uDrawDistance;
        out vec4 color;
        void main()
        {
            float fade = 1.0 - smoothstep(0.55, 1.0, length(vQuad));
            vec3 delta = vWorld - uCamera;
            float depth = dot(delta, uForward) * uFogDensity;
            fade *= exp(-depth * depth);
            if (uDrawDistance > 0.0)
                fade *= 1.0 - smoothstep(0.85 * uDrawDistance, uDrawDistance, length(delta));
            color = vec4(0.0, 0.0, 0.0, fade * vStrength);
        }
        """;

    private void DrawTrainContactShadows98(Scene scene, Frustum frustum, Camera camera,
        Matrix4 viewProj, float distance, CabInterior? cab)
    {
        _shadowCount98 = 0;
        var eye = camera.Position;
        float cullDistance = distance + VehicleCullMargin927;
        float sun = Math.Clamp(MathF.Max(_sunColor.X, MathF.Max(_sunColor.Y, _sunColor.Z)), 0f, 1f);
        for (int ci = 0; ci < scene.Consists.Count; ci++)
        {
            var consist = scene.Consists[ci];
            if (consist.Hidden || VehicleConsistOutOfView97f13(consist, frustum, eye, distance)) continue;
            for (int vi = 0; vi < consist.VehicleCount; vi++)
            {
                if (cab is { Visible: true } && cab.HostConsistIndex == ci && cab.HostVehicleIndex == vi) continue;
#if TRAINZLAB_SURVEYOR_90S1
                if (!scene.IsSurveyorVehicleVisible90(ci, vi)) continue;
#endif
                var support = consist.ShadowSupports98?[vi] ?? default;
                DrawCarShadow98(scene, consist, vi, support.Pose, support.Network, support.OffTrack,
                    frustum, eye, distance > 0 ? cullDistance * cullDistance : float.PositiveInfinity, sun);
            }
        }
        FlushContactShadows98(camera, viewProj, FogDensity, _drawDistance927);
        _shader.Use();
    }

    private void DrawCarShadow98(Scene scene, ConsistInstance consist, int vehicle,
        TrackPose? rail, TrackNetwork? network, bool offTrack, Frustum frustum, Vector3 eye, float distanceSquared, float sun)
    {
        int start = consist.VehiclePartStarts[vehicle], end = start + consist.VehiclePartCounts[vehicle];
        ConsistDraw? body = null;
        float widestBody = 0;
        for (int i = start; i < end; i++)
        {
            var draw = consist.Parts[i];
            if (draw.IsBogey || !ShadowPartVisible98(draw)) continue;
            var size = draw.LocalMax - draw.LocalMin;
            float footprint = size.X * size.Z;
            if (footprint <= widestBody) continue;
            widestBody = footprint;
            body = draw.LodHidden ? draw.LodAlternates![0] : draw;
        }
        if (body is null || (body.Model.ExtractTranslation() - eye).LengthSquared > distanceSquared ||
            !frustum.IntersectsAabb(body.WorldMin, body.WorldMax)) return;

        Vector3 bodyZ = Vector3.TransformVector(Vector3.UnitZ, body.Model);
        var forward = new Vector3(bodyZ.X, 0f, bodyZ.Z);
        if (forward.LengthSquared < 1e-8f) return;
        forward.Normalize();
        var side = new Vector3(forward.Z, 0f, -forward.X);
        var center = Vector3.TransformPosition((body.LocalMin + body.LocalMax) * .5f, body.Model);
        var sizeBody = body.LocalMax - body.LocalMin;

        _shadowBogies98.Clear();
        for (int i = start; i < end; i++)
        {
            var draw = consist.Parts[i];
            if (!draw.IsBogey || !ShadowPartVisible98(draw)) continue;
            var offset = draw.LocalModel.ExtractTranslation();
            var halfSize = (draw.LocalMax - draw.LocalMin) * .5f;
            int index = 0;
            for (; index < _shadowBogies98.Count; index++)
                if (_shadowBogies98[index].Offset == offset) break;
            if (index == _shadowBogies98.Count)
                _shadowBogies98.Add(new(offset, draw.Model.ExtractTranslation(), halfSize));
            else
            {
                var bogie = _shadowBogies98[index];
                _shadowBogies98[index] = bogie with { HalfSize = Vector3.ComponentMax(bogie.HalfSize, halfSize) };
            }
        }

        float strength = .10f + .23f * sun;
        if (offTrack || rail is not { } pose || network is null || (uint)pose.Edge >= (uint)network.EdgeCount)
        {
            if (scene.Assets.Terrain.SampleSurfaceHeight(center.X, center.Z) is not float ground) return;
            strength *= 1f - Math.Clamp((body.WorldMin.Y - ground) / 1.5f, 0f, 1f);
            if (strength <= 0f) return;
            center.Y = ground + .025f;
            foreach (var bogie in _shadowBogies98)
            {
                var contact = bogie.Position;
                if (scene.Assets.Terrain.SampleSurfaceHeight(contact.X, contact.Z) is not float bogieGround) continue;
                contact.Y = bogieGround + .025f;
                AddContactShadow98(contact, side * bogie.HalfSize.X, forward * bogie.HalfSize.Z, strength * .8f);
            }
        }
        else
        {
            float sign = Vector3.Dot(forward, network.DirectionAt(pose)) >= 0f ? 1f : -1f;
            Vector3 front = default, rear = default;
            float frontOffset = float.NegativeInfinity, rearOffset = float.PositiveInfinity;
            foreach (var bogie in _shadowBogies98)
            {
                var pivot = network.Advance(pose, sign * bogie.Offset.Z);
                var bed = ShadowRailBed98(scene, network, pivot);
                if (bogie.Offset.Z > frontOffset) { front = bed; frontOffset = bogie.Offset.Z; }
                if (bogie.Offset.Z < rearOffset) { rear = bed; rearOffset = bogie.Offset.Z; }
                var direction = network.DirectionAt(pivot);
                var across = Vector3.Cross(Vector3.UnitY, direction);
                if (across.LengthSquared > 1e-8f)
                    AddContactShadow98(bed, across.Normalized() * MathF.Max(bogie.HalfSize.X, .25f),
                        direction * MathF.Max(bogie.HalfSize.Z, .35f), strength * .8f);
            }
            if (frontOffset > rearOffset && (front - rear).LengthSquared > 1e-8f)
            {
                center = (front + rear) * .5f;
                forward = (front - rear).Normalized();
            }
            else
            {
                center = frontOffset == rearOffset ? front : ShadowRailBed98(scene, network, pose);
                forward = network.DirectionAt(pose);
            }
            var acrossBody = Vector3.Cross(Vector3.UnitY, forward);
            if (acrossBody.LengthSquared > 1e-8f) side = acrossBody.Normalized();
        }

        AddContactShadow98(center, side * (sizeBody.X * .5f),
            forward * (sizeBody.Z * .5f + .15f), strength);
    }

    private void DrawRailyardContactShadows98(RailyardPreview preview, Matrix4 viewProj)
    {
        if (!Shadows98 || preview.Selected is not { } entry || preview.ContactShadowFloor98 is not float floor) return;
        _shadowCount98 = 0;
        _shadowBogies98.Clear();
        Vector3 bodyMin = new(float.PositiveInfinity), bodyMax = new(float.NegativeInfinity);
        foreach (var part in entry.Template.Parts)
        {
            var mesh = preview.Catalog.Visuals.Meshes[part.MeshId];
            if (!part.IsBogey)
            {
                var transform = part.BoneMatrix * Matrix4.CreateRotationY(MathHelper.DegreesToRadians(part.YawDeg)) *
                    Matrix4.CreateTranslation(part.Offset);
                var (min, max) = Scene.TransformAabb(mesh.AabbMin, mesh.AabbMax, transform);
                bodyMin = Vector3.ComponentMin(bodyMin, min);
                bodyMax = Vector3.ComponentMax(bodyMax, max);
                continue;
            }
            var halfSize = (mesh.AabbMax - mesh.AabbMin) * .5f;
            int index = 0;
            for (; index < _shadowBogies98.Count; index++)
                if (_shadowBogies98[index].Offset == part.Offset) break;
            if (index == _shadowBogies98.Count)
                _shadowBogies98.Add(new(part.Offset, part.Offset, halfSize));
            else
            {
                var bogie = _shadowBogies98[index];
                _shadowBogies98[index] = bogie with { HalfSize = Vector3.ComponentMax(bogie.HalfSize, halfSize) };
            }
        }
        foreach (var bogie in _shadowBogies98)
            AddContactShadow98(new Vector3(bogie.Position.X, floor + .025f, bogie.Position.Z),
                Vector3.UnitX * bogie.HalfSize.X, Vector3.UnitZ * bogie.HalfSize.Z, .26f);
        if (bodyMax.X > bodyMin.X && bodyMax.Z > bodyMin.Z)
        {
            Vector3 middle = (bodyMin + bodyMax) * .5f, radius = (bodyMax - bodyMin) * .5f;
            middle.Y = floor + .025f;
            AddContactShadow98(middle, Vector3.UnitX * radius.X, Vector3.UnitZ * (radius.Z + .15f), .33f);
        }
        FlushContactShadows98(preview.Camera, viewProj, 0, 0);
        preview.Shader.Use();
    }

    private static bool ShadowPartVisible98(ConsistDraw draw) =>
        !draw.Hidden && (!draw.LodHidden || draw.LodAlternates is { Length: > 0 });

    private static Vector3 ShadowRailBed98(Scene scene, TrackNetwork network, TrackPose pose)
    {
        Vector3 graph = network.PositionAt(pose);
        // The origin of a track mesh is below its visible surface. The car's
        // exact rail support and the ballast crown give the receiver height.
        Vector3 receiver = scene.RailShadowReceiver98(graph, pose);
        receiver.Y += .025f;
        return receiver;
    }

    private void AddContactShadow98(Vector3 center, Vector3 side, Vector3 forward, float strength)
    {
        int offset = _shadowCount98++ * ShadowInstanceFloats98;
        if (offset == _shadowInstances98.Length)
            Array.Resize(ref _shadowInstances98, _shadowInstances98.Length * 2);
        _shadowInstances98[offset++] = center.X;
        _shadowInstances98[offset++] = center.Y;
        _shadowInstances98[offset++] = center.Z;
        _shadowInstances98[offset++] = side.X;
        _shadowInstances98[offset++] = side.Y;
        _shadowInstances98[offset++] = side.Z;
        _shadowInstances98[offset++] = forward.X;
        _shadowInstances98[offset++] = forward.Y;
        _shadowInstances98[offset++] = forward.Z;
        _shadowInstances98[offset] = strength;
    }

    private void FlushContactShadows98(Camera camera, Matrix4 viewProj, float fogDensity, float drawDistance)
    {
        if (_shadowCount98 == 0) return;
        if (_shadowShader98 is null)
        {
            _shadowShader98 = new Shader(ShadowVertex98, ShadowFragment98);
            _shadowVao98 = GL.GenVertexArray();
            _shadowQuad98 = GL.GenBuffer();
            _shadowVbo98 = GL.GenBuffer();
            GL.BindVertexArray(_shadowVao98);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _shadowQuad98);
            float[] quad = [-1, -1, 1, -1, 1, 1, -1, -1, 1, 1, -1, 1];
            GL.BufferData(BufferTarget.ArrayBuffer, quad.Length * sizeof(float), quad, BufferUsageHint.StaticDraw);
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 2 * sizeof(float), 0);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _shadowVbo98);
            for (int i = 0; i < 4; i++)
            {
                GL.EnableVertexAttribArray(i + 1);
                GL.VertexAttribPointer(i + 1, i == 3 ? 1 : 3, VertexAttribPointerType.Float,
                    false, ShadowInstanceFloats98 * sizeof(float), i * 3 * sizeof(float));
                GL.VertexAttribDivisor(i + 1, 1);
            }
        }
        _shadowShader98.Use();
        _shadowShader98.SetMatrix("uViewProj", viewProj);
        _shadowShader98.SetVector3("uCamera", camera.Position);
        _shadowShader98.SetVector3("uForward", camera.Forward);
        _shadowShader98.SetFloat("uFogDensity", fogDensity);
        _shadowShader98.SetFloat("uDrawDistance", drawDistance);
        GL.BindVertexArray(_shadowVao98);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _shadowVbo98);
        if (_shadowCapacity98 != _shadowInstances98.Length)
        {
            _shadowCapacity98 = _shadowInstances98.Length;
            GL.BufferData(BufferTarget.ArrayBuffer, _shadowCapacity98 * sizeof(float),
                IntPtr.Zero, BufferUsageHint.DynamicDraw);
        }
        GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero,
            _shadowCount98 * ShadowInstanceFloats98 * sizeof(float), _shadowInstances98);
        SetBlend(true);
        GL.BlendFunc(BlendingFactor.Zero, BlendingFactor.OneMinusSrcAlpha);
        GL.Disable(EnableCap.CullFace);
        GL.Enable(EnableCap.PolygonOffsetFill);
        GL.PolygonOffset(-1f, -1f);
        GL.DrawArraysInstanced(PrimitiveType.Triangles, 0, 6, _shadowCount98);
        Count(6, _shadowCount98);
        GL.Disable(EnableCap.PolygonOffsetFill);
        GL.Enable(EnableCap.CullFace);
        GL.BindVertexArray(0);
        SetBlend(false);
        GL.DepthMask(true);
    }

    private void DisposeContactShadows98()
    {
        if (_shadowShader98 is null) return;
        _shadowShader98.Dispose();
        GL.DeleteVertexArray(_shadowVao98);
        GL.DeleteBuffer(_shadowQuad98);
        GL.DeleteBuffer(_shadowVbo98);
    }
}
