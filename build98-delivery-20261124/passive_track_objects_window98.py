"""Build a synthetic passive Track Object replay on the shared functional-window harness."""

from pathlib import Path
import sys


HERE = Path(__file__).resolve().parent


def replace(source, old, new):
    if source.count(old) != 1:
        raise ValueError(f"Expected one functional-window source anchor: {old!r}")
    return source.replace(old, new)


source = (HERE / "Build98RouteGeometryFramesR558.generated.cs").read_text(encoding="utf-8-sig")
source = replace(source, "using TrainzLab.Assets;", "using TrainzLab.Assets;\nusing TrainzLab.Engine.Surveyor.Backend20;")
source = replace(source, 'AssetsDir = Path.Combine(payload, "TrainzResources"), ShellMode',
                 '''AssetsDir = Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_ASSETS")!, ShellMode''')
source = replace(source, '        if (Environment.GetEnvironmentVariable("B98_FIND_STOCK_WORLD_ORIGIN") == "1")', '''
        if (Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_PACKAGE") is { })
        {
            var localMenu = (ShellMenuModel)Get(window, "_shellMenu")!;
            var stateType = window.GetType().GetField("_shellState", Members)!.FieldType;
            Call(window, "SelectBrowserRoute", localMenu.Routes.Single(route => route.Id == "outback-australia"));
            Call(window, "SetShellState", Enum.Parse(stateType, "Routes"), "Passive Track Object placement");
            HostControl("browser-edit");
            Call(window, "ShellSyntheticClick", "browser-edit");
            Until(() => State() == "Surveyor");
            Pump(4);
            var tracksideEditor = Get(window, "_surveyorEditor90")!;
            var tracksideDesktop = Get(window, "_surveyorDesktop90")!;
            byte tracksideLayer = (byte)Get(tracksideDesktop, "ActiveLayer")!;
            int tracksideLayerFlags = Convert.ToInt32(Call(tracksideEditor, "EffectiveLayerFlags", tracksideLayer));
            if ((tracksideLayerFlags & 2) != 0) Call(tracksideEditor, "SetLayerLocked", tracksideLayer, false);
            if ((tracksideLayerFlags & 4) != 0) Call(tracksideEditor, "ToggleEffectiveLayerVisibility28", tracksideLayer);
            var palette = ((IEnumerable)Call(tracksideEditor, "TracksideTemplates97", false)!).Cast<object>()
                .ToDictionary(row => (SurveyorNativeKuid)Get(row, "Key")!);
            var marks = ((IEnumerable)Call(tracksideEditor, "TracksideTemplates97", true)!).Cast<object>()
                .Select(row => (SurveyorNativeKuid)Get(row, "Key")!).ToHashSet();
            var keys = new[] { new SurveyorNativeKuid(193011, (2u << 25) | 8123456u),
                               new SurveyorNativeKuid(193012, (2u << 25) | 8123456u) };
            check("Surveyor lists both exact resources in Track Objects", keys.All(key => palette.ContainsKey(key) && !marks.Contains(key)),
                string.Join(", ", keys));
            Call(tracksideEditor, "RequireTrainRoute93");
            var rail = (NativeAuthoredTrackRoute)Get(Get(tracksideEditor, "_trainRoute93")!, "Route")!;
            var tracksideSource = (SurveyorSourcePacket20)Get(tracksideEditor, "CurrentSource20")!;
            var span = tracksideSource.Links.Values.Where(link => link.Kind == "tSkt" &&
                Call(tracksideEditor, "IsTracksideRail98", link.Id) is true)
                .Select(link => (Id: (int)link.Id, Length: rail.TryLength((int)link.Id, out var metres) ? metres : 0))
                .Where(link => link.Length > 110).OrderBy(link => link.Length).First();
            var sourceBank = Get(tracksideEditor, "_route")!;
            var placed = new List<(SurveyorEditorActor Actor, SurveyorNativeKuid Key, Vector3 Position, uint Offset)>();
            uint[] offsets = [0xbfd00000u, 0x40080001u];
            for (int i = 0; i < keys.Length; i++)
            {
                var point = rail.Position(new(span.Id, span.Length * (.31f + .24f * i), true));
                Call(window, "TeleportCamera", point, new Vector3(0, 38, 14));
                Pump(5);
                var pixel = (Vector2?)Call(window, "ProjectSurveyorUi96", point) ??
                    throw new InvalidOperationException("No visible test track point.");
                var viewport = new Vector2(window.ClientSize.X, window.ClientSize.Y);
                var ray = SurveyorWorldRay.FromCamera((Camera)Get(window, "_camera")!, pixel, Vector2.Zero, viewport);
                var created = (SurveyorEditorActor)Call(tracksideEditor, "PlaceTrackside97", false, palette[keys[i]], ray, point, tracksideLayer)!;
                var coordinate = (NativeTrackCoordinate)Call(sourceBank, "TracksideCoordinate98", created.Id)!;
                var actor = sourceBank.GetType().GetMethod("TracksideActor97", Members, null, [typeof(uint)], null)!
                    .Invoke(sourceBank, [created.Id])!;
                var native = (SurveyorNativeCoordinate)Get(actor, "Position")!;
                var world = new Vector3(native.SectorX * 720f + native.X, native.Z, -(native.SectorY * 720f + native.Y));
                var center = rail.Position(coordinate);
                var tangent = rail.Tangent(coordinate);
                var right = new Vector3(tangent.Y, 0, tangent.X).Normalized();
                var offset = (float)Get(palette[keys[i]], "InstalledOffset98")!;
                var arguments = new object?[] { keys[i], null };
                bool movesWithOffset = Call(tracksideEditor, "TryOriginalTracksideOffset98", arguments) is true &&
                    arguments[1] is float moveOffset && BitConverter.SingleToUInt32Bits(moveOffset) == offsets[i];
                float poseError = (world - (center + right * offset)).Length;
                check("Track Object snaps to the authored side of the rail",
                    Call(tracksideEditor, "IsTracksideRail98", (uint)coordinate.Edge) is true &&
                    BitConverter.SingleToUInt32Bits(offset) == offsets[i] && movesWithOffset && poseError < .002f,
                    new { created.Id, Key = keys[i].ToString(), coordinate.Edge, coordinate.Distance,
                        Offset = offsets[i].ToString("x8"), movesWithOffset, poseError });
                placed.Add((created, keys[i], world, offsets[i]));
            }
            Pump(5);
            string publication = Call(window, "SaveSurveyorCopy98") as string ??
                throw new InvalidOperationException("Manual Track Object save refused: " + Message());
            byte[] manual = File.ReadAllBytes(Path.Combine(publication, "native", "route", "mapfile.obs"));
            var manualObs = new SurveyorNativeRecords(manual, 0, 9);
            byte[] FrameBytes(SurveyorNativeRecord row, byte[] bytes) => bytes.AsSpan(row.Offset, 20 + row.PayloadLength).ToArray();
            foreach (var item in placed)
            {
                var record = manualObs.Records.Single(row => row.Id == item.Actor.Id);
                var savedFrame = FrameBytes(record, manual);
                check("Manual Save persists the exact native Track Object key and passive frame shape", record.Asset == item.Key &&
                    record.Tag == 0x74734f32 && savedFrame.Length == 87 && BitConverter.ToUInt32(savedFrame, 24) == 0xff000000u &&
                    savedFrame[28] == 0 && savedFrame[68] == 0 && BitConverter.ToUInt16(savedFrame, 85) == 0,
                    Convert.ToHexString(SHA256.HashData(savedFrame)));
            }
            Call(window, "StartDriverFromSurveyor96");
            Until(() => Get(window, "_svDriverEnvelope98") is string || State() is "Driver" or "Paused" ||
                State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
            string tracksideEnvelope = Get(window, "_svDriverEnvelope98") as string ??
                throw new InvalidOperationException("No Track Object F2 envelope: " + Message());
            Until(() => State() is "Driver" or "Paused" || State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
            check("F2 opens the saved route in Driver", State() is "Driver" or "Paused", Message());
            if (State() is not ("Driver" or "Paused")) return;
            Pump(6);
            var tracksideDriver = (Scene)Get(window, "_scene")!;
            var projection = tracksideDriver.Assets.NativeRemainingPlan93?.Scenery ??
                throw new InvalidOperationException("Driver did not load the native saved scene projection.");
            byte[] reopened = File.ReadAllBytes(Path.Combine(tracksideEnvelope, "native", "route", "mapfile.obs"));
            var reopenedObs = new SurveyorNativeRecords(reopened, 0, 9);
            foreach (var item in placed)
            {
                var member = new NativeDomainKey93("route/mapfile.obs", item.Actor.Id);
                bool framePreserved = FrameBytes(reopenedObs.Records.Single(row => row.Id == item.Actor.Id), reopened)
                    .SequenceEqual(FrameBytes(manualObs.Records.Single(row => row.Id == item.Actor.Id), manual));
                bool drawn = projection.Actors.TryGetValue(member, out var projected) && projected.Actor.Tag == 0x74734f32 &&
                    projected.Actor.Resource == item.Key && projected.PlacementIndices.Count == 1 &&
                    (tracksideDriver.Assets.Placements[projected.PlacementIndices.Single()].Position - item.Position).Length < .002f;
                check("Driver reload keeps the exact attached actor and draws its own geometry", framePreserved && drawn,
                    new { item.Actor.Id, Key = item.Key.ToString(), FramePreserved = framePreserved, Drawn = drawn });
            }
            return;
        }
        if (Environment.GetEnvironmentVariable("B98_FIND_STOCK_WORLD_ORIGIN") == "1")''')
source = replace(source, '''            foreach (string name in new[] { "valid.tlkuid", "checksum.tlkuid" })
                File.Copy(Path.Combine(fixture, name), Path.Combine(inbox, name));''', '''            var passive = Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_PACKAGE")!;
            File.Copy(passive, Path.Combine(inbox, "passive.tlkuid"));
            typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98",
                BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null,
                [Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_ASSETS"), state]);''')
source = replace(source, '''            CopyFixture(prepared, Path.Combine(state, "UserData", "local", "vehicles", vehicle));''',
                 '''            if (Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_PACKAGE") is null)
                CopyFixture(prepared, Path.Combine(state, "UserData", "local", "vehicles", vehicle));''')

if __name__ == "__main__":
    with Path(sys.argv[1]).open("x", encoding="utf-8") as output:
        output.write(source)
