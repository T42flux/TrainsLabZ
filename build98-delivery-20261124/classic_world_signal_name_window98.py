"""Generate the normal Surveyor Properties, save, F2 and GL readback fixture."""
import argparse
from pathlib import Path

from raw_classic_trackside_window98 import replace


HERE = Path(__file__).resolve().parent


def prepare(fixture):
    source = (HERE / "authored-classic-signal-fixed-raw-window-r3/Probe.cs").read_text(encoding="utf-8")
    source = replace(source, '        string state = Path.Combine(output, "state");', '''        string? cold = Environment.GetEnvironmentVariable("B98_WORLD_SIGNAL_COLD_STATE");
        string state = cold ?? Path.Combine(output, "state");''')
    source = replace(source, '            CopyFixture(raw, original);', '''            if (cold is null) CopyFixture(raw, original);''')
    source = replace(source, '        if (Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_PACKAGE") is { })', '''        if (Environment.GetEnvironmentVariable("B98_WORLD_SIGNAL_COLD_STATE") is not null)
        {
            string assets = Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_ASSETS")!;
            var row = UserSessionSourceCoordinator93.Discover(state, assets, "outback-australia").Single();
            Call(window, "BeginShellLoad", row.Session);
            Until(() => State() is "Driver" or "Paused");
            Pump(5);
            var scene = (Scene)Get(window, "_scene")!;
            var edited = scene.Assets.NativeRemainingPlan93!.Scenery.Actors.Values.Single(item =>
                item.Actor.Resource == new SurveyorNativeKuid(197173, (2u << 25) | 8123456u));
            using var oracle = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_ORACLE")!));
            string expected = oracle.RootElement.GetProperty("worldName").GetProperty("updated").GetString()!;
            var labels = ((IEnumerable)Get(Get(window,"_renderer")!,"_worldSignalNameDraws98")!).Cast<object>().ToArray();
            check("A fresh game process opens the published edit and restores both live name bindings",
                edited.Actor.Name == expected && edited.PlacementIndices.Count == 1 && labels.Length == 2 &&
                labels.All(label => Equals(Get(label,"Text"),expected)),
                new { row.Session.Id, edited.Actor.Name, Labels = labels.Length });
            return;
        }
        if (Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_PACKAGE") is { })''')
    source = replace(source, '            string publication = Call(window, "SaveSurveyorCopy98")', '''            var nameOracle = authored.RootElement.GetProperty("worldName");
            string initialName = nameOracle.GetProperty("initial").GetString()!;
            string finalName = nameOracle.GetProperty("updated").GetString()!;
            var editorLive = (Scene)Get(window,"_scene")!;
            var drawType = typeof(Scene).Assembly.GetType("TrainzLab.Engine.WorldSignalNameDraw98", true)!;
            object[] ReadWorldNames(Scene scene)
            {
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(drawType))!;
                Call(scene, "AppendWorldSignalNames98", list);
                return list.Cast<object>().ToArray();
            }
            void EditWorldName(string text)
            {
                Call(window, "OpenSurveyorTracksideProperties98", tracksideEditor, signalActor.Actor);
                Pump(3);
                var dialog = Get(window, "_svDialog96")!;
                typeof(TrainzLabWindow).GetMethod("SetText96", BindingFlags.Static | BindingFlags.NonPublic)!
                    .Invoke(null, [dialog, "NAME", text]);
                var buttons = (IDictionary)Get(window,"_svDialogHits96")!;
                ((Action)((System.Runtime.CompilerServices.ITuple)buttons["ok"]!)[1]!)();
                Pump(4);
                var names = ReadWorldNames(editorLive);
                check("Ordinary Surveyor Properties changes both anchored effects to the actor name", names.Length == 2 &&
                    names.All(name => Equals(Get(name,"Text"),text)) && Get(window,"_svDialog96") is null, text);
            }
            (string Hash, int Painted) ReadNamePixels(Scene scene, object entry)
            {
                Matrix4 label = (Matrix4)Get(entry,"Model")!;
                Vector3 center = Vector3.TransformPosition(new Vector3(0,10.5f,0), label);
                Vector3 normal = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, label));
                Vector3 up = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitY, label));
                Matrix4 viewProj = Matrix4.LookAt(center + normal * 2.5f, center, up) * Matrix4.CreateOrthographic(1.5f, 1f, .1f, 20f);
                int oldDraw = GL.GetInteger(GetPName.DrawFramebufferBinding), oldRead = GL.GetInteger(GetPName.ReadFramebufferBinding);
                var viewport = new int[4];
                GL.GetInteger(GetPName.Viewport, viewport);
                int framebuffer = GL.GenFramebuffer(), texture = GL.GenTexture();
                const int width = 192, height = 128;
                try
                {
                    GL.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
                    GL.BindTexture(TextureTarget.Texture2D, texture);
                    GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, width, height, 0,
                        PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
                    GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                        TextureTarget.Texture2D, texture, 0);
                    if (GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != FramebufferErrorCode.FramebufferComplete)
                        throw new InvalidOperationException("World-name pixel probe has no complete color attachment.");
                    GL.DrawBuffer(DrawBufferMode.ColorAttachment0);
                    GL.ReadBuffer(ReadBufferMode.ColorAttachment0);
                    GL.Viewport(0,0,width,height);
                    GL.ClearColor(0,0,0,1);
                    GL.Clear(ClearBufferMask.ColorBufferBit);
                    Call(Get(window,"_renderer")!,"DrawWorldSignalNames98",scene,viewProj,Frustum.FromViewProj(viewProj));
                    byte[] pixels = new byte[width * height * 4];
                    GL.ReadPixels(0,0,width,height,PixelFormat.Rgba,PixelType.UnsignedByte,pixels);
                    int paint = 0;
                    for (int offset = 0; offset < pixels.Length; offset += 4)
                        if (pixels[offset] > 150 && pixels[offset + 1] < 120 && pixels[offset + 2] > 100) paint++;
                    return (Convert.ToHexString(SHA256.HashData(pixels)), paint);
                }
                finally
                {
                    GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, oldDraw);
                    GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, oldRead);
                    GL.Viewport(viewport[0],viewport[1],viewport[2],viewport[3]);
                    GL.DeleteFramebuffer(framebuffer);
                    GL.DeleteTexture(texture);
                }
            }
            check("New unnamed signal has no world text and stock uses its existing renderer", ReadWorldNames(editorLive).Length == 0, null);
            EditWorldName(initialName);
            var firstNames = ReadWorldNames(editorLive);
            var firstPaint = ReadNamePixels(editorLive, firstNames[0]);
            EditWorldName(finalName);
            var finalNames = ReadWorldNames(editorLive);
            var finalPaint = ReadNamePixels(editorLive, finalNames[0]);
            check("Surveyor GL draws independently authored glyphs and changes pixels when renamed",
                firstPaint.Painted > 20 && finalPaint.Painted > 20 && firstPaint.Hash != finalPaint.Hash,
                new { First = firstPaint.Painted, Updated = finalPaint.Painted, FirstHash = firstPaint.Hash, UpdatedHash = finalPaint.Hash });
            string publication = Call(window, "SaveSurveyorCopy98")''')
    source = replace(source, '''                check("Manual Save persists the exact native Track Object key and class frame shape", record.Asset == item.Key &&
                    record.Tag == Tag(item.Key) && savedFrame.Length == 87 && BitConverter.ToUInt32(savedFrame, 24) == 0xff000000u &&
                    savedFrame[28] == 0 && savedFrame[68] == 0 && BitConverter.ToUInt16(savedFrame, 85) == 0,''', '''                byte[] nameBytes = System.Text.Encoding.UTF8.GetBytes((item.Key.Content == 197173 ? finalName : "") + "\\0");
                int extraName = nameBytes.Length - 1;
                check("Manual Save persists the exact native Track Object key, class and instance name", record.Asset == item.Key &&
                    record.Tag == Tag(item.Key) && savedFrame.Length == 87 + extraName && BitConverter.ToUInt32(savedFrame, 24) == 0xff000000u &&
                    savedFrame[28] == 0 && savedFrame[68 + extraName] == 0 && BitConverter.ToUInt16(savedFrame, 85 + extraName) == 0 &&
                    BitConverter.ToUInt32(savedFrame,59) == nameBytes.Length && savedFrame.AsSpan(63,nameBytes.Length).SequenceEqual(nameBytes),''')
    source = replace(source, '''            var tracksideDriver = (Scene)Get(window, "_scene")!;
''', '''            var tracksideDriver = (Scene)Get(window, "_scene")!;
            var restoredNames = ReadWorldNames(tracksideDriver);
            var restoredPaint = ReadNamePixels(tracksideDriver, restoredNames[0]);
            check("Driver reopens both exact world names and draws the final label through GL", restoredNames.Length == 2 &&
                restoredNames.All(name => Equals(Get(name,"Text"), finalName)) && restoredPaint.Painted > 20,
                new { Count = restoredNames.Length, Name = finalName, restoredPaint.Painted, restoredPaint.Hash });
''')
    (fixture / "Probe.cs").open("x", encoding="utf-8").write(source)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fixture", type=Path)
    prepare(parser.parse_args().fixture)
