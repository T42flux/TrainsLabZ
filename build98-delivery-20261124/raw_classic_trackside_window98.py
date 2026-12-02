"""Exercise native Track Objects from the Windows inbox through ordinary Surveyor Save and F2."""

import sys
from pathlib import Path

from passive_track_objects_window98 import replace, source


source = "#nullable enable\nusing System.Threading;\n" + source.replace("B98_PASSIVE_TRACKSIDE_", "B98_RAW_TRACKSIDE_")
source = replace(source, '        string output = args[1];',
'''        if (Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_COMPILE_ONLY") == "1")
            return 0;
        string output = args[1];''')
source = replace(source, '''            var passive = Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_PACKAGE")!;
            File.Copy(passive, Path.Combine(inbox, "passive.tlkuid"));
            typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98",
                BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null,
                [Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_ASSETS"), state]);''',
'''            var raw = Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_PACKAGE")!;
            string original = Path.Combine(inbox, Path.GetFileName(raw));
            File.Copy(raw, original);
            string assets = Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_ASSETS")!;
            typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98",
                BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [assets, state]);''')
source = replace(source, '''            var localMenu = (ShellMenuModel)Get(window, "_shellMenu")!;''',
'''            string assetRoot = Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_ASSETS")!;
            uint speedRevision = Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_SPEED_REVISION") == "0" ? 0u : 2u;
            var expectedKeys = new[] { "8123456:197171:2", $"8123456:197172:{speedRevision}", "8123456:197173:2" };
            var installed = ImportedContentInventory98.Read(assetRoot, state).Rows;
            string sourceFile = Path.GetFileName(Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_PACKAGE")!);
            bool startupAccepted = installed.Select(row => row.Kuid).Order(StringComparer.Ordinal).SequenceEqual(expectedKeys) &&
                !File.Exists(Path.Combine(state, "UserData", "editing", "kuid-inbox", sourceFile));
            check("Windows startup publishes all three exact raw Track Objects", startupAccepted,
                installed.Select(row => row.Kuid).ToArray());
            if (!startupAccepted) return;
            var localMenu = (ShellMenuModel)Get(window, "_shellMenu")!;''')
source = replace(source, '"Passive Track Object placement"', '"Native Classic Track Object placement"')
source = replace(source, '''            var keys = new[] { new SurveyorNativeKuid(193011, (2u << 25) | 8123456u),
                               new SurveyorNativeKuid(193012, (2u << 25) | 8123456u) };
            check("Surveyor lists both exact resources in Track Objects", keys.All(key => palette.ContainsKey(key) && !marks.Contains(key)),
                string.Join(", ", keys));''',
'''            var keys = new[] { new SurveyorNativeKuid(197171, (2u << 25) | 8123456u),
                               new SurveyorNativeKuid(197172, (speedRevision << 25) | 8123456u),
                               new SurveyorNativeKuid(197173, (2u << 25) | 8123456u) };
            string[] names = ["Test Rail Survey Post", "Test Yard Limit Board", "Test Offset Two-lamp Signal"];
            check("Surveyor lists exact recent KUIDs and names in Track Objects",
                keys.Select((key, index) => palette.TryGetValue(key, out var row) &&
                    (string)Get(row, "Name")! == names[index] && !marks.Contains(key)).All(result => result),
                string.Join(", ", keys));''')
source = replace(source, 'uint[] offsets = [0xbfd00000u, 0x40080001u];',
    'uint[] offsets = [0xbf880001u, 0x3ed00001u, 0x3fb00003u];')
source = replace(source, '(.31f + .24f * i)', '(.25f + .23f * i)')
source = replace(source, '''            Pump(5);
            string publication = Call(window, "SaveSurveyorCopy98")''', '''            Pump(5);
            Call(window, "BuildLampDraws");
            var lampDraws = (List<SignalLampDraw>)Get(window, "_lampDraws")!;
            var signalActor = placed.Single(item => item.Key.Content == 197173);
            var editorScene = Get(tracksideEditor, "_scene")!;
            var resolve = typeof(Scene).Assembly.GetType(
                "TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorTracksideDraw98", true)!
                .GetMethod("Resolve", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
            var slots = ((IEnumerable)Get(editorScene, "_signalSlots98")!).Cast<object>();
            var signalSlot = slots.Single(p => Get(p, "Actor") is SurveyorEditorActor a && a.Id == signalActor.Actor.Id);
            var model = (Matrix4)((System.Runtime.CompilerServices.ITuple)resolve.Invoke(
                null, [Get(signalSlot, "Batch"), Get(signalSlot, "Slot")])!)[0]!;
            using var authored = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(
                Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_ORACLE")!));
            var signalOracle = authored.RootElement.GetProperty(signalActor.Key.ToString())
                .GetProperty("trackside").GetProperty("signal");
            var authoredLamps = signalOracle.GetProperty("lights").EnumerateArray().ToDictionary(
                lamp => lamp.GetProperty("index").GetInt32(), lamp =>
                {
                    var p = lamp.GetProperty("position");
                    return new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle());
                });
            var coldTextures = authoredLamps.ToDictionary(pair => pair.Key, pair =>
                lampDraws.Single(draw => (draw.Center - Vector3.TransformPosition(pair.Value, model)).Length < .0001f)
                    .TexturePath is { } path ? Path.GetFileName(path) : "");
            check("Surveyor renderer binds both authored cold lamp mounts and distinct coronas",
                coldTextures.Count == 2 && coldTextures.Values.Distinct().Count() == 2 &&
                coldTextures.Values.All(texture => texture.EndsWith(".png", StringComparison.Ordinal)), coldTextures);
            string publication = Call(window, "SaveSurveyorCopy98")''')
source = replace(source, '''            foreach (var item in placed)
            {
                var record = manualObs.Records.Single(row => row.Id == item.Actor.Id);''',
'''            uint Tag(SurveyorNativeKuid key) => key.Content == 197173 ? 0x73674f62u : 0x74734f32u;
            foreach (var item in placed)
            {
                var record = manualObs.Records.Single(row => row.Id == item.Actor.Id);''')
source = replace(source, 'native Track Object key and passive frame shape', 'native Track Object key and class frame shape')
source = source.replace('0x74734f32 &&', 'Tag(item.Key) &&')
source = replace(source, '''                check("Driver reload keeps the exact attached actor and draws its own geometry", framePreserved && drawn,
                    new { item.Actor.Id, Key = item.Key.ToString(), FramePreserved = framePreserved, Drawn = drawn });''',
'''                check("Driver reload keeps the exact attached actor and draws its own geometry", framePreserved && drawn,
                    new { item.Actor.Id, Key = item.Key.ToString(), FramePreserved = framePreserved, Drawn = drawn,
                        ObsSha256 = Convert.ToHexString(SHA256.HashData(FrameBytes(
                            reopenedObs.Records.Single(row => row.Id == item.Actor.Id), reopened))) });
                if (item.Key.Content == 197172)
                {
                    var nativeSession = (NativeNormalSession)Get(window, "_nativeSession")!;
                    string ownerId = $"speedboard:native:route:{item.Actor.Id}";
                    var localSpeedboard = NativeSpeedboards.Load(tracksideDriver.Assets).Single(row => row.Id == ownerId);
                    var owner = nativeSession.TrackObjectPlacements.Single(board => board.Id == ownerId);
                    bool correctSpeed = nativeSession.SpeedboardLimits.TryGetValue(ownerId, out float limit) &&
                        BitConverter.SingleToUInt32Bits(limit) == 0x40f00003u &&
                        localSpeedboard.SpeedMps is float displayed && BitConverter.SingleToUInt32Bits(displayed) == 0x40f00003u;
                    var obstacles = nativeSession.Obstacles!;
                    long before = obstacles.SpeedboardLimitsApplied;
                    var forward = obstacles.Produce(0, new NativeTrackObjectIterator.State
                        { Coordinate = owner.Coordinate, Direction = owner.Direction != 0 }, ownerId);
                    var reverse = obstacles.Produce(0, new NativeTrackObjectIterator.State
                        { Coordinate = owner.Coordinate, Direction = owner.Direction == 0 }, ownerId);
                    check("Driver keeps the exact authored speed word and applies it to the facing obstacle",
                        correctSpeed && owner.Classification == NativeAuthoredClassification.SpeedboardWord &&
                        projected?.ResolvedCoordinate == owner.Coordinate && forward.Facing && !reverse.Facing &&
                        obstacles.SpeedboardLimitsApplied == before + 1 && obstacles.LastSpeedboardId == ownerId,
                        new { ownerId, LimitBits = BitConverter.SingleToUInt32Bits(limit).ToString("x8"), forward.Facing });
                }
                if (item.Key.Content != 197173) continue;
                var host = (GslHost)Get(window, "_gslHost")!;
                var sim = (TrainSim)Get(window, "_sim")!;
                string alias = $"signal:native:route:{item.Actor.Id}";
                string wire = $"{unchecked((int)item.Key.PackedUser)}:{item.Key.Content}";
                var info = host.Signals.Single(signal => signal.Kuid == wire && signal.RecordIds.SequenceEqual([alias]));
                var runtime = host.CompiledSignalRuntime83!;
                var compiled = ((IEnumerable)Get(runtime, "slots")!).Cast<object>()
                    .Single(slot => (int)Get(slot, "Index")! == info.Index);
                var config = Get(compiled, "Config")!;
                var masks = signalOracle.GetProperty("aspects").EnumerateObject().ToDictionary(
                    aspect => int.Parse(aspect.Name), aspect => aspect.Value.EnumerateArray().Select(i => i.GetInt32()).ToArray());
                var displayable = ((IEnumerable)Get(config, "DisplayableStates")!).Cast<string>().ToHashSet();
                uint overlap = BitConverter.SingleToUInt32Bits((float)Get(config, "OverlapTag")!);
                check("Driver binds the ordinary native scheduler, exact states and overlap for the local signal",
                    projection.ActorAliases.TryGetValue("route:" + alias, out var actorAlias) && actorAlias == member &&
                    host.NativeSignalSchedules.ContainsKey(info.Index) && Get(config, "DefaultAdmission") is true &&
                    Get(config, "Scripted") is false && displayable.SetEquals(masks.Keys.Select(i => i.ToString())) &&
                    overlap == 0x41aa0001u && Get(config, "OverlapTC") is true &&
                    Get(config, "AlwaysControlled") is false && Get(config, "DoubleBlocking") is true,
                    new { info.Index, info.Kuid, Alias = alias, Overlap = overlap.ToString("x8"), States = displayable });
                var lighting = SceneLightingSystem.For(tracksideDriver);
                var mount = (Matrix4)Call(tracksideDriver, "LightingPlacementTransform", projected!.PlacementIndices.Single())!;
                for (int wait = 0; wait < 36 && !host.States[info.Index].Decided; wait++) Pump(1);
                var scheduled = host.States.ToArray();
                var draw = new List<SignalLampDraw>();
                bool Matches(int[] mask) => draw.Count == mask.Length && draw.Zip(mask).All(pair =>
                    pair.First.TexturePath is { } path && Path.GetFileName(path) == coldTextures[pair.Second] &&
                    (pair.First.Center - Vector3.TransformPosition(authoredLamps[pair.Second], mount)).Length < .0001f);
                var live = scheduled[info.Index];
                lighting.Build(sim, [info], scheduled, 0, draw);
                check("Live Driver selects an authored aspect and draws its coronas", live.Decided && live.Lit &&
                    masks.TryGetValue(live.State, out var active) && Matches(active),
                    new { info.Index, live.State, live.Decided, live.Lit, Draws = draw.Count, live.Reason });
                foreach (var (aspectState, mask) in masks.Append(new KeyValuePair<int, int[]>(15, [])))
                {
                    scheduled[info.Index] = new GslSignalState { Index = info.Index, State = aspectState, Decided = true, Lit = true };
                    lighting.Build(sim, [info], scheduled, 0, draw);
                    check("Driver renderer selects exact authored lamp positions and mask order", Matches(mask),
                        new { info.Index, State = aspectState, Mask = mask, Draws = draw.Count });
                }''')

if __name__ == "__main__":
    with Path(sys.argv[1]).open("x", encoding="utf-8") as output:
        output.write(source)
