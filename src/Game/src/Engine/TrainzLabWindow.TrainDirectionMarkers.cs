using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly Dictionary<Train,float> _trainDirectionCommandDeadlines = new();
    private readonly List<float> _trainDirectionVertices = new();
    private Shader? _trainDirectionShader;
    private int _trainDirectionVao, _trainDirectionVbo, _trainDirectionTexture;
    internal int TrainDirectionMarkerCount { get; private set; }
    internal IReadOnlyList<float> TrainDirectionMarkerVertices => _trainDirectionVertices;

    /// <summary>Accepted-command UI adapter. Call only after ReverseTrainCommand
    /// successfully changes the actual train owner. Native 0x57033c writes clock+2
    /// only with its retained script owner; the port's empty DeferredSlot does not
    /// supply that owner. This transient UI deadline preserves the recovered visual
    /// response without changing the native physics deadline or save schema.</summary>
    private void NotifyTrainDirectionMarkers(Train train)
    {
        if (_sim is null || train.Consumed || train.Vehicles.Count == 0) return;
        _trainDirectionCommandDeadlines[train] = (float)_sim.FrameTime.Seconds + 2f;
    }

    private void BuildTrainDirectionMarkers()
    {
        _trainDirectionVertices.Clear();
        TrainDirectionMarkerCount = 0;
#if TRAINZLAB_SURVEYOR_90S1
        if (_shellState == ShellStateKind.Surveyor)
        {
            if (_surveyorDesktop90?.ConsistEndHelpersVisible98 == true) AddSurveyorConsistEnds98();
            return;
        }
#endif
        if (_scene is null || _sim is null || _camera is null ||
            _sim.PhysicalMembership is not { } membership) return;
        float now = (float)_sim.FrameTime.Seconds;
        foreach (Train old in _trainDirectionCommandDeadlines.Keys
            .Where(t => !_sim.Trains.Contains(t) || t.Consumed ||
                _trainDirectionCommandDeadlines[t] <= now).ToArray())
            _trainDirectionCommandDeadlines.Remove(old);
        foreach (Train train in _sim.Trains)
        {
            if (train.Consumed || !train.NativeReadbackOwnsPose || train.Vehicles.Count == 0) continue;
            float deadline = train.Physics.EngineControls.Graph.State.TurnaroundDeadline;
            if (_trainDirectionCommandDeadlines.TryGetValue(train, out float commandDeadline))
                deadline = MathF.Max(deadline, commandDeadline);
            float alpha = TrainDirectionMarkerGeometry.Opacity(deadline, now);
            if (alpha <= 0f) continue;
            // Native 0x523edc publishes bits1/2 only on the actual deque endpoints.
            // One-car trains have both flags. Turnaround reverses this same roster.
            Add(train.Vehicles[0], true, alpha);
            Add(train.Vehicles[^1], false, alpha);
        }

        void Add(TrainVehicle car, bool forward, float alpha)
        {
            if (car.OriginalCouplerOffsets is not { } spans ||
                !TryTrainDirectionBody(car, out Matrix4 body)) return;
            AddTrainDirectionMarker98(body, spans.FrontMeters, spans.RearMeters,
                forward, membership.ControlOrientation(car) != 0, alpha);
        }
    }

    private void AddTrainDirectionMarker98(Matrix4 body, float front, float rear, bool forward, bool reversed, float alpha)
    {
            // Original camera+250 is its backward basis row; 529ea0 negates it.
            // The port publishes Forward directly. Bind the body's rotation,
            // keeping world placement out of the facing input. The original
            // live param4 translation producer remains unverified (receipt).
            Matrix4 facing = body;
            facing.Row3 = new Vector4(0,0,0,1);
            Vector3 localBack = TrainDirectionMarkerGeometry.ViewInBody(_camera!.Forward,facing);
            Vector3[] native = TrainDirectionMarkerGeometry.Quad(forward, reversed,
                front, rear, localBack);
            Vector3[] world = native.Select(p => Vector4.TransformRow(
                new Vector4(NativeVehicleRenderPlacement.ToRender(p), 1), body).Xyz).ToArray();
            float packedAlpha = MathF.Floor(alpha * 255f) / 255f;
            Vector4 color = forward ? new(0,1,0,packedAlpha) : new(1,0,0,packedAlpha);
            Vector2[] uv = [new(0,0), new(1,0), new(1,1), new(0,1)];
            foreach (int v in new[] {0,1,2,0,2,3})
            {
                _trainDirectionVertices.AddRange(new[] {world[v].X,world[v].Y,world[v].Z,
                    uv[v].X,uv[v].Y,color.X,color.Y,color.Z,color.W});
            }
            TrainDirectionMarkerCount++;
    }

#if TRAINZLAB_SURVEYOR_90S1
    private void AddSurveyorConsistEnds98()
    {
        if (_scene?.ViewerSim is not { } preview || _camera is null ||
            _surveyorEditor90?.SurveyorTrainProjection98 is not { } source) return;
        int offset = 0;
        foreach (Train train in preview.Trains)
        {
            int count = train.Vehicles.Count;
            if (count > 0)
            {
                Add(train.Vehicles[0], source.Members[offset], true);
                Add(train.Vehicles[^1], source.Members[offset + count - 1], false);
            }
            offset += count;
        }

        void Add(TrainVehicle car, NativeVehicleSceneMember93 member, bool forward)
        {
            if (member.Consist != car.SourceConsistIndex || member.Vehicle != car.SourceVehicleIndex ||
                !_scene.IsSurveyorVehicleVisible90(member.Consist, member.Vehicle) ||
                !TryTrainDirectionBody(car, out Matrix4 body, surveyor: true)) return;
            var offsets = member.Model.Offsets;
            // ANG1 0x523edc uses the original deque ends and the per-car inversion flag.
            AddTrainDirectionMarker98(body, offsets.FrontCoupler, offsets.RearCoupler, forward, member.Source.Reversed, .5f);
        }
    }
#endif

    // Recover the same body transform currently drawing the vehicle, removing
    // its part-local attachment matrix. This keeps marker anchors on the actual
    // articulated body; no route tangent, camera offset or bounding-box guess.
    private bool TryTrainDirectionBody(TrainVehicle car, out Matrix4 body, bool surveyor = false)
    {
        body = Matrix4.Identity;
        if (_scene is null || car.SourceConsistIndex < 0 ||
            car.SourceConsistIndex >= _scene.Consists.Count) return false;
        var consist = _scene.Consists[car.SourceConsistIndex];
        if (consist.Hidden || car.SourceVehicleIndex < 0 ||
            car.SourceVehicleIndex >= consist.VehiclePartStarts.Length) return false;
        int start = consist.VehiclePartStarts[car.SourceVehicleIndex];
        int count = consist.VehiclePartCounts[car.SourceVehicleIndex];
        for (int p = start; p < start + count; p++)
        {
            var draw = consist.Parts[p];
            if (draw.Hidden || draw.IsBogey) continue;
            Matrix4 local = surveyor ? draw.BoneMatrix * draw.LocalModel : draw.LocalModel;
            body = Matrix4.Invert(local) * draw.Model;
            return float.IsFinite(body.M11) && float.IsFinite(body.M22) &&
                float.IsFinite(body.M33) && float.IsFinite(body.M41) &&
                float.IsFinite(body.M42) && float.IsFinite(body.M43);
        }
        return false;
    }

    /// <summary>World pass after junctions, before the compass/HUD. Original
    /// material global f14cfc is resolved by 0x526848 to the exact white
    /// Driver/junction_arrow_on.tga, not a junction-specific tint or feather.</summary>
    private void DrawTrainDirectionMarkersWorld()
    {
        DrawDerailMarkerWorld();
        BuildTrainDirectionMarkers();
        bool surveyor = _shellState == ShellStateKind.Surveyor;
        bool driver = _shellState is (ShellStateKind.Driver or ShellStateKind.Paused) && _driverCameraMode != "Map view";
        if (!ShellActive || (!surveyor && !driver) || _camera is null ||
            ClientSize.X <= 0 || ClientSize.Y <= 0 || _trainDirectionVertices.Count == 0) return;
        bool depth = GL.IsEnabled(EnableCap.DepthTest), blend = GL.IsEnabled(EnableCap.Blend),
            cull = GL.IsEnabled(EnableCap.CullFace);
        GL.GetBoolean(GetPName.DepthWritemask, out bool depthWrite);
        GL.GetInteger(GetPName.CurrentProgram, out int program);
        GL.GetInteger(GetPName.VertexArrayBinding, out int vao);
        GL.GetInteger(GetPName.BlendSrcRgb, out int src);
        GL.GetInteger(GetPName.BlendDstRgb, out int dst);
        GL.GetInteger(GetPName.BlendSrcAlpha, out int srcAlpha);
        GL.GetInteger(GetPName.BlendDstAlpha, out int dstAlpha);
        GL.GetInteger(GetPName.ArrayBufferBinding, out int arrayBuffer);
        GL.GetInteger(GetPName.ActiveTexture, out int activeTexture);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.GetInteger(GetPName.TextureBinding2D, out int texture0);
        EnsureTrainDirectionMarkerGl();
        if (_trainDirectionTexture == 0 || _trainDirectionShader is null)
        {
            GL.ActiveTexture((TextureUnit)activeTexture);
            return;
        }
        GL.Enable(EnableCap.DepthTest); GL.DepthMask(false);
        GL.Disable(EnableCap.CullFace); GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _trainDirectionShader.Use();
        _trainDirectionShader.SetMatrix("uViewProj", _camera.ViewMatrix *
            _camera.ProjectionMatrix(ClientSize.X / (float)ClientSize.Y));
        _trainDirectionShader.SetInt("uTexture", 0);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, _trainDirectionTexture);
        GL.BindVertexArray(_trainDirectionVao); GL.BindBuffer(BufferTarget.ArrayBuffer, _trainDirectionVbo);
        int count=_trainDirectionVertices.Count;
        if(_trainDirectionUpload83.Length<count)Array.Resize(ref _trainDirectionUpload83,Math.Max(count,_trainDirectionUpload83.Length*2));
        _trainDirectionVertices.CopyTo(_trainDirectionUpload83);
        GL.BufferData(BufferTarget.ArrayBuffer, count * sizeof(float), _trainDirectionUpload83, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, count / 9);
        GL.BindVertexArray(vao); GL.BindBuffer(BufferTarget.ArrayBuffer,arrayBuffer);
        GL.BindTexture(TextureTarget.Texture2D,texture0);
        GL.ActiveTexture((TextureUnit)activeTexture); GL.UseProgram(program);
        GL.DepthMask(depthWrite);
        if (!depth) GL.Disable(EnableCap.DepthTest);
        if (!blend) GL.Disable(EnableCap.Blend);
        if (cull) GL.Enable(EnableCap.CullFace);
        GL.BlendFuncSeparate((BlendingFactorSrc)src,(BlendingFactorDest)dst,
            (BlendingFactorSrc)srcAlpha,(BlendingFactorDest)dstAlpha);
    }

    private float[] _trainDirectionUpload83=Array.Empty<float>();
    private void EnsureTrainDirectionMarkerGl()
    {
        if (_trainDirectionShader is not null) return;
        string path = Path.Combine(AppContext.BaseDirectory, "ui", "hud_junction_arrow_on.png");
        if (!File.Exists(path)) return;
        using var stream = File.OpenRead(path);
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        _trainDirectionTexture = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, _trainDirectionTexture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, image.Width, image.Height, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _trainDirectionShader = new Shader("""
            #version 430 core
            layout(location=0) in vec3 aPos;
            layout(location=1) in vec2 aUv;
            layout(location=2) in vec4 aColor;
            uniform mat4 uViewProj;
            out vec2 vUv; out vec4 vColor;
            void main(){gl_Position=uViewProj*vec4(aPos,1);vUv=aUv;vColor=aColor;}
            """, """
            #version 430 core
            in vec2 vUv; in vec4 vColor; uniform sampler2D uTexture;
            out vec4 fragColor;
            void main(){fragColor=texture(uTexture,vUv)*vColor;}
            """);
        _trainDirectionVao = GL.GenVertexArray(); _trainDirectionVbo = GL.GenBuffer();
        GL.BindVertexArray(_trainDirectionVao); GL.BindBuffer(BufferTarget.ArrayBuffer, _trainDirectionVbo);
        GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0,3,VertexAttribPointerType.Float,false,36,0);
        GL.EnableVertexAttribArray(1); GL.VertexAttribPointer(1,2,VertexAttribPointerType.Float,false,36,12);
        GL.EnableVertexAttribArray(2); GL.VertexAttribPointer(2,4,VertexAttribPointerType.Float,false,36,20);
        GL.BindVertexArray(0);
    }

    private void DisposeTrainDirectionMarkers()
    {
        DisposeDerailMarkers();
        _trainDirectionCommandDeadlines.Clear(); _trainDirectionVertices.Clear();
        _trainDirectionShader?.Dispose(); _trainDirectionShader = null;
        if (_trainDirectionVbo != 0) GL.DeleteBuffer(_trainDirectionVbo);
        if (_trainDirectionVao != 0) GL.DeleteVertexArray(_trainDirectionVao);
        if (_trainDirectionTexture != 0) GL.DeleteTexture(_trainDirectionTexture);
        _trainDirectionVbo = _trainDirectionVao = _trainDirectionTexture = 0;
    }
}

internal static class TrainDirectionMarkerGeometry
{
    // Native 0x529ea0 negates scene-camera+250 and uses point transform121f64.
    // Cached original before/after camera snapshots prove that field is the
    // backward basis row, so its negation is the camera's forward direction.
    internal static Vector3 ViewInBody(Vector3 forward,Matrix4 body)
        => NativeVehicleRenderPlacement.ToNative(Vector4.TransformRow(
            new Vector4(forward,1),Matrix4.Invert(body)).Xyz);

    internal static float Opacity(float deadline, float now)
        => float.IsFinite(deadline) && float.IsFinite(now)
            ? Math.Clamp((deadline-now)*2f,0f,.5f) : 0f;

    // Native 0x529ea0 passes centre, two 2D half-axis vectors (0,1.25),
    // (+/-1.75,0), constrained native axis (0,1,0) to 0x28fd14.
    internal static Vector3[] Quad(bool forward, bool reversed, float front, float rear, Vector3 localBack)
    {
        bool frontEnd = forward != reversed;
        Vector3 centre = new(0,frontEnd ? 1.25f-front : rear-1.25f,6);
        Vector3 axis = Vector3.UnitY;
        Vector3 up = -Vector3.Cross(axis,localBack);
        float square = up.Y*up.Y+up.X*up.X+up.Z*up.Z;
        up *= square == 0 ? 0 : 1f/MathF.Sqrt(square);
        // Both colours face the actual control orientation. Colour selects an
        // endpoint; only controls+c reverses the texture's longitudinal axis.
        Vector3 halfWidth = axis*(reversed ? -1.75f : 1.75f), halfHeight = up*1.25f;
        return [centre-halfWidth-halfHeight,centre-halfWidth+halfHeight,
            centre+halfWidth+halfHeight,centre+halfWidth-halfHeight];
    }
}
