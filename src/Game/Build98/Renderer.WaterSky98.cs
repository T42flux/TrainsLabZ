using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    // ANG1 0x1aa7ec–0x1aa804 gives SkyReflectionPort a 256-pixel cube.
    private const int WaterSkyFaceSize98 = 256;
    // Use the minimum enabled reflectionupdaterate admitted at 0x35a9b4.
    private const double WaterSkyRefreshSeconds98 = 1;
    private static readonly (Vector3 Forward, Vector3 Up)[] WaterSkyFaceViews98 =
    [
        (Vector3.UnitX, -Vector3.UnitY), (-Vector3.UnitX, -Vector3.UnitY),
        (Vector3.UnitY, Vector3.UnitZ), (-Vector3.UnitY, -Vector3.UnitZ),
        (Vector3.UnitZ, -Vector3.UnitY), (-Vector3.UnitZ, -Vector3.UnitY),
    ];

    private readonly int[] _waterSkyViewport98 = new int[4];
    private int _waterSkyCube98, _waterSkyFramebuffer98;
    private Scene? _waterSkyScene98;
    private (string Normal, string Storm, string Night) _waterSkyTextures98;
    private bool _waterSkyUnavailable98;
    private double _waterSkyRefreshAt98;

    private void UpdateWaterSky98(Scene scene, Camera camera, Frustum frustum)
    {
        if (StructuresOnly || _waterSkyUnavailable98 || scene.Assets.Water is null ||
            scene.WaterMeshes.Count == 0 || !SkyWeatherAssetsLoaded113 ||
            ResolveSkyTextures97f11() is not { } textures) return;

        double now = _waterTime.Elapsed.TotalSeconds;
        if (ReferenceEquals(scene, _waterSkyScene98) && textures == _waterSkyTextures98 &&
            now < _waterSkyRefreshAt98) return;

        bool visible = false;
        foreach (var batch in scene.WaterMeshes)
        {
            if (!scene.WaterBounds927.TryGetValue(batch.Mesh, out var bounds) ||
                frustum.IntersectsAabb(bounds.Min, bounds.Max))
            {
                visible = true;
                break;
            }
        }
        if (!visible) return;

        // The main sky pass follows immediately and establishes the ordinary draw state.
        var frame = CurrentSkyWeather113(camera);
        var projection = Matrix4.CreatePerspectiveFieldOfView(MathHelper.PiOver2, 1f, camera.Near, camera.Far);
        int savedDrawFramebuffer = GL.GetInteger(GetPName.FramebufferBinding);
        GL.GetInteger(GetPName.Viewport, _waterSkyViewport98);
        try
        {
            if (!EnsureWaterSkyCube98()) return;
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _waterSkyFramebuffer98);
            GL.Viewport(0, 0, WaterSkyFaceSize98, WaterSkyFaceSize98);
            SetBlend(false);
            GL.Disable(EnableCap.DepthTest);
            GL.DepthMask(false);
            GL.Disable(EnableCap.CullFace);
            PrepareSkyDome113(frame, textures);
            for (int i = 0; i < WaterSkyFaceViews98.Length; i++)
            {
                GL.FramebufferTexture2D(FramebufferTarget.DrawFramebuffer, FramebufferAttachment.ColorAttachment0,
                    WaterSkyFaceTarget98(i), _waterSkyCube98, 0);
                GL.Clear(ClearBufferMask.ColorBufferBit);
                var (forward, up) = WaterSkyFaceViews98[i];
                DrawSkyDome113(Matrix4.LookAt(Vector3.Zero, forward, up) * projection);
            }
            _waterSkyScene98 = scene;
            _waterSkyTextures98 = textures;
            _waterSkyRefreshAt98 = now + WaterSkyRefreshSeconds98;
        }
        finally
        {
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, savedDrawFramebuffer);
            GL.Viewport(_waterSkyViewport98[0], _waterSkyViewport98[1], _waterSkyViewport98[2], _waterSkyViewport98[3]);
            GL.BindVertexArray(0);
            GL.DepthMask(true);
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
            GL.ActiveTexture(TextureUnit.Texture0);
        }
    }

    private static TextureTarget WaterSkyFaceTarget98(int index)
        => (TextureTarget)((int)TextureTarget.TextureCubeMapPositiveX + index);

    private bool EnsureWaterSkyCube98()
    {
        if (_waterSkyCube98 != 0) return true;
        _waterSkyCube98 = GL.GenTexture();
        GL.ActiveTexture(TextureUnit.Texture2);
        GL.BindTexture(TextureTarget.TextureCubeMap, _waterSkyCube98);
        for (int i = 0; i < WaterSkyFaceViews98.Length; i++)
            GL.TexImage2D(WaterSkyFaceTarget98(i), 0, PixelInternalFormat.Rgba8,
                WaterSkyFaceSize98, WaterSkyFaceSize98, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
        GL.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureWrapR, (int)TextureWrapMode.ClampToEdge);
        GL.BindTexture(TextureTarget.TextureCubeMap, 0);

        _waterSkyFramebuffer98 = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _waterSkyFramebuffer98);
        GL.FramebufferTexture2D(FramebufferTarget.DrawFramebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.TextureCubeMapPositiveX, _waterSkyCube98, 0);
        var status = GL.CheckFramebufferStatus(FramebufferTarget.DrawFramebuffer);
        if (status == FramebufferErrorCode.FramebufferComplete) return true;

        _waterSkyUnavailable98 = true;
        DisposeWaterSky98();
        Console.WriteLine($"Water sky reflection framebuffer: {status}");
        return false;
    }

    private void BindWaterSky98(Scene scene)
    {
        bool available = ReferenceEquals(scene, _waterSkyScene98) && _waterSkyCube98 != 0;
        _waterShader!.SetInt("uSkyReflection98", 2);
        _waterShader.SetInt("uSkyReflectionAvailable98", available ? 1 : 0);
        GL.ActiveTexture(TextureUnit.Texture2);
        GL.BindTexture(TextureTarget.TextureCubeMap, available ? _waterSkyCube98 : 0);
    }

    private void DisposeWaterSky98()
    {
        if (_waterSkyFramebuffer98 != 0) GL.DeleteFramebuffer(_waterSkyFramebuffer98);
        if (_waterSkyCube98 != 0) GL.DeleteTexture(_waterSkyCube98);
        _waterSkyFramebuffer98 = _waterSkyCube98 = 0;
        _waterSkyScene98 = null;
    }
}
