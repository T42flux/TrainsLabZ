using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

internal static class Program
{
    private const string Map = "new-route";
    private const int Width = 256, Height = 192;
    private const float EyeZ = 6, Fov = 60, HalfHeight = .7f;
    private static readonly (int X, int Y, float MinX, float MaxX, float U, int Mask)[] Samples =
    [
        (64, 96, -3.5f, -.7f, .25f, 32),
        (192, 96, .7f, 3.5f, .75f, 224),
    ];

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    private static void Main(string[] args)
    {
        string fixture = Path.GetFullPath(Environment.GetEnvironmentVariable("B98_CLASSIC_FINISH_PACKAGE")!);
        string stock = Path.GetFullPath(Environment.GetEnvironmentVariable("B98_CLASSIC_FINISH_STOCK")!);
        var (materials, textures, splines) = Import(stock, fixture, args[1]);
        string sceneRoot = Path.Combine(args[1], "scene");
        string mapRoot = Path.Combine(sceneRoot, "maps", Map);
        Directory.CreateDirectory(mapRoot);
        File.WriteAllText(Path.Combine(mapRoot, "source_scenery.json"), "{\"records\":[]}");
        File.WriteAllText(Path.Combine(mapRoot, "source_attachments.json"), "{\"instances\":[]}");
        File.WriteAllText(Path.Combine(mapRoot, "scenery_assembly.json"),
            """{"schema":"source-scenery-assembly/1","assets":{},"instances":[]}""");
        WriteUnusedTerrainInputs(sceneRoot);
        var control = Material("m.onetex");
        var gloss = Material("m.gloss");
        var reflect = Material("m.reflect");
        Require(splines.Count == 1, "The prepared Reflective road did not reach the installed spline catalogue.");
        const BindingFlags internalInstance = BindingFlags.NonPublic | BindingFlags.Instance;
        var finish = typeof(MaterialData).GetProperty("InstalledSceneryFinish98", internalInstance)!;
        object glossFinish = finish.GetValue(gloss) ?? throw new InvalidDataException("Missing Gloss binding.");
        object reflectionFinish = finish.GetValue(reflect) ?? throw new InvalidDataException("Missing Reflective binding.");
        Require(finish.GetValue(control) is null, "The one-texture control acquired a finish binding.");
        TextureImage MapImage(object binding) => (TextureImage)binding.GetType().GetProperty("Map")!.GetValue(binding)!;
        float Amount(object binding) => (float)binding.GetType().GetProperty("Amount")!.GetValue(binding)!;
        var glossTerms = (Vector4)glossFinish.GetType().GetProperty("SpecularAndPower")!.GetValue(glossFinish)!;
        Require(MapImage(glossFinish).Path == MapImage(reflectionFinish).Path &&
            Amount(reflectionFinish) == .25f && Amount(glossFinish) == .75f &&
            glossTerms == new Vector4(.75f, .5f, .25f, .125f), "The admitted environment or terms changed.");

        nint foregroundBefore = GetForegroundWindow();
        using var window = new NativeWindow(new NativeWindowSettings
        {
            Title = "Build 98 offscreen material pixels",
            ClientSize = new Vector2i(Width, Height),
            APIVersion = new Version(4, 3),
            Profile = ContextProfile.Core,
            StartVisible = false,
            StartFocused = false,
            NumberOfSamples = 0,
        });
        window.Context.MakeCurrent();
        GL.LoadBindings(new GLFWBindingsContext());
        var gpu = new
        {
            vendor = GL.GetString(StringName.Vendor), renderer = GL.GetString(StringName.Renderer),
            version = GL.GetString(StringName.Version), glsl = GL.GetString(StringName.ShadingLanguageVersion),
        };
        using var target = new OffscreenTarget();
        using var renderer = new Renderer();
        var camera = new Camera(new Vector3(0, 0, EyeZ), 0, 0) { FovDegrees = Fov };
        camera.LookAt(Vector3.Zero);
        renderer.ApplyEnvironment(EnvironmentPalette.Sample(12));

        var controlBefore = Draw(control);
        var glossFrame = Draw(gloss);
        var reflectFrame = Draw(reflect);
        var controlAfter = Draw(control);
        nint foregroundAfter = GetForegroundWindow();
        Require(!window.IsVisible && !window.IsFocused, "The framebuffer fixture became visible or focused.");
        Require(controlBefore.Bytes.AsSpan().SequenceEqual(controlAfter.Bytes),
            "Changing from a finish to the one-texture control changed the control frame.");

        var light = renderer.Environment;
        float fogDensity = (float)typeof(Renderer).GetField("FogDensity", internalInstance)!.GetValue(renderer)!;
        var rows = Samples.Select(sample =>
        {
            var (x, y, minX, maxX, u, mask) = sample;
            var diffuse = Texel(textures[control.Texture!], u, .25f);
            var glossTexel = Texel(textures[gloss.Texture!], u, .25f);
            var reflectTexel = Texel(textures[reflect.Texture!], u, .25f);
            Require(glossTexel.Xyz == diffuse.Xyz && reflectTexel == glossTexel &&
                (int)MathF.Round(glossTexel.W * 255) == mask, $"The authored mask or diffuse changed at x={x}.");
            float halfViewY = EyeZ * MathF.Tan(MathHelper.DegreesToRadians(Fov / 2));
            var point = new Vector3(((x + .5f) / Width * 2 - 1) * halfViewY * Width / Height,
                ((y + .5f) / Height * 2 - 1) * halfViewY, 0);
            Vector3 specular = Interpolate(point, minX, maxX, SpecularAt);
            Vector2 reflectedUv = Interpolate(point, minX, maxX, ReflectionUvAt).Xy;
            Require(MathF.Abs(reflectedUv.X - .5f) > .04f && reflectedUv.Y > .6f && reflectedUv.Y < .9f,
                "The measured sample would straddle the environment colour boundary.");
            var environment = Texel(MapImage(glossFinish), reflectedUv.X, reflectedUv.Y).Xyz;
            var incoming = Vector3.Normalize(light.SunDirection);
            var lit = diffuse.Xyz * ((light.AmbientGround + light.AmbientSky) * .5f +
                light.SunColor * MathF.Max(incoming.Z, 0));
            float fog = 1 - MathF.Exp(-fogDensity * fogDensity * EyeZ * EyeZ);
            int[] Expected(Vector3 color) => Channels(Vector3.Lerp(color, light.FogColor, fog));
            var controlRgb = Pixel(controlBefore.Bytes, x, y);
            var glossRgb = Pixel(glossFrame.Bytes, x, y);
            var reflectRgb = Pixel(reflectFrame.Bytes, x, y);
            var expectedControl = Expected(lit);
            var expectedGloss = Expected(Vector3.Lerp(lit + specular, environment, mask / 255f));
            var expectedReflect = Expected(Vector3.Lerp(lit, environment, .25f));
            return new
            {
                x, y, diffuse = Channels(diffuse.Xyz), diffuseAlpha = mask,
                reflectionUv = new[] { reflectedUv.X, reflectedUv.Y }, environment = Channels(environment),
                glossSpecular = VectorValues(specular),
                control = CheckPixel(controlRgb, expectedControl),
                gloss = CheckPixel(glossRgb, expectedGloss),
                reflect = CheckPixel(reflectRgb, expectedReflect),
                glossControlDistance = Distance(glossRgb, controlRgb),
                reflectControlDistance = Distance(reflectRgb, controlRgb),
            };

            Vector3 SpecularAt(Vector3 vertex)
            {
                var half = Vector3.Normalize(light.SunDirection + Vector3.Normalize(camera.Position - vertex));
                return light.SunSpecular * glossTerms.Xyz * MathF.Pow(MathF.Max(half.Z, 0), glossTerms.W * 128);
            }
            Vector3 ReflectionUvAt(Vector3 vertex)
            {
                var view = Vector3.Normalize(vertex - camera.Position);
                var reflected = new Vector3(view.X, -view.Z, view.Y + 1);
                return new Vector3(.5f + reflected.X * (.5f / reflected.Length),
                    .5f + reflected.Y * (.5f / reflected.Length), 0);
            }
        }).ToArray();

        bool pass = rows.All(row => row.control.Pass && row.gloss.Pass && row.reflect.Pass &&
            row.glossControlDistance > 10 && row.reflectControlDistance > 10) &&
            rows[0].glossControlDistance < rows[0].reflectControlDistance &&
            rows[1].glossControlDistance > rows[1].reflectControlDistance &&
            rows[0].environment[0] > rows[0].environment[1] && rows[1].environment[1] > rows[1].environment[0];
        var result = new
        {
            schema = "trainzlab-classic-material-gpu-pixels/1", pass,
            dllSha256 = Hash(File.ReadAllBytes(typeof(Renderer).Assembly.Location)),
            packageSha256 = Hash(File.ReadAllBytes(fixture)), gpu,
            context = new { width = Width, height = Height, target = "RGBA8+Depth24", visible = window.IsVisible,
                focused = window.IsFocused, foregroundUnchanged = foregroundBefore == foregroundAfter },
            lighting = new { mapKey = Map, light.TimeOfDayHours, sun = VectorValues(light.SunDirection),
                direct = VectorValues(light.SunColor), specular = VectorValues(light.SunSpecular),
                ambientSky = VectorValues(light.AmbientSky), ambientGround = VectorValues(light.AmbientGround),
                fog = VectorValues(light.FogColor), fogDensity },
            frames = new[] { controlBefore, glossFrame, reflectFrame, controlAfter }
                .Select(frame => new { frame.Mode, frame.Sha256, frame.Draws, frame.Instances }),
            controlFramesIdentical = true, rows,
        };
        File.WriteAllText(Path.Combine(args[1], "material-pixels.json"), JsonSerializer.Serialize(result,
            new JsonSerializerOptions { WriteIndented = true }));
        Require(pass, "Pixel values did not match the authored Gloss and Reflective laws.");
        Console.WriteLine("PASS project-authored Classic material pixels in the production world renderer");

        MaterialData Material(string suffix) => materials.Single(row => row.Name.EndsWith(suffix, StringComparison.Ordinal));
        Frame Draw(MaterialData material)
        {
            using var scene = new Scene(FixtureScene(sceneRoot, material, materials, textures));
            target.Bind();
            renderer.Draw(scene, camera, (float)Width / Height, wireframe: false, debugFlat: false);
            var rgba = new byte[Width * Height * 4];
            GL.ReadPixels(0, 0, Width, Height, PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
            var error = GL.GetError();
            Require(error == OpenTK.Graphics.OpenGL4.ErrorCode.NoError && renderer.InstancesDrawn > 0,
                $"The production draw returned {error}, {renderer.DrawCalls} calls and {renderer.InstancesDrawn} instances.");
            return new(material.Name, rgba, Hash(rgba), renderer.DrawCalls, renderer.InstancesDrawn);
        }
    }

    private static (List<MaterialData>, Dictionary<string, TextureImage>, Dictionary<string, SplineAssetInfo>) Import(
        string stock, string package, string output)
    {
        string state = Path.Combine(output, "state", "UserData");
        string inbox = Path.Combine(state, "editing", "kuid-inbox");
        Directory.CreateDirectory(inbox);
        string pending = Path.Combine(inbox, "project-fixture.tlkuid");
        File.Copy(package, pending);
        AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, state);
        string local = Path.Combine(state, "local");
        string index = Path.Combine(state, "assets-index.json");
        Require(!File.Exists(pending) && File.Exists(index), "The startup package reader did not publish the authored materials.");
        var materials = new List<MaterialData>();
        var textures = new Dictionary<string, TextureImage>();
        var splines = new Dictionary<string, SplineAssetInfo>();
        var meshes = new List<MeshData>();
        var loader = typeof(AssetLoader);
        var loaded = Activator.CreateInstance(loader.Assembly.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!, true)!;
        var read = loader.GetMethod("ReadLocalStore98", BindingFlags.Static | BindingFlags.NonPublic)!;
        read.Invoke(null, [index, local, loaded, new HashSet<SurveyorNativeKuid>(), materials, meshes, textures, splines, null]);
        Require(materials.Count == 3 && meshes.Count == 3 && textures.Count == 3,
            "The normal installed-store reader did not restore the three fixture materials and mesh rows.");
        return (materials, textures, splines);
    }

    private static SceneAssets FixtureScene(string root, MaterialData material, List<MaterialData> materials,
        Dictionary<string, TextureImage> textures)
    {
        var vertices = new List<float>();
        foreach (var sample in Samples)
        {
            foreach (var point in new[] { (sample.MinX, -HalfHeight), (sample.MaxX, -HalfHeight),
                (sample.MinX, HalfHeight), (sample.MaxX, HalfHeight) })
                vertices.AddRange([point.Item1, point.Item2, 0, 0, 0, 1, sample.U, .25f]);
        }
        return new SceneAssets
        {
            MapId = Map, MapName = Map, AssetsDir = root,
            Terrain = new TerrainData { Vertices = [], Indices = [], Sections = [] },
            Track = new TrackData { Vertices = [], Edges = [], Junctions = [] },
            TrackStyles = [], RoadStyles = [], FenceStyles = [], WireStyles = [], TreeStyles = [],
            Bridges2 = [], LegacyBridges = [], SplineAssets = [],
            TrackMaterials = new TrackMaterialIds { Rail = 0, Sleeper = 0, Ballast = 0 },
            Portals = [], Consists = [], Counts = new AssetCounts(), Materials = materials, Textures = textures,
            Meshes = [new MeshData
            {
                Name = "Authored texture sampling panel", MaterialId = material.Id, Vertices = vertices.ToArray(),
                Indices = [0, 1, 2, 2, 1, 3, 4, 5, 6, 6, 5, 7],
                AabbMin = new Vector3(-3.5f, -HalfHeight, 0), AabbMax = new Vector3(3.5f, HalfHeight, 0),
            }],
            Placements = [new SceneryPlacementData { MeshId = 0 }],
        };
    }

    private static void WriteUnusedTerrainInputs(string root)
    {
        // The renderer opens the baseboard texture array even with zero terrain faces.
        string directory = Path.Combine(root, "local", "terrain");
        Directory.CreateDirectory(directory);
        var tga = new byte[18 + 64 * 64 * 4];
        tga[2] = 2;
        tga[12] = tga[14] = 64;
        tga[16] = 32;
        tga[17] = 8;
        for (int alpha = 21; alpha < tga.Length; alpha += 4) tga[alpha] = 255;
        File.WriteAllBytes(Path.Combine(directory, "rubbermesh.tga"), tga);
        File.WriteAllBytes(Path.Combine(directory, "rubbertop.tga"), tga);
    }

    private static Vector3 Interpolate(Vector3 point, float minX, float maxX, Func<Vector3, Vector3> attribute)
    {
        float u = (point.X - minX) / (maxX - minX);
        float v = (point.Y + HalfHeight) / (2 * HalfHeight);
        Require(u > 0 && u < 1 && v > 0 && v < 1, "Pixel does not fall inside its isolated face.");
        var b = attribute(new Vector3(maxX, -HalfHeight, 0));
        var c = attribute(new Vector3(minX, HalfHeight, 0));
        return u + v <= 1
            ? attribute(new Vector3(minX, -HalfHeight, 0)) * (1 - u - v) + b * u + c * v
            : attribute(new Vector3(maxX, HalfHeight, 0)) * (u + v - 1) + b * (1 - v) + c * (1 - u);
    }

    private static Vector4 Texel(TextureImage texture, float u, float v)
    {
        int offset = ((int)(v * texture.Height) * texture.Width + (int)(u * texture.Width)) * 4;
        byte[] rgba = texture.Rgba;
        return new Vector4(rgba[offset], rgba[offset + 1], rgba[offset + 2], rgba[offset + 3]) / 255;
    }

    private static int[] Pixel(byte[] bytes, int x, int y)
    {
        int start = (y * Width + x) * 4;
        return [bytes[start], bytes[start + 1], bytes[start + 2], bytes[start + 3]];
    }

    private static int[] Channels(Vector3 color) => VectorValues(color)
        .Select(channel => (int)MathF.Round(Math.Clamp(channel, 0, 1) * 255)).ToArray();
    private static float[] VectorValues(Vector3 value) => [value.X, value.Y, value.Z];
    private static int Distance(int[] a, int[] b) => a.Zip(b, (x, y) => Math.Abs(x - y)).Sum();
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static PixelCheck CheckPixel(int[] rgba, int[] expected)
    {
        int maxError = rgba.Zip(expected, (actual, wanted) => Math.Abs(actual - wanted)).Max();
        return new(rgba, expected, maxError, rgba[3] == 255 && maxError <= 2);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    private sealed record Frame(string Mode, byte[] Bytes, string Sha256, int Draws, int Instances);
    private sealed record PixelCheck(int[] ActualRgba, int[] ExpectedRgb, int MaxRgbError, bool Pass);

    private sealed class OffscreenTarget : IDisposable
    {
        private readonly int framebuffer = GL.GenFramebuffer();
        private readonly int color = GL.GenRenderbuffer();
        private readonly int depth = GL.GenRenderbuffer();

        internal OffscreenTarget()
        {
            Bind();
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, color);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.Rgba8, Width, Height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                RenderbufferTarget.Renderbuffer, color);
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, depth);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.DepthComponent24, Width, Height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
                RenderbufferTarget.Renderbuffer, depth);
            Require(GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) == FramebufferErrorCode.FramebufferComplete,
                "The offscreen RGBA8 framebuffer is incomplete.");
            GL.Disable(EnableCap.Dither);
        }

        internal void Bind()
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
            GL.Viewport(0, 0, Width, Height);
        }

        public void Dispose()
        {
            GL.DeleteFramebuffer(framebuffer);
            GL.DeleteRenderbuffer(color);
            GL.DeleteRenderbuffer(depth);
        }
    }
}
