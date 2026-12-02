"""Build the visible Rosworth tunnel check with the stock functional-window layout."""

import argparse
from pathlib import Path

from prepare_r710_stock_session_checks98 import functional_layout


SOURCE = r'''
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine;

static class RosworthTunnelWindow98
{
    const string Route = "rosworth-vale-sp2";
    const string Session = "port-free-drive:rosworth-vale-sp2:class55-class47";
    const string Atlas = "textures/source_chunky.v1/-1_15.png";
    const string AtlasPixels = "42bcfbbe88d224c098a1cd9264ca6b3f266fe6c806da9aaac64639f7330b9cc8";
    const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static object? Get(object instance, string name) => instance.GetType().GetField(name, Members)?.GetValue(instance) ??
        instance.GetType().GetProperty(name, Members)?.GetValue(instance);

    static object? Call(object instance, string name, params object?[] args)
    {
        try { return instance.GetType().GetMethods(Members).Single(m => m.Name == name &&
            m.GetParameters().Length == args.Length).Invoke(instance, args); }
        catch (TargetInvocationException error) when (error.InnerException is { } cause)
        { ExceptionDispatchInfo.Capture(cause).Throw(); throw; }
    }

    static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    static int Main(string[] args)
    {
        string payload = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!;
        string output = args[1];
        Directory.CreateDirectory(output);
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", payload + Path.DirectorySeparatorChar);
        string native = Path.Combine(payload, "runtimes", "win-x64", "native");
        Environment.SetEnvironmentVariable("PATH", native + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        var checks = new List<(string Label, bool Passed, object? Detail)>();
        void Check(string label, bool ok, object? detail = null) => checks.Add((label, ok, detail));
        Exception? failure = null;
        TrainzLabWindow? window = null;
        try
        {
            using var activation = new FunctionalWindowLayout98.StockActivationGuard();
            DebugLog.Install();
            DebugLog.StartFile(Path.Combine(output, "logs"));
            window = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = Path.Combine(payload, "TrainzResources"),
                ShellMode = true, Hidden = FunctionalWindowLayout98.Enabled, ShellWidth = 1280, ShellHeight = 720,
                StateDir = Path.Combine(output, "state"), LogDir = Path.Combine(output, "logs")
            });
            FunctionalWindowLayout98.Show(window);
            window.Context.MakeCurrent();
            Call(window, "OnLoad");
            FunctionalWindowLayout98.RequireBackground();
            var settings = Get(window, "_shellSettings")!;
            settings.GetType().GetProperty("AutoPauseOnFocusLoss")!.SetValue(settings, false);

            var timer = Stopwatch.StartNew();
            var frame = new FrameEventArgs(1.0 / 30.0);
            string step = "initial menu";
            string State() => Get(window, "_shellState")!.ToString()!;
            void Pump()
            {
                if (timer.Elapsed.TotalSeconds > 220)
                    throw new TimeoutException($"Rosworth tunnel check timed out at {step} in {State()}. {Get(window, "_shellMessage")}");
                GLFW.PollEvents();
                FunctionalWindowLayout98.RequireBackground();
                typeof(TrainzLabWindow).GetField("_shellFocus", Members)!.SetValue(window, true);
                Call(window, "OnUpdateFrame", frame);
                Call(window, "OnRenderFrame", frame);
                if (State() == "Error") throw new InvalidOperationException((string?)Get(window, "_shellMessage"));
                if (State() == "Loading") System.Threading.Thread.Sleep(1);
            }
            void Until(Func<bool> ready)
            {
                while (!ready()) Pump();
            }
            bool Enabled(string id)
            {
                Call(window, "LayoutShellControls");
                var controls = (IEnumerable)Get(window, "_shellControls")!;
                return controls.Cast<object>().Any(control => Equals(Get(control, "Id"), id) && Get(control, "Enabled") is true);
            }
            void Click(string id)
            {
                step = id;
                Until(() => Enabled(id));
                Call(window, "ShellSyntheticClick", id);
                Pump();
            }
            void SelectRosworth()
            {
                Until(() => State() == "MainMenu");
                Click("main-routes");
                Click("route-" + Route);
                Click("routes-sessions");
                Click("session-" + Session);
            }
            void Capture(string mode, string position, Vector3 target, Vector3 eye)
            {
                // Keep the authored bore below the roaming terrain plane for this screenshot.
                // Normal update and draw still run, and the fixture sets the camera between them.
                for (int i = 0; i < 10; i++)
                {
                    Pump();
                    Call(window, "TeleportCamera", target, eye - target);
                    Call(window, "OnRenderFrame", frame);
                }
                string file = Path.Combine(output, $"{mode}-{position}.png");
                GL.ReadBuffer(ReadBufferMode.Front);
                try { Call(window, "SaveScreenshot", file); }
                finally { GL.ReadBuffer(ReadBufferMode.Back); }
                var actualEye = (Vector3)Get(Get(window, "_camera")!, "Position")!;
                Check($"{mode} renders the {position} frame",
                    File.Exists(file) && new FileInfo(file).Length > 1_024 && (actualEye - eye).Length < 0.5f,
                    new { file, eye = new[] { actualEye.X, actualEye.Y, actualEye.Z } });
            }
            void CheckWorld(string mode)
            {
                var scene = (Scene)Get(window, "_scene")!;
                var profile = scene.Assets.SplineAssets["-1:15"].ChunkyTrack!;
                var rails = scene.Materials[profile.RailMaterialId].Texture;
                var ballast = scene.Materials[profile.BallastMaterialId].Texture;
                string? pixels = scene.Assets.Textures.TryGetValue(Atlas, out var image) ? Hash(image.Rgba) : null;
                Capture(mode, "portal", new Vector3(10, 9.2f, -5760), new Vector3(37, 11.8f, -5760));
                Capture(mode, "bore", new Vector3(-12.039f, 8.7f, -5759.493f), new Vector3(7.994f, 10.6f, -5759.923f));
                Check($"{mode} binds the original rail and ballast atlas to resident GPU texture",
                    scene.Assets.MapId == Route && pixels == AtlasPixels && rails is { Path: Atlas, IsGpuResident: true } &&
                    ReferenceEquals(rails, ballast), new { pixels, railPath = rails?.Path, ballastPath = ballast?.Path });
            }

            SelectRosworth();
            Click("sessions-drive");
            Until(() => State() == "Driver");
            for (int page = 0; page < 2 && Enabled("quick-tip-accept"); page++) Click("quick-tip-accept");
            if (Enabled("quick-close")) Click("quick-close");
            step = "Driver roaming camera";
            // The stock toolbar retracts without a top-edge pointer. Use the production
            // camera selector directly to stage the injected portal and bore views.
            Call(window, "SelectDriverCamera", "Free roaming view");
            Until(() => Get(window, "_driverCameraMode") is "Free roaming view");
            CheckWorld("driver");
            Call(window, "ReturnToMenu");

            SelectRosworth();
            Click("browser-edit");
            Until(() => State() == "Surveyor");
            CheckWorld("surveyor");
        }
        catch (Exception error) { failure = error; Console.Error.WriteLine(error); }
        finally
        {
            try { window?.Close(); window?.Dispose(); } catch { }
        }

        bool passed = failure is null && checks.Count == 6 && checks.All(check => check.Passed);
        File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
        {
            passed, dllSha256 = Hash(File.ReadAllBytes(typeof(TrainzLabWindow).Assembly.Location)),
            error = failure?.ToString(), checks = checks.Select(c => new { label = c.Label, ok = c.Passed, detail = c.Detail })
        }, new JsonSerializerOptions { WriteIndented = true }));
        return passed ? 0 : 1;
    }
}
'''


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    with args.output.open("x", encoding="utf-8") as target:
        target.write(SOURCE.lstrip() + "\n" + functional_layout())
