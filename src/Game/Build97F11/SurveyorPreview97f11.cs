#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    /// <summary>build97-fix11 (user: "the 3d preview is wrong, and needs to fill the preview window correctly"): the
    /// original Surveyor viewer is IView3D in libtrainz_ang1gs. Draw 0x66cc9c sets the 3-D viewport to the whole obox, under
    /// a 1-unit border; camera 0x66a22c; bounds 0x66a858; drag 0x669f68; release 0x66a110; wheel 0x66a094. See
    /// fix11-delivery-20261123/PREVIEW-ORIGINAL.md for the decoded words and the screenshot check.</summary>
    public sealed partial class SurveyorEditorDesktop
    {
        /// <summary>Half of the 6205 texel under the obox (measured (53,89,103)) times the border's 0.5 grey.</summary>
        internal const uint PreviewBorder97f11 = 0x1b2d34ffu;
        internal const float PreviewStartYaw97f11 = -0.75f;   // 0x66a22c: 0xbf400000 while the reset counter runs
        internal const float PreviewStartPitch97f11 = 0.44f;  // 0x66acc4: literal 0x3ee147ae, used times pi
        internal float PreviewYaw97f11 = PreviewStartYaw97f11, PreviewPitch97f11 = PreviewStartPitch97f11, PreviewZoom97f11 = 1f;
        internal bool PreviewStopped97f11;
        /// <summary>The obox in pixels, written by the layout whenever the panel shows a viewer.</summary>
        internal (float X, float Y, float W, float H)? PreviewBox97f11 { get; private set; }
        private bool _previewDrag97f11, _previewClick97f11;
        private float _previewX97f11, _previewY97f11;
        internal bool PreviewDragging97f11 => _previewDrag97f11;

        internal void ResetPreview97f11()
        {
            PreviewYaw97f11 = PreviewStartYaw97f11; PreviewPitch97f11 = PreviewStartPitch97f11;
            PreviewZoom97f11 = 1f; PreviewStopped97f11 = false;
        }

        private void BeginPreviewDrag97f11()
        {
            _previewDrag97f11 = true; _previewClick97f11 = true;
            _previewX97f11 = _pointerX97f11; _previewY97f11 = _pointerY97f11;
        }

        /// <summary>0x669f68, primary button without modifier: yaw and pitch change by -0.01 per pointer unit (literal
        /// 0x67a088), pitch is clamped to [0, 1], and any movement ends the click and stops the automatic turn.</summary>
        private bool PreviewDragMove97f11(float x, float y)
        {
            if (!_previewDrag97f11) return false;
            float dx = MathF.Round(x - _previewX97f11), dy = MathF.Round(y - _previewY97f11);
            if (dx == 0 && dy == 0) return true;
            _previewX97f11 += dx; _previewY97f11 += dy;
            _previewClick97f11 = false;
            PreviewYaw97f11 = (PreviewYaw97f11 + dx * -0.01f) % MathF.Tau;
            PreviewPitch97f11 = Math.Clamp(PreviewPitch97f11 + dy * -0.01f, 0f, 1f);
            PreviewStopped97f11 = true;
            return true;
        }

        /// <summary>0x66a110: a press released without movement toggles the automatic turn.</summary>
        private bool PreviewDragUp97f11()
        {
            if (!_previewDrag97f11) return false;
            _previewDrag97f11 = false;
            if (_previewClick97f11) PreviewStopped97f11 = !PreviewStopped97f11;
            _previewClick97f11 = false;
            return true;
        }

        /// <summary>0x66a094: distance += wheel x base x 0.2, clamped to 0.5..4 times the base distance.</summary>
        private bool PreviewWheel97f11(float x, float y, float steps)
        {
            if (PreviewBox97f11 is not { } b || x < b.X || y < b.Y || x >= b.X + b.W || y >= b.Y + b.H) return false;
            PreviewZoom97f11 = Math.Clamp(PreviewZoom97f11 + steps * 0.2f, 0.5f, 4f);
            return true;
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private const string SvLiveName97f11 = "sv96p:live97f11";
        // Texel of the obox texture (-1:6205, the panel art) under the viewer, measured from the original captures:
        // top (38,63,103) = T x (0.7,0.7,1.0) and bottom (21,79,41) = T x (0.4,0.9,0.4) give T = (53,89,103).
        private static readonly Vector3 SvLiveBase97f11 = new(53f / 255f, 89f / 255f, 103f / 255f);
        // 0x66cc9c vertex colours: (0.7,0.7,1.0) along the top edge, (0.4,0.9,0.4) along the bottom (0x67d6d8..e0).
        private static readonly Vector3 SvLiveTop97f11 = SvLiveBase97f11 * new Vector3(.7f, .7f, 1f);
        private static readonly Vector3 SvLiveBottom97f11 = SvLiveBase97f11 * new Vector3(.4f, .9f, .4f);
        private (char Kind, SurveyorNativeKuid Kuid)? _svLiveWanted97f11, _svLiveLoaded97f11;
        private bool _svLiveLoadedValid97f11, _svLiveFailed97f11;
        private readonly List<(Mesh Mesh, PreviewPart96 Part)> _svLiveMeshes97f11 = new();
        private Scene? _svLiveScene97f11;
        private Vector3 _svLiveCentre97f11;
        private float _svLiveDistance97f11;
        private Mesh? _svLiveBackdrop97f11;
        private int _svLiveFbo97f11, _svLiveDepth97f11, _svLiveW97f11, _svLiveH97f11;
        private UiImage? _svLiveImage97f11;
        private long _svLiveTicks97f11;

        /// <summary>The five installed assets with the "previewscale" tag (Base.ja, all 0x3fcccccd = 1.6).</summary>
        private static float PreviewScale97f11(SurveyorNativeKuid kuid) => (kuid.User, kuid.Content) switch
        {
            (30501, 1013) or (-3, 10124) or (-1, 6132) or (-1, 6131) or (-3, 10190) => 1.6f,
            _ => 1f
        };

        private string SurveyorPreviewName97f11(SurveyorEditorDesktop desktop, string com)
        {
            char kind = com == "VTRN" ? 't' : com == "VTRK" && desktop.TrackMode96 == 0 || com == "VOBJ" && desktop.SplineMode96 ? 's' : 'o';
            _svLiveWanted97f11 = desktop.PreviewAsset96(com) is { } kuid ? (kind, kuid) : null;
            if (_svLiveWanted97f11 is null) return SvLiveName97f11 + "|hud_sv93_details_nopreview.png";
            if (!_svLiveLoadedValid97f11 || !Equals(_svLiveLoaded97f11, _svLiveWanted97f11))
                return SvLiveName97f11 + "|hud_sv96_details_downloadingpreview.png";
            return _svLiveFailed97f11 ? SvLiveName97f11 + "|hud_sv93_details_nopreview.png" : SvLiveName97f11;
        }

        private UiImage? SurveyorPreviewImage97f11(string name) => name == SvLiveName97f11 ? _svLiveImage97f11 : null;

        private void ClearSurveyorLivePreview97f11()
        {
            foreach (var item in _svLiveMeshes97f11) item.Mesh.Dispose();
            _svLiveMeshes97f11.Clear();
            _svLiveWanted97f11 = _svLiveLoaded97f11 = null; _svLiveLoadedValid97f11 = _svLiveFailed97f11 = false; _svLiveScene97f11 = null;
            _svLiveImage97f11?.Dispose(); _svLiveImage97f11 = null;
            if (_svLiveFbo97f11 != 0) GL.DeleteFramebuffer(_svLiveFbo97f11);
            if (_svLiveDepth97f11 != 0) GL.DeleteRenderbuffer(_svLiveDepth97f11);
            _svLiveFbo97f11 = _svLiveDepth97f11 = _svLiveW97f11 = _svLiveH97f11 = 0;
            _svLiveBackdrop97f11?.Dispose(); _svLiveBackdrop97f11 = null;
            _svLiveTicks97f11 = 0;
        }

        /// <summary>0x66a858: the viewer looks at the bounding-box centre from 3.5 x half of the largest box extent (times
        /// previewscale); a newly selected asset restarts at yaw -0.75, pitch 0.44, base distance and automatic turn.</summary>
        private void LoadSurveyorLivePreview97f11(SurveyorEditorSession editor, SurveyorEditorDesktop desktop)
        {
            foreach (var item in _svLiveMeshes97f11) item.Mesh.Dispose();
            _svLiveMeshes97f11.Clear();
            var scene = editor.ActualScene96;
            _svLiveLoaded97f11 = _svLiveWanted97f11; _svLiveLoadedValid97f11 = true; _svLiveScene97f11 = scene; _svLiveFailed97f11 = true;
            desktop.ResetPreview97f11();
            if (_svLiveWanted97f11 is not { } wanted) return;
            List<PreviewPart96>? parts = null;
            try { parts = SurveyorPreviewParts96(editor, wanted.Kind, wanted.Kuid, catalogueViewer: true); }
            catch (Exception error) when (error is InvalidOperationException or InvalidDataException or NotSupportedException or ArgumentException or KeyNotFoundException or IndexOutOfRangeException)
            { DebugLog.Add(DebugSeverity.Warning, "surveyor97f11", "Preview unavailable: " + error.Message); }
            if (parts is null) return;
            parts.RemoveAll(p => p.Material < 0 || p.Material >= scene.Materials.Count || p.Indices.Length == 0 || p.Vertices.Length < 8);
            // Hidden parts parked far below the body are never seen and stay out of the bounds (build96).
            parts.RemoveAll(p => PartTop96(p) < -10f);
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
            if (parts.Count == 0 || !float.IsFinite(min.X + min.Y + min.Z + max.X + max.Y + max.Z)) return;
            foreach (var p in parts)
                _svLiveMeshes97f11.Add((CreateSurveyorPreviewMesh98(scene, p), p));
            var size = max - min;
            _svLiveCentre97f11 = (min + max) * .5f;
            float half = MathF.Max(size.X, MathF.Max(size.Y, size.Z)) * .5f * PreviewScale97f11(wanted.Kuid);
            _svLiveDistance97f11 = half > 0 ? half : .05f;
            _svLiveFailed97f11 = false;
        }

        private void EnsureSurveyorLiveTarget97f11(int width, int height)
        {
            if (_svLiveFbo97f11 != 0 && _svLiveW97f11 == width && _svLiveH97f11 == height) return;
            _svLiveImage97f11?.Dispose(); _svLiveImage97f11 = null;
            if (_svLiveFbo97f11 != 0) GL.DeleteFramebuffer(_svLiveFbo97f11);
            if (_svLiveDepth97f11 != 0) GL.DeleteRenderbuffer(_svLiveDepth97f11);
            _svLiveFbo97f11 = _svLiveDepth97f11 = 0;
            int colour = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, colour);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, width, height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            _svLiveImage97f11 = new UiImage(colour, width, height, "memory:" + SvLiveName97f11);
            _svLiveDepth97f11 = GL.GenRenderbuffer();
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _svLiveDepth97f11);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.DepthComponent24, width, height);
            _svLiveFbo97f11 = GL.GenFramebuffer();
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, _svLiveFbo97f11);
            GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, colour, 0);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _svLiveDepth97f11);
            if (GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != FramebufferErrorCode.FramebufferComplete)
                throw new InvalidOperationException("Surveyor viewer target is incomplete.");
            _svLiveW97f11 = width; _svLiveH97f11 = height;
        }

        /// <summary>Update phase, outside the UI batch: one live frame of the original viewer each frame it is shown.</summary>
        private void RenderSurveyorPreview97f11()
        {
            long now = Stopwatch.GetTimestamp();
            float elapsed = _svLiveTicks97f11 == 0 ? 0f : (float)((now - _svLiveTicks97f11) / (double)Stopwatch.Frequency);
            _svLiveTicks97f11 = now;
            if (_shellState != ShellStateKind.Surveyor || _surveyorDesktop90 is not { } desktop || _surveyorEditor90 is not { } editor ||
                desktop.PreviewBox97f11 is not { } box) return;
            int width = Math.Clamp((int)MathF.Round(box.W * _ui.Scale), 8, 2048);
            int height = Math.Clamp((int)MathF.Round(box.H * _ui.Scale), 8, 2048);
            var scene = editor.ActualScene96;
            try
            {
                if (!_svLiveLoadedValid97f11 || !Equals(_svLiveLoaded97f11, _svLiveWanted97f11) || !ReferenceEquals(_svLiveScene97f11, scene))
                    LoadSurveyorLivePreview97f11(editor, desktop);
                // 0x66a22c: yaw advances by the elapsed seconds unless a drag owns the view or a tap stopped it.
                if (!desktop.PreviewDragging97f11 && !desktop.PreviewStopped97f11)
                    desktop.PreviewYaw97f11 = (desktop.PreviewYaw97f11 + elapsed) % MathF.Tau;
                DrawSurveyorLivePreview97f11(desktop, scene, width, height);
            }
            catch (Exception error) when (error is InvalidOperationException or InvalidDataException or NotSupportedException or ArgumentException or KeyNotFoundException or IndexOutOfRangeException)
            {
                DebugLog.Add(DebugSeverity.Warning, "surveyor97f11", "Viewer frame failed: " + error.Message);
                _svLiveFailed97f11 = true;
            }
        }

        private void DrawSurveyorLivePreview97f11(SurveyorEditorDesktop desktop, Scene scene, int width, int height)
        {
            int previousFbo = GL.GetInteger(GetPName.FramebufferBinding);
            int[] viewport = new int[4]; GL.GetInteger(GetPName.Viewport, viewport);
            float[] clear = new float[4]; GL.GetFloat(GetPName.ColorClearValue, clear);
            bool depthTest = GL.IsEnabled(EnableCap.DepthTest), cull = GL.IsEnabled(EnableCap.CullFace), blend = GL.IsEnabled(EnableCap.Blend), scissor = GL.IsEnabled(EnableCap.ScissorTest);
            bool depthMask = GL.GetBoolean(GetPName.DepthWritemask);
            int frontFace = GL.GetInteger(GetPName.FrontFace), program = GL.GetInteger(GetPName.CurrentProgram), vao = GL.GetInteger(GetPName.VertexArrayBinding);
            int srcRgb = GL.GetInteger(GetPName.BlendSrcRgb), dstRgb = GL.GetInteger(GetPName.BlendDstRgb), srcA = GL.GetInteger(GetPName.BlendSrcAlpha), dstA = GL.GetInteger(GetPName.BlendDstAlpha);
            int activeTexture = GL.GetInteger(GetPName.ActiveTexture);
            GL.ActiveTexture(TextureUnit.Texture0); int texture0 = GL.GetInteger(GetPName.TextureBinding2D);
            try
            {
                EnsureSurveyorLiveTarget97f11(width, height);
                GL.BindFramebuffer(FramebufferTarget.Framebuffer, _svLiveFbo97f11);
                GL.Viewport(0, 0, width, height);
                GL.Disable(EnableCap.ScissorTest);
                GL.DepthMask(true);
                GL.ClearColor(SvLiveBottom97f11.X, SvLiveBottom97f11.Y, SvLiveBottom97f11.Z, 1f);
                GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
                var shader = _svPreviewShader96 ??= RailyardShader.Create();
                shader.Use();
                shader.SetInt("uTexture", 0);
                BindSurveyorPreviewLighting98(shader, null);
                shader.SetInt("uBumpMode98", 0);
                // Backdrop: the shader's per-vertex light term interpolates linearly, so a unit normal on the top edge and a
                // zero normal on the bottom edge give exactly the original two-colour vertical blend (colour = 2 x light).
                GL.Disable(EnableCap.DepthTest); GL.Disable(EnableCap.CullFace); GL.Disable(EnableCap.Blend);
                shader.SetMatrix("uViewProj", Matrix4.Identity); shader.SetMatrix("uModel", Matrix4.Identity);
                shader.SetVector3("uLightDir", Vector3.UnitY);
                shader.SetVector3("uAmbient", SvLiveBottom97f11 * .5f); shader.SetVector3("uParallelAmbient", Vector3.Zero);
                shader.SetVector3("uParallelDiffuse", (SvLiveTop97f11 - SvLiveBottom97f11) * .5f);
                shader.SetFloat("uOpacity", 1f); shader.SetInt("uHasTexture", 0); shader.SetInt("uTextureAlphaIsOpacity", 0); shader.SetInt("uAlphaCut", 0);
                // UI images are top-down: the image's top edge is the target's first row (clip y = -1).
                _svLiveBackdrop97f11 ??= Mesh.Create(new float[]
                {
                    -1, -1, 0, 0, 1, 0, 0, 0,
                     1, -1, 0, 0, 1, 0, 1, 0,
                     1,  1, 0, 0, 0, 0, 1, 1,
                    -1,  1, 0, 0, 0, 0, 0, 1,
                }, new uint[] { 0, 1, 2, 0, 2, 3 }, 8, PrimitiveType.Triangles);
                _svLiveBackdrop97f11.Draw();
                if (_svLiveMeshes97f11.Count == 0) return;

                // 0x66a22c camera: yaw about the vertical (0xad2bf8), then pitch x pi about the camera's x axis (0xad2eb8);
                // eye = centre + 3.5 x distance x the third row (native z up; GL = (east, up, -north)).
                float yaw = desktop.PreviewYaw97f11, pitch = desktop.PreviewPitch97f11 * MathF.PI;
                float sy = MathF.Sin(yaw), cy = MathF.Cos(yaw), sp = MathF.Sin(pitch), cp = MathF.Cos(pitch);
                var toEye = new Vector3(sy * sp, cp, cy * sp);
                var up = new Vector3(-sy * cp, sp, -cy * cp);
                float distance = 3.5f * _svLiveDistance97f11 * desktop.PreviewZoom97f11;
                var view = Matrix4.LookAt(_svLiveCentre97f11 + toEye * distance, _svLiveCentre97f11, up);
                // Preview camera (0x9b07c0 -> 0x9b0108): frustum 0.265 x 0.195 at the 0.3 near plane, far 100000, not
                // corrected for the box aspect (the original image is drawn into the 128x112 box as rendered).
                var projection = Matrix4.CreatePerspectiveOffCenter(-.1325f, .1325f, -.0975f, .0975f, .3f, 100000f);
                var viewProj = view * projection * Matrix4.CreateScale(1, -1, 1);
                GL.Enable(EnableCap.DepthTest);
                GL.FrontFace(FrontFaceDirection.Cw);
                shader.SetMatrix("uViewProj", viewProj);
                // The light follows the camera axis (0x66a22c sets it from the camera's orientation).
                shader.SetVector3("uLightDir", toEye);
                // IView3D attaches the ParallelLight at +0xe4 to the preview model (0x66a858).
                // The AmbientLight at +0xe0 is not attached. The ParallelLight's RGB words
                // are 0x3e19999a for ambient and 0x3eb33333 for diffuse (0x66b6f8).
                shader.SetVector3("uAmbient", Vector3.Zero);
                shader.SetVector3("uParallelAmbient", new Vector3(.15f));
                shader.SetVector3("uParallelDiffuse", new Vector3(.35f));
                foreach (bool blended in new[] { false, true })
                    foreach (var (mesh, part) in _svLiveMeshes97f11)
                    {
                        if (part.Material < 0 || part.Material >= scene.Materials.Count) continue;
                        var material = scene.Materials[part.Material];
                        if (material.Blend != blended) continue;
                        shader.SetMatrix("uModel", part.Model);
                        BindSurveyorPreviewLighting98(shader, material);
                        BindSurveyorPreviewBump98(shader, part, material, _svLiveCentre97f11 + toEye * distance,
                            new Vector3(.15f), new Vector3(.35f));
                        shader.SetFloat("uOpacity", material.Blend ? Math.Clamp(material.BaseColor.W, .05f, 1f) : 1f);
                        shader.SetInt("uHasTexture", material.Texture is null ? 0 : 1);
                        shader.SetInt("uTextureAlphaIsOpacity", material.TextureAlphaIsOpacity ? 1 : 0);
                        shader.SetInt("uAlphaCut", material.AlphaCut ? 1 : 0);
                        material.Texture?.Bind(TextureUnit.Texture0);
                        // The destination alpha stays the backdrop's 1 so the UI never shows the panel through the model.
                        GL.Enable(EnableCap.Blend);
                        if (blended) { GL.BlendFuncSeparate(BlendingFactorSrc.SrcAlpha, BlendingFactorDest.OneMinusSrcAlpha, BlendingFactorSrc.Zero, BlendingFactorDest.One); GL.DepthMask(false); }
                        else { GL.BlendFuncSeparate(BlendingFactorSrc.One, BlendingFactorDest.Zero, BlendingFactorSrc.Zero, BlendingFactorDest.One); GL.DepthMask(true); }
                        if (material.DoubleSided) GL.Disable(EnableCap.CullFace); else GL.Enable(EnableCap.CullFace);
                        mesh.Draw();
                    }
            }
            finally
            {
                GL.BindFramebuffer(FramebufferTarget.Framebuffer, previousFbo);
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
    }
}
#endif
