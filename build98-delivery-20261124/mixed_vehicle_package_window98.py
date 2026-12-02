"""Open and save both independently authored portable vehicles in the shared Windows fixture."""

from pathlib import Path
import sys

from passive_track_objects_window98 import replace, source


start = '        if (Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_PACKAGE") is { })'
end = '        if (Environment.GetEnvironmentVariable("B98_FIND_STOCK_WORLD_ORIGIN") == "1")'
old_branch = source[source.index(start):source.index(end)]
mixed_branch = '''        if (Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_PACKAGE") is string mixedPackage)
        {
            using var archive = System.IO.Compression.ZipFile.OpenRead(mixedPackage);
            using var descriptor = JsonDocument.Parse(archive.GetEntry("package.json")!.Open());
            var rows = descriptor.RootElement.GetProperty("assets").EnumerateArray().ToArray();
            string Key(JsonElement entry) => $"{entry.GetProperty("user").GetInt32()}:{entry.GetProperty("content").GetUInt32()}:{entry.GetProperty("version").GetUInt32()}";
            string[] keys = rows.Where(row => row.GetProperty("kind").GetString() == "traincar").Select(Key).ToArray();
            string resourceRoot = Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_ASSETS")!;
            var packageInventory = ImportedContentInventory98.Read(resourceRoot, state);
            check("Normal pre-window startup registers all five mixed-package rows and both Railyard identities",
                packageInventory.Rows.Select(row => row.Kuid).ToHashSet().SetEquals(rows.Select(Key)) &&
                keys.All(key => packageInventory.Find(key).Single().RailyardManifestSha256?.Length == 64),
                string.Join(", ", packageInventory.Rows.Select(row => row.Kuid)));

            var routeMenu = (ShellMenuModel)Get(window, "_shellMenu")!;
            var stateType = window.GetType().GetField("_shellState", Members)!.FieldType;
            Call(window, "SelectBrowserRoute", routeMenu.Routes.Single(route => route.Id == "outback-australia"));
            Call(window, "SetShellState", Enum.Parse(stateType, "Routes"), "Mixed local vehicle placement");
            HostControl("browser-edit");
            Call(window, "ShellSyntheticClick", "browser-edit");
            Until(() => State() == "Surveyor");
            Pump(4);

            var trainEditor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
            var trainDesktop = Get(window, "_surveyorDesktop90")!;
            byte activeLayer = (byte)Get(trainDesktop, "ActiveLayer")!;
            int layerFlags = Convert.ToInt32(Call(trainEditor, "EffectiveLayerFlags", activeLayer));
            if ((layerFlags & 2) != 0) Call(trainEditor, "SetLayerLocked", activeLayer, false);
            if ((layerFlags & 4) != 0) Call(trainEditor, "ToggleEffectiveLayerVisibility28", activeLayer);
            var stockPalette = ((IEnumerable<NativeTrainStock93>)Get(trainEditor, "NativeStockPalette93")!).ToArray();
            var stocks = keys.Select(key => stockPalette.Single(stock => stock.Vehicle.Resource.ToString() == key)).ToArray();
            check("The actual Surveyor Add stock palette retains both exact native donors",
                stocks.All(stock => stock.InstalledMember.Contains("/.portable/", StringComparison.Ordinal)),
                string.Join(", ", stocks.Select(stock => stock.InstalledMember)));
            Call(trainEditor, "RequireTrainRoute93");
            var rail = (NativeAuthoredTrackRoute)Get(Get(trainEditor, "_trainRoute93")!, "Route")!;
            var source = (SurveyorSourcePacket20)Get(trainEditor, "CurrentSource20")!;
            var existing = ((IEnumerable<NativeEditorTrain93>)Get(trainEditor, "NativeTrains93")!).SelectMany(train => train.Vehicles)
                .Select(car => car.Coordinate.Edge).ToHashSet();
            var span = source.Links.Values.Where(link => link.Kind == "tSkt" && !existing.Contains((int)link.Id) &&
                Call(trainEditor, "IsTracksideRail98", link.Id) is true)
                .Select(link => (Id: (int)link.Id, Length: rail.TryLength((int)link.Id, out var metres) ? metres : 0))
                .Where(link => link.Length > 110f).OrderBy(link => link.Length).First();
            var placed = stocks.Select((stock, i) => trainEditor.PlaceNativeStock93(stock.Key,
                new NativeTrackCoordinate(span.Id, span.Length * (.26f + .48f * i), true), activeLayer)).ToArray();
            Pump(5);
            string savedEnvelope = Call(window, "SaveSurveyorCopy98") as string ??
                throw new InvalidOperationException("Mixed vehicle Manual Save refused: " + Message());
            string Bank(string envelope) => Path.Combine(envelope, "native", "route", "mapfile.trc");
            byte[] manualBank = File.ReadAllBytes(Bank(savedEnvelope));
            bool ExactCars(byte[] bytes) => new NativeTrainAuthoringBank93(bytes, false).Read()
                .Where(train => placed.Contains(train.Key)).OrderBy(train => Array.IndexOf(placed, train.Key))
                .Select(train => train.Vehicles.Single().Resource.ToString()).SequenceEqual(keys);
            check("Manual Save writes both exact original-format vehicle revisions", ExactCars(manualBank),
                Convert.ToHexString(SHA256.HashData(manualBank)));
            Call(window, "StartDriverFromSurveyor96");
            Until(() => Get(window, "_svDriverEnvelope98") is string || State() is "Driver" or "Paused" ||
                State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
            string handoff = Get(window, "_svDriverEnvelope98") as string ??
                throw new InvalidOperationException("Mixed vehicle F2 save refused: " + Message());
            Until(() => State() is "Driver" or "Paused" || State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
            check("F2 opens the saved route in Driver", State() is "Driver" or "Paused", Message());
            if (State() is not ("Driver" or "Paused")) return;
            Pump(6);
            byte[] replay = File.ReadAllBytes(Bank(handoff));
            check("F2 preserves the native TRC bytes for both prepared vehicles", ExactCars(replay) && replay.SequenceEqual(manualBank),
                Convert.ToHexString(SHA256.HashData(replay)));
            var world = (TrainSim)Get(window, "_sim")!;
            var cars = world.Trains.SelectMany(train => train.Vehicles).ToArray();
            string Family(string key) => key[..key.LastIndexOf(':')];
            check("Driver constructs the authored diesel and passive wagon with their original mass and power",
                keys.Select(Family).All(key => cars.Count(car => car.Spec.Traincar == key && car.SourceGeometry is not null) == 1) &&
                cars.Any(car => keys.Select(Family).Contains(car.Spec.Traincar) && car.Spec.Powered && car.Spec.MassKg == 48000f) &&
                cars.Any(car => keys.Select(Family).Contains(car.Spec.Traincar) && !car.Spec.Powered && car.Spec.MassKg == 18000f),
                string.Join(", ", cars.Where(car => keys.Select(Family).Contains(car.Spec.Traincar)).Select(car => car.Spec.Traincar)));
            return;
        }
'''
source = replace(source, old_branch, mixed_branch)
with Path(sys.argv[1]).open("x", encoding="utf-8", newline="\n") as target:
    target.write(source)
