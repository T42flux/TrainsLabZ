using OpenTK.Graphics.OpenGL4;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // GPU consumer check: real MSAA clear, resolve/magnification, then a native
    // UI pixel. Original visual fidelity requires separate image measurements.
    private void BuildVideoResolution74Scenario()
    {
        var rows = new List<object>();
        void Step(string name, Action action) => _shellSteps.Enqueue(new() { Name = name, Run = action });
        foreach (int height in new[] { 480, 600, 900, 1080, 1440 })
        foreach (float setting in new[] { 0f, .5f, 1f, 0f, 1f })
        {
            int h = height; float value = setting;
            Step($"resolution target {h} preset {value}", () =>
            {
                const int width = 1200;
                var settings = new ShellSettings { ResolutionScaling = value };
                float factor = settings.ResolutionScaleFactor(h);
                float expected = h <= 600 ? 1 : 1 - value * (h - 600) / h;
                using var target = new SceneResolutionTarget();
                target.Begin(width, h, factor);
                int[] viewport = new int[4]; GL.GetInteger(GetPName.Viewport, viewport);
                var expectedSize = SceneResolutionTarget.ScaledSize(width, h, expected);
                bool dims = viewport[2] == expectedSize.X && viewport[3] == expectedSize.Y;
                var complete = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
                GL.ClearColor(.125f, .375f, .625f, 1);
                GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
                target.Composite();
                byte[] world = new byte[4];
                GL.ReadPixels(8, 8, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, world);
                GL.Enable(EnableCap.ScissorTest); GL.Scissor(8, 8, 1, 1);
                GL.ClearColor(1, 0, 0, 1); GL.Clear(ClearBufferMask.ColorBufferBit);
                GL.Disable(EnableCap.ScissorTest);
                byte[] ui = new byte[4], neighbour = new byte[4];
                GL.ReadPixels(8, 8, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, ui);
                GL.ReadPixels(9, 8, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, neighbour);
                GL.GetInteger(GetPName.Viewport, viewport);
                var error = GL.GetError();
                bool colours = Math.Abs(world[0] - 32) <= 1 && Math.Abs(world[1] - 96) <= 1 &&
                    Math.Abs(world[2] - 159) <= 1 && ui[0] == 255 && ui[1] == 0 &&
                    Math.Abs(neighbour[0] - 32) <= 1 && Math.Abs(neighbour[1] - 96) <= 1;
                RecordShellCheck($"resolution {h}/{value}: real target, native UI pixel, no GL error",
                    MathF.Abs(factor - expected) < 1e-6f && dims && colours &&
                    complete == FramebufferErrorCode.FramebufferComplete && error == ErrorCode.NoError &&
                    viewport[2] == width && viewport[3] == h,
                    $"factor={factor:R}, target={target.Size}, colour={string.Join(',',world)}, GL={error}");
                rows.Add(new { h, value, factor, target = target.Size.ToString(), dims, colours,
                    world, ui, neighbour, framebuffer = complete.ToString(), error = error.ToString() });
                target.Begin(800, 700, .5f); target.Composite();
                target.Begin(1200, 900, 1); target.Composite();
                target.Begin(1200, 900, .5f);
                GL.GetInteger(GetPName.Viewport, viewport);
                RecordShellCheck($"resolution {h}/{value}: resize and Off roundtrip",
                    viewport[2] == 600 && viewport[3] == 450 && target.AllocationCount >= 2,
                    $"allocations={target.AllocationCount}");
                target.Composite();
                GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                GL.Viewport(0, 0, ClientSize.X, ClientSize.Y);
            });
        }
        Step("write resolution GPU receipt", () =>
        {
            Directory.CreateDirectory(_options.StateDir!);
            File.WriteAllText(Path.Combine(_options.StateDir!, "video-resolution74.json"),
                JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }));
        });
    }
}
