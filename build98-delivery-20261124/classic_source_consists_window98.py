"""Generate the visible raw Classic consist replay from the shared Windows harness."""

from pathlib import Path
import sys

from passive_track_objects_window98 import replace, source


first = '        if (Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_PACKAGE") is { })'
last = '        if (Environment.GetEnvironmentVariable("B98_FIND_STOCK_WORLD_ORIGIN") == "1")'
original = source[source.index(first):source.index(last)]
branch = '''        if (Environment.GetEnvironmentVariable("B98_RAW_CONSIST_FIXTURE") is string rawFixture)
        {
            using var fixtureDocument = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(rawFixture, "fixture.json")));
            var sourceRows = fixtureDocument.RootElement.GetProperty("expected").EnumerateArray().ToArray();
            string Key(JsonElement row) => row.GetProperty("kuid").GetString()!;
            string Name(JsonElement row) => row.GetProperty("name").GetString()!;
            (string, bool)[] Formation(JsonElement row) => row.GetProperty("vehicles").EnumerateArray()
                .Select(car => (Key(car), !car.GetProperty("facing").GetBoolean())).ToArray();

            string resourceRoot = Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_ASSETS")!;
            var packageInventory = ImportedContentInventory98.Read(resourceRoot, state);
            check("Normal Windows startup imported the raw CDP2 and lists both authored consists once",
                sourceRows.All(row => packageInventory.Find(Key(row)).Count == 1) &&
                !File.Exists(Path.Combine(state, "UserData", "editing", "kuid-inbox", "two-consists.cdp2")),
                string.Join(", ", packageInventory.Rows.Select(row => row.Kuid)));

            if (Environment.GetEnvironmentVariable("B98_RAW_CONSIST_WINDOW_PHASE") == "remove")
            {
                string removalKey = Key(sourceRows[0]);
                TapHost("main-content");
                Until(() => Get(window, "_importedInventory98") is not null && Get(window, "_importedRead98") is null);
                TapHost("imported98-section-2");
                TapHost("imported98-details-" + removalKey);
                check("The real Windows Imported Content Trains row selects the exact removable preset",
                    Get(window, "_importedSelected98") is ImportedContentRow98 selected && selected.Kuid == removalKey &&
                    selected.Section == "Trains" && selected.Name == Name(sourceRows[0]), removalKey);
                check("The desktop preset displays an enabled Remove on Restart button with no Android picker callback",
                    Get(HostControl("imported98-remove"), "Enabled") is true, removalKey);
                Call(window, "CaptureUiReference74", "raw-classic-consists-imported-content-removal");
                TapHost("imported98-remove");
                Until(() => Get(window, "_importedRemoval98") is null && Get(window, "_importedStatus98") is string status &&
                    !status.StartsWith("Checking", StringComparison.Ordinal));
                string removalStatus = (string?)Get(window, "_importedStatus98") ?? "";
                check("Clicking Remove on Restart queues the exact preset and leaves its current registration intact",
                    removalStatus.StartsWith("Removal queued.", StringComparison.Ordinal) &&
                    ImportedContentInventory98.Read(resourceRoot, state).Find(removalKey).Count == 1, removalStatus);
                return;
            }

            var routeMenu = (ShellMenuModel)Get(window, "_shellMenu")!;
            var stateType = window.GetType().GetField("_shellState", Members)!.FieldType;
            Call(window, "SelectBrowserRoute", routeMenu.Routes.Single(route => route.Id == "outback-australia"));
            Call(window, "SetShellState", Enum.Parse(stateType, "Routes"), "Raw Classic consists");
            TapHost("browser-edit");
            Until(() => State() == "Surveyor");
            Pump(5);

            var consistEditor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
            var consistDesktop = Get(window, "_surveyorDesktop90")!;
            byte activeLayer = (byte)Get(consistDesktop, "ActiveLayer")!;
            int layerFlags = Convert.ToInt32(Call(consistEditor, "EffectiveLayerFlags", activeLayer));
            if ((layerFlags & 2) != 0) Call(consistEditor, "SetLayerLocked", activeLayer, false);
            if ((layerFlags & 4) != 0) Call(consistEditor, "ToggleEffectiveLayerVisibility28", activeLayer);
            object? Control(string prefix) => ((IEnumerable)Get(consistDesktop, "_controls")!).Cast<object>()
                .LastOrDefault(item => ((string)Get(item, "Id")!).StartsWith(prefix, StringComparison.Ordinal));
            void TapControl(string prefix)
            {
                Pump(3);
                var control = Control(prefix) ?? throw new InvalidOperationException("No visible Surveyor control " + prefix + "; " + Get(consistDesktop, "Status"));
                TapHostPixel(new Vector2((float)Get(control, "X")! + (float)Get(control, "Width")! / 2,
                    (float)Get(control, "Y")! + (float)Get(control, "Height")! / 2));
            }
            TapControl("sv93-tab:M_TN");
            Until(() => Get(consistDesktop, "DrawerSettled98") is true);
            TapControl("sv93:XCON:");
            Until(() => Get(consistDesktop, "_trainConsistMode93") is true);
            Pump(3);
            var visibleRows = ((IEnumerable<(string Key, string Name, Action Pick, bool Selected)>)Get(consistDesktop, "_paletteTypeaheadRows98")!).ToArray();
            check("The rendered Surveyor Consists catalogue contains both exact authored names once",
                sourceRows.All(row => visibleRows.Count(item => item.Key == Key(row) && item.Name == Name(row)) == 1),
                string.Join(", ", visibleRows.Where(item => sourceRows.Any(row => Key(row) == item.Key)).Select(item => item.Name)));

            void Reveal(string key)
            {
                int index = Array.FindIndex(visibleRows, row => row.Key == key);
                if (index < 0) throw new InvalidOperationException("The rendered list omitted " + key);
                string control = "sv93-list:" + key;
                for (int step = 0; step <= visibleRows.Length && Control(control) is null; step++)
                {
                    int before = (int)Get(consistDesktop, "_listScroll93")!;
                    TapControl(index < before ? "sv93-list-up" : "sv93-list-down");
                    int after = (int)Get(consistDesktop, "_listScroll93")!;
                    if (after == before && Control(control) is null)
                        throw new InvalidOperationException($"Surveyor list stopped at {after} before reaching {key} (row {index}).");
                }
            }

            Call(consistEditor, "RequireTrainRoute93");
            var rail = (NativeAuthoredTrackRoute)Get(Get(consistEditor, "_trainRoute93")!, "Route")!;
            var packet = (SurveyorSourcePacket20)Get(consistEditor, "CurrentSource20")!;
            var occupied = consistEditor.NativeTrains93.SelectMany(train => train.Vehicles).Select(car => car.Coordinate.Edge).ToHashSet();
            var spans = packet.Links.Values.Where(link => link.Kind == "tSkt" && !occupied.Contains((int)link.Id) &&
                Call(consistEditor, "IsTracksideRail98", link.Id) is true)
                .Select(link => (Edge: (int)link.Id, Length: rail.TryLength((int)link.Id, out float distance) ? distance : 0f))
                .Where(span => span.Length > 120f).OrderBy(span => span.Length).ToArray();
            var picked = new List<NativeEditorTrainKey93>();
            foreach (var row in sourceRows)
            {
                string key = Key(row);
                Reveal(key);
                Call(window, "CaptureUiReference74", "raw-classic-consists-surveyor-list-" + picked.Count);
                TapControl("sv93-list:" + key);
                bool selected = Equals(Get(consistDesktop, "_installedConsist98"), key);
                check("The scrolled visible Surveyor row can select " + Name(row), selected, key);
                if (!selected) throw new InvalidOperationException("Rendered row selection did not select " + key);
                if (Get(consistDesktop, "_trainPlacementArmed93") is not true) TapControl("sv93:XADD:");
                SurveyorWorldRay Aim(int edge, float distance)
                {
                    Vector3 point = rail.Position(new NativeTrackCoordinate(edge, distance, true));
                    return new SurveyorWorldRay(point + 24f * Vector3.UnitY, -Vector3.UnitY);
                }
                var position = spans.Where(span => !occupied.Contains(span.Edge))
                    .Select(span => (span.Edge, Ray: Aim(span.Edge, .63f * span.Length)))
                    .First(span => Call(consistEditor, "PickNativeTrainFrontPlane93", span.Ray) is NativeTrackCoordinate target && target.Edge == span.Edge);
                if (Call(consistDesktop, "DispatchNativeTrainPointer93", position.Ray) is not true ||
                    Get(consistDesktop, "SelectedNativeTrain93") is not NativeEditorTrainKey93 train || picked.Contains(train))
                    throw new InvalidOperationException("Native Consist Add did not place " + key + "; " + Get(consistDesktop, "Status"));
                picked.Add(train);
                occupied.Add(position.Edge);
                Pump(3);
                var open = consistEditor.NativeTrains93.Single(item => item.Key == train);
                check("The selected authored consist places its repeated exact stock and original facing: " + Name(row),
                    open.Vehicles.Select(car => (car.Resource.ToString(), car.Reversed)).SequenceEqual(Formation(row)),
                    string.Join(", ", open.Vehicles.Select(car => $"{car.Resource}/{car.Reversed}")));
            }

            string saved = Call(window, "SaveSurveyorCopy98") as string ??
                throw new InvalidOperationException("Raw Classic consist manual Save refused: " + Message());
            string Bank(string envelope) => Path.Combine(envelope, "native", "route", "mapfile.trc");
            byte[] savedBank = File.ReadAllBytes(Bank(saved));
            bool HasFormations(byte[] bytes)
            {
                var trains = new NativeTrainAuthoringBank93(bytes, false).Read();
                return sourceRows.Select((row, i) => trains.Single(train => train.Key == picked[i]).Vehicles
                    .Select(car => (car.Resource.ToString(), car.Reversed)).SequenceEqual(Formation(row))).All(pass => pass);
            }
            check("Manual Save writes the exact six cars, revisions, order, and facing to native TRC", HasFormations(savedBank),
                Convert.ToHexString(SHA256.HashData(savedBank)));
            Call(window, "StartDriverFromSurveyor96");
            Until(() => Get(window, "_svDriverEnvelope98") is string || State() is "Driver" or "Paused" ||
                State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
            string handoff = Get(window, "_svDriverEnvelope98") as string ?? throw new InvalidOperationException("Missing F2 save envelope.");
            Until(() => State() is "Driver" or "Paused" || State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
            check("F2 opens the saved physical roster in Driver", State() is "Driver" or "Paused", Message());
            if (State() is not ("Driver" or "Paused")) return;
            Pump(6);
            byte[] driverBank = File.ReadAllBytes(Bank(handoff));
            check("F2 receives byte-identical TRC and both formations survive readback", driverBank.SequenceEqual(savedBank) && HasFormations(driverBank),
                Convert.ToHexString(SHA256.HashData(driverBank)));
            var simulation = (TrainSim)Get(window, "_sim")!;
            var consistVehicles = simulation.Trains.SelectMany(train => train.Vehicles).ToArray();
            check("Driver instantiates four powered diesels and two wagons with source geometry",
                consistVehicles.Count(car => car.Spec.Traincar == "8123456:403171" && car.Spec.Powered && car.SourceGeometry is not null) == 4 &&
                consistVehicles.Count(car => car.Spec.Traincar == "8123456:403174" && !car.Spec.Powered && car.SourceGeometry is not null) == 2,
                string.Join(", ", consistVehicles.Where(car => car.Spec.Traincar.StartsWith("8123456:", StringComparison.Ordinal)).Select(car => car.Spec.Traincar)));
            return;
        }
'''
source = replace(source, original, branch)
source = replace(source, '            PickLocalKuidPackage98 = () => pickerRequests++,\n', '')
source = replace(source, '        string output = args[1];\n', '''        if (Environment.GetEnvironmentVariable("B98_RAW_CONSIST_WINDOW_COMPILE_ONLY") == "1") return 0;
        string output = args[1];
''')
source = replace(source, '        string state = Path.Combine(output, "state");\n', '''        string? reusedState = Environment.GetEnvironmentVariable("B98_RAW_CONSIST_WINDOW_REUSE_STATE");
        string state = reusedState ?? Path.Combine(output, "state");
''')

stage_start = '            string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");'
stage_end = '            DebugLog.Install();'
original = source[source.index(stage_start):source.index(stage_end)]
source = replace(source, original, '''            string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");
            Directory.CreateDirectory(inbox);
            string rawFixture = Environment.GetEnvironmentVariable("B98_RAW_CONSIST_FIXTURE")!;
            string assets = Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_ASSETS")!;
            var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.NonPublic | BindingFlags.Static)!;
            void StartOrdinary() => startup.Invoke(null, [assets, state]);
            void Drop(string name) => File.Copy(Path.Combine(rawFixture, name), Path.Combine(inbox, name));
            if (reusedState == null)
            {
                Drop("8123456-403171-2.tlkuid");
                Drop("8123456-403174-2.tlkuid");
            }
            else
            {
                const string withdrawn = "8123456:410081:2";
                StartOrdinary();
                var inventory = ImportedContentInventory98.Read(assets, state);
                byte[] originalRaw = File.ReadAllBytes(Path.Combine(rawFixture, "two-consists.cdp2"));
                string retained = Path.Combine(state, "UserData", "editing", "classic-source-imports");
                bool valid = inventory.Find(withdrawn).Count == 0 && inventory.Find("8123456:410082:3").Count == 1 &&
                    Directory.GetFiles(retained, "two-consists.cdp2", SearchOption.AllDirectories).Count(path =>
                        File.ReadAllBytes(path).SequenceEqual(originalRaw)) == 1;
                checks.Add(("Cold Windows startup applies the clicked portable removal and retains the peer and original raw source", valid, withdrawn));
                if (!valid) throw new InvalidOperationException("The actual Windows removal action did not withdraw just its own preset.");
            }
            Drop("two-consists.cdp2");
            StartOrdinary();
''')

with Path(sys.argv[1]).open("x", encoding="utf-8", newline="\n") as target:
    target.write(source)
