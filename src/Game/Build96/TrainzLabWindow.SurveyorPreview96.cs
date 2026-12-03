#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>build96 (plan 4.5): real 3D previews in the Surveyor object / track / train preview boxes. The selected asset's
/// own catalog meshes (object resource pieces, spline segment mesh or generated track, vehicle model parts) are drawn once
/// with their scene materials into an offscreen target of the original preview art size (240x180) and cached per asset.
/// The original "downloading preview" art shows while one is queued; "no preview available" when nothing can be drawn.</summary>
public sealed partial class TrainzLabWindow
{
    private const int SvPreviewW96 = 240, SvPreviewH96 = 180, SvPreviewCache96 = 48;
    private readonly Dictionary<string, UiImage?> _svPreviews96 = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _svPreviewOrder96 = new();
    private readonly List<(string Name, char Kind, SurveyorNativeKuid Kuid)> _svPreviewQueue96 = new();
    private Shader? _svPreviewShader96;

    private string? SurveyorPreviewName96(SurveyorEditorDesktop desktop, string com) => SurveyorPreviewName97f11(desktop, com); // build97-fix11
    private string? SurveyorPreviewNameCached96(SurveyorEditorDesktop desktop, string com)
    {
        if (desktop.PreviewAsset96(com) is not { } kuid) return null;
        char kind = com == "VTRN" ? 't' : com == "VTRK" && desktop.TrackMode96 == 0 || com == "VOBJ" && desktop.SplineMode96 ? 's' : 'o'; // build97-fix10
        string name = FormattableString.Invariant($"sv96p:{kind}:{kuid.User}:{kuid.Content}");
        if (_svPreviews96.TryGetValue(name, out var image)) return image is null ? null : name;
        if (!_svPreviewQueue96.Any(q => q.Name == name)) _svPreviewQueue96.Add((name, kind, kuid));
        return "hud_sv96_details_downloadingpreview.png";
    }
    private UiImage? SurveyorPreviewImage96(string name) => SurveyorPreviewImage97f11(name) ?? (_svPreviews96.TryGetValue(name, out var image) ? image : null);

    /// <summary>Update phase (outside any UI batch): draws at most one queued preview per frame.</summary>
    private void RenderSurveyorPreviews96()
    {
        RenderSurveyorPreview97f11(); // build97-fix11: the original live viewer
        if (_svPreviewQueue96.Count == 0) return;
        var (name, kind, kuid) = _svPreviewQueue96[0]; _svPreviewQueue96.RemoveAt(0);
        if (_surveyorEditor90 is not { } editor || _svPreviews96.ContainsKey(name)) return;
        UiImage? image = null;
        try { image = RenderSurveyorPreview96(editor, name, kind, kuid); }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException or NotSupportedException or ArgumentException or KeyNotFoundException or IndexOutOfRangeException)
        { DebugLog.Add(DebugSeverity.Warning, "surveyor96", "Preview " + name + " unavailable: " + error.Message); }
        _svPreviews96[name] = image; _svPreviewOrder96.AddLast(name);
        while (_svPreviewOrder96.Count > SvPreviewCache96)
        {
            string old = _svPreviewOrder96.First!.Value; _svPreviewOrder96.RemoveFirst();
            if (_svPreviews96.Remove(old, out var gone)) gone?.Dispose();
        }
    }

    private static bool UseBridgeGuide97f11(SplineAssetInfo spline) =>
        spline.Class is "bridge" or "road-bridge" || spline.SourceType == "bridge" || spline.CarriedTrackContent.HasValue;

    private static void BindSurveyorPreviewLighting98(Shader shader, SceneMaterial? material)
    {
        var lighting = material?.ClassicLighting98;
        shader.SetVector3("uMatAmbient", lighting?.Ambient ?? Vector3.One);
        shader.SetVector3("uMatDiffuse", lighting is not null && material is not null ? material.BaseColor.Xyz : Vector3.One);
        shader.SetVector3("uMatEmissive", lighting?.Emissive ?? Vector3.Zero);
    }

    private readonly record struct PreviewPart96(float[] Vertices, uint[] Indices, int Material, Matrix4 Model,
        Vector3 Min, Vector3 Max, int TracksideBumpMesh = -1, float[]? GeneratedTangents = null);

    private static Mesh CreateSurveyorPreviewMesh98(Scene scene, PreviewPart96 part)
        => scene.CreateTracksideBumpPreview98(part.TracksideBumpMesh) ??
            Mesh.CreateSplineSurface98(part.Vertices, part.Indices, part.GeneratedTangents);

    private static void BindSurveyorPreviewBump98(Shader shader, PreviewPart96 part, SceneMaterial material,
        Vector3 eye, Vector3 ambient, Vector3 diffuse)
    {
        if ((part.TracksideBumpMesh >= 0 || part.GeneratedTangents is not null) && material.StockBump98 is { } bump)
        {
            StockBumpShader98.BindSamplers(shader);
            shader.SetVector3("uCameraPos", eye);
            shader.SetVector3("uSunSpecular", diffuse);
            bump.Bind(shader, ambient, diffuse);
        }
        else shader.SetInt("uBumpMode98", 0);
    }

    private static List<PreviewPart96>? SurveyorPreviewParts96(SurveyorEditorSession editor, char kind, SurveyorNativeKuid kuid, bool catalogueViewer = false)
    {
        var meshes = editor.ActualScene96.Assets.Meshes; var parts = new List<PreviewPart96>();
        void Catalog(int id, Matrix4 model)
        {
            if (id < 0 || id >= meshes.Count) return;
            var m = meshes[id]; parts.Add(new(m.Vertices, m.Indices, m.MaterialId, model, m.AabbMin, m.AabbMax));
        }
        switch (kind)
        {
            case 'o':
                if (editor.Resource96(kuid) is not { } resource) return null;
                for (int index = 0; index < resource.Pieces.Count; index++)
                {
                    var piece = resource.Pieces[index];
                    if (piece.Night) continue;
                    if (editor.ActualScene96.Assets.LocalAddons98.ClassicDetailMeshes98.TryGetValue(piece.MeshId, out var detail) &&
                        !detail.Part.Includes(detail.Detail.PreviewLevel)) continue;
                    Matrix4 pose = Matrix4.Identity;
                    if (resource.PreviewBindPose98 && resource.AnimatedParts97f11?[index] is { } part)
                        pose = part.Draw(pose, 0);
                    parts.Add(new(piece.Mesh.Vertices, piece.Mesh.Indices, piece.Mesh.MaterialId,
                        pose, piece.Mesh.AabbMin, piece.Mesh.AabbMax,
                        editor.ActualScene96.Assets.LocalAddons98.ClassicTracksideBump98.ContainsKey(piece.MeshId)
                            ? piece.MeshId : -1));
                }
                break;
            case 't':
                if (editor.TrainModel96(kuid) is not { } model) return null;
                foreach (var p in model.Parts)
                    Catalog(p.MeshId, p.BoneMatrix * Matrix4.CreateRotationY(MathHelper.DegreesToRadians(p.YawDeg)) * Matrix4.CreateTranslation(p.Offset));
                break;
            default:
                if (editor.SplineAsset96(kuid) is not { } spline) return null;
                if (catalogueViewer && spline.Meshes.Count > 0)
                {
                    // ANG1 IView3D 0x66a858 calls the spline's preview-mesh getter.
                    // Legacy TrackSpec 0x5b1540 resolves the primary authored mesh.
                    // Each source file can have multiple imported material parts.
                    string file = spline.Meshes[0].File;
                    foreach (var part in spline.Meshes)
                        if (string.Equals(part.File, file, StringComparison.OrdinalIgnoreCase))
                            Catalog(part.MeshId, Matrix4.Identity);
                }
                if (parts.Count == 0 && spline.ChunkyTrack is { } profile) GeneratedTrack96(parts, profile);
                else if (parts.Count == 0 && spline.Meshes.Count > 0) Catalog(spline.Meshes[0].MeshId, Matrix4.Identity);
                break;
        }
        return parts;
    }

    /// <summary>A straight 14 m piece of the original generated (ChunkyTrack) track, native (east, north, height) to GL.</summary>
    private static void GeneratedTrack96(List<PreviewPart96> parts, SourceChunkyTrackProfile profile)
    {
        const float length = 14f;
        var curve = NativeRailCurve.FromHermite(Vector3.Zero, new(length, 0, 0), new(length, 0, 0), new(length, 0, 0));
        var g = NativeChunkyTrack.Generate(curve, curve.Length, profile.Period, profile.Profile, null, profile.BumpBallast98);
        void Add(NativeChunkyTrack.Surface s, int material)
        {
            var src = s.Vertices; var v = (float[])src.Clone();
            Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
            for (int i = 0; i + 7 < v.Length; i += 8)
            {
                var p = new Vector3(src[i] + g.Origin.X, src[i + 2] + g.Origin.Z, -(src[i + 1] + g.Origin.Y));
                v[i] = p.X; v[i + 1] = p.Y; v[i + 2] = p.Z; v[i + 3] = src[i + 3]; v[i + 4] = src[i + 5]; v[i + 5] = -src[i + 4];
                min = Vector3.ComponentMin(min, p); max = Vector3.ComponentMax(max, p);
            }
            if (s.Indices.Length > 0) parts.Add(new(v, (uint[])s.Indices.Clone(), material, Matrix4.Identity, min, max,
                GeneratedTangents: s.WorldTangents98()));
        }
        Add(g.Ballast, profile.BallastMaterialId); Add(g.Rails, profile.RailMaterialId);
    }

    private UiImage? RenderSurveyorPreview96(SurveyorEditorSession editor, string name, char kind, SurveyorNativeKuid kuid)
    {
        var scene = editor.ActualScene96;
        var parts = SurveyorPreviewParts96(editor, kind, kuid, catalogueViewer: true);
        if (parts is null) return null;
        parts.RemoveAll(p => p.Material < 0 || p.Material >= scene.Materials.Count || p.Indices.Length == 0 || p.Vertices.Length < 8);
        // Some models park hidden parts far below the body (e.g. a wagon part at y = -49 m): they are never seen in the
        // world and must not shrink the preview.
        parts.RemoveAll(p => PartTop96(p) < -10f);
        if (parts.Count == 0) return null;

        // Frame the whole model: bounds of the actual transformed vertices (catalog boxes are not always in GL space).
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (var p in parts)
        {
            var v = p.Vertices; int step = Math.Max(1, v.Length / 8 / 20000) * 8;
            for (int i = 0; i + 2 < v.Length; i += step)
            {
                var w = Vector3.TransformPosition(new Vector3(v[i], v[i + 1], v[i + 2]), p.Model);
                if (!float.IsFinite(w.X + w.Y + w.Z)) continue;
                min = Vector3.ComponentMin(min, w); max = Vector3.ComponentMax(max, w);
            }
        }
        if (!float.IsFinite(min.X + min.Y + min.Z + max.X + max.Y + max.Z)) return null;
        var centre = (min + max) * .5f; float radius = MathF.Max(.25f, (max - min).Length * .5f);
        float fov = MathHelper.DegreesToRadians(30f), distance = radius / MathF.Sin(fov * .5f) * 1.04f;
        float yaw = MathHelper.DegreesToRadians(kind == 't' ? 62f : 35f), pitch = MathHelper.DegreesToRadians(kind == 's' ? 30f : 22f);
        var toEye = new Vector3(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(yaw));
        var view = Matrix4.LookAt(centre + toEye * distance, centre, Vector3.UnitY);
        var projection = Matrix4.CreatePerspectiveFieldOfView(fov, SvPreviewW96 / (float)SvPreviewH96, MathF.Max(.02f, distance - radius * 1.6f), distance + radius * 1.6f);
        // UI images are top-down: draw the target upside down (and flip the winding to match).
        var viewProj = view * projection * Matrix4.CreateScale(1, -1, 1);
        var light = Vector3.Normalize(toEye + new Vector3(0, 1.3f, 0) + Vector3.Cross(Vector3.UnitY, toEye) * .6f);

        var shader = _svPreviewShader96 ??= RailyardShader.Create();
        int previousFbo = GL.GetInteger(GetPName.FramebufferBinding);
        int[] viewport = new int[4]; GL.GetInteger(GetPName.Viewport, viewport);
        float[] clear = new float[4]; GL.GetFloat(GetPName.ColorClearValue, clear);
        bool depthTest = GL.IsEnabled(EnableCap.DepthTest), cull = GL.IsEnabled(EnableCap.CullFace), blend = GL.IsEnabled(EnableCap.Blend), scissor = GL.IsEnabled(EnableCap.ScissorTest);
        bool depthMask = GL.GetBoolean(GetPName.DepthWritemask);
        int frontFace = GL.GetInteger(GetPName.FrontFace), program = GL.GetInteger(GetPName.CurrentProgram), vao = GL.GetInteger(GetPName.VertexArrayBinding);
        int srcRgb = GL.GetInteger(GetPName.BlendSrcRgb), dstRgb = GL.GetInteger(GetPName.BlendDstRgb), srcA = GL.GetInteger(GetPName.BlendSrcAlpha), dstA = GL.GetInteger(GetPName.BlendDstAlpha);
        int activeTexture = GL.GetInteger(GetPName.ActiveTexture);
        GL.ActiveTexture(TextureUnit.Texture0); int texture0 = GL.GetInteger(GetPName.TextureBinding2D);
        int fbo = 0, depth = 0, colour = 0; bool kept = false; var created = new List<Mesh>();
        try
        {
            colour = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, colour);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, SvPreviewW96, SvPreviewH96, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            depth = GL.GenRenderbuffer();
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, depth);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.DepthComponent24, SvPreviewW96, SvPreviewH96);
            fbo = GL.GenFramebuffer();
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
            GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, colour, 0);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, depth);
            if (GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != FramebufferErrorCode.FramebufferComplete)
                throw new InvalidOperationException("Preview target is incomplete.");
            GL.Viewport(0, 0, SvPreviewW96, SvPreviewH96);
            GL.Disable(EnableCap.ScissorTest);
            // Backdrop = the original preview art's blue-grey.
            GL.ClearColor(.27f, .33f, .36f, 1f); GL.DepthMask(true); GL.Enable(EnableCap.DepthTest);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            GL.FrontFace(FrontFaceDirection.Cw);
            shader.Use();
            shader.SetMatrix("uViewProj", viewProj);
            shader.SetVector3("uLightDir", light);
            shader.SetVector3("uAmbient", new Vector3(.26f));
            shader.SetVector3("uParallelAmbient", new Vector3(.15f));
            shader.SetVector3("uParallelDiffuse", new Vector3(.3f));
            shader.SetInt("uTexture", 0);
            foreach (bool blended in new[] { false, true })
                foreach (var p in parts)
                {
                    var material = scene.Materials[p.Material];
                    if (material.Blend != blended) continue;
                    var mesh = CreateSurveyorPreviewMesh98(scene, p); created.Add(mesh);
                    shader.SetMatrix("uModel", p.Model);
                    BindSurveyorPreviewLighting98(shader, material);
                    BindSurveyorPreviewBump98(shader, p, material, centre + toEye * distance,
                        new Vector3(.15f), new Vector3(.3f));
                    shader.SetFloat("uOpacity", material.Blend ? Math.Clamp(material.BaseColor.W, .05f, 1f) : 1f);
                    shader.SetInt("uHasTexture", material.Texture is null ? 0 : 1);
                    shader.SetInt("uTextureAlphaIsOpacity", material.TextureAlphaIsOpacity ? 1 : 0);
                    shader.SetInt("uAlphaCut", material.AlphaCut ? 1 : 0);
                    material.Texture?.Bind(TextureUnit.Texture0);
                    if (blended) { GL.Enable(EnableCap.Blend); GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha); GL.DepthMask(false); }
                    else { GL.Disable(EnableCap.Blend); GL.DepthMask(true); }
                    if (material.DoubleSided) GL.Disable(EnableCap.CullFace); else GL.Enable(EnableCap.CullFace);
                    mesh.Draw();
                }
            kept = true;
            return new UiImage(colour, SvPreviewW96, SvPreviewH96, "memory:" + name);
        }
        finally
        {
            foreach (var mesh in created) mesh.Dispose();
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, previousFbo);
            if (fbo != 0) GL.DeleteFramebuffer(fbo);
            if (depth != 0) GL.DeleteRenderbuffer(depth);
            if (!kept && colour != 0) GL.DeleteTexture(colour);
            GL.Viewport(viewport[0], viewport[1], viewport[2], viewport[3]);
            GL.ClearColor(clear[0], clear[1], clear[2], clear[3]);
            Toggle96(EnableCap.DepthTest, depthTest); Toggle96(EnableCap.CullFace, cull); Toggle96(EnableCap.Blend, blend); Toggle96(EnableCap.ScissorTest, scissor);
            GL.DepthMask(depthMask); GL.FrontFace((FrontFaceDirection)frontFace);
            GL.BlendFuncSeparate((BlendingFactorSrc)srcRgb, (BlendingFactorDest)dstRgb, (BlendingFactorSrc)srcA, (BlendingFactorDest)dstA);
            GL.UseProgram(program); GL.BindVertexArray(vao);
            GL.ActiveTexture(TextureUnit.Texture0); GL.BindTexture(TextureTarget.Texture2D, texture0);
            GL.ActiveTexture((TextureUnit)activeTexture);
        }
    }
    private static void Toggle96(EnableCap cap, bool on) { if (on) GL.Enable(cap); else GL.Disable(cap); }
    private static float PartTop96(PreviewPart96 p)
    {
        float top = float.NegativeInfinity; var v = p.Vertices; int step = Math.Max(1, v.Length / 8 / 4000) * 8;
        for (int i = 0; i + 2 < v.Length; i += step) top = MathF.Max(top, Vector3.TransformPosition(new Vector3(v[i], v[i + 1], v[i + 2]), p.Model).Y);
        return top;
    }
}
#endif
