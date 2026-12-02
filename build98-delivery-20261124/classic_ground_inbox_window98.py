"""Adapt the shared functional window to raw groundtexture intake and real Paint Save/F2."""

from pathlib import Path
import sys

from passive_track_objects_window98 import replace, source


first = '        if (Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_PACKAGE") is { })'
last = '        if (Environment.GetEnvironmentVariable("B98_FIND_STOCK_WORLD_ORIGIN") == "1")'
original = source[source.index(first):source.index(last)]
source = replace(source, original, '''        if (Environment.GetEnvironmentVariable("B98_RAW_GROUND_FIXTURE") is string groundFixture)
        {
            using var spec = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(groundFixture, "fixture.json")));
            var authored = spec.RootElement.GetProperty("assets").EnumerateArray().ToArray();
            string GroundKey(JsonElement row) => row.GetProperty("kuid").GetString()!;
            var keys = authored.Take(2).Select(row => new SurveyorNativeKuid(row.GetProperty("content").GetUInt32(), Packed)).ToArray();
            string resources = Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_ASSETS")!;
            var imported = ImportedContentInventory98.Read(resources, state);
            bool preparedControl = Environment.GetEnvironmentVariable("B98_RAW_GROUND_PREPARED_CONTROL") == "1";
            bool hashWrapper = Environment.GetEnvironmentVariable("B98_RAW_GROUND_WINDOW_HASH_WRAPPER") == "1";
            check(preparedControl ? "Normal startup installed the same three authors through the existing Python package receiver" :
                hashWrapper ? "Normal startup installed both ground owners from the raw hash-owners wrapper plus their plain loose provider" :
                    "Normal startup installed both raw CDP2 ground owners plus their plain loose provider",
                authored.All(row => imported.Find(GroundKey(row)).SingleOrDefault() is { Kind: "groundtexture" }),
                string.Join(", ", imported.Rows.Select(row => row.Kuid)));

            Call(window, "CreateBlankRoute96", "Native Imported Paint Acceptance", "Default", "Europe", "1:87 HO", "metric");
            Until(() => State() == "Surveyor");
            Pump(10);
            var paintDesktop = Get(window, "_surveyorDesktop90")!;
            var paintEditor = Get(window, "_surveyorEditor90")!;
            var paintBoard = ((IEnumerable<SurveyorGndFast96.Board>)Call(paintEditor, "Boards96")!).Single();
            byte paintLayer = (byte)Get(paintDesktop, "ActiveLayer")!;
            int layerFlags = Convert.ToInt32(Call(paintEditor, "EffectiveLayerFlags", paintLayer));
            if ((layerFlags & 2) != 0) Call(paintEditor, "SetLayerLocked", paintLayer, false);
            if ((layerFlags & 4) != 0) Call(paintEditor, "ToggleEffectiveLayerVisibility28", paintLayer);
            Vector3 Point(int x, int y) => new(paintBoard.X * 720 + x, paintBoard.Height(x / 10 + 2, y / 10 + 2), -(paintBoard.Y * 720 + y));
            var sites = new[] { (X: 300, Y: 360), (X: 420, Y: 360) };
            Vector3 middle = Point(360, 360);
            byte[] CurrentGround() => ((IDictionary<string, byte[]>)Call(paintEditor, "CurrentFiles")!)["route/mapfile.gnd"];
            string Digest(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
            byte[] unchanged = CurrentGround();

            object? PaintControl(string id) => ((IEnumerable)Get(paintDesktop, "_controls")!).Cast<object>()
                .LastOrDefault(item => Equals(Get(item, "Id"), id));
            void TouchControl(string id)
            {
                Pump(3);
                var control = PaintControl(id) ?? throw new InvalidOperationException("No visible Paint control " + id);
                TapHostPixel(new Vector2((float)Get(control, "X")! + (float)Get(control, "Width")! / 2,
                    (float)Get(control, "Y")! + (float)Get(control, "Height")! / 2));
            }
            void TouchWorld(Vector3 target)
            {
                Call(window, "TeleportCamera", target, new Vector3(0, 140, 55));
                Pump(6);
                var pixel = (Vector2?)Call(window, "ProjectSurveyorUi96", target) ??
                    throw new InvalidOperationException("The paint site is outside the real Surveyor view.");
                TapHostPixel(pixel);
            }
            TouchControl("sv93-tab:M_PT");
            Until(() => Get(paintDesktop, "DrawerSettled98") is true);
            Pump(3);
            TouchControl("sv98-palette-header:TXTF");
            foreach (char symbol in "Test Ground") Call(window, "OnTextInput", new TextInputEventArgs(symbol));
            Pump(4);
            var catalogue = ((IEnumerable<SurveyorNativeKuid>)Get(paintEditor, "GroundPalette18")!).ToArray();
            check("Searching the real Surveyor Paint thumbnail catalogue exposes both exact native revisions",
                Equals(Get(paintDesktop, "_paintCatalogueQuery98"), "Test Ground") &&
                keys.All(key => catalogue.Count(row => row == key) == 1 && PaintControl("sv94-paint:" + key) is not null),
                string.Join(", ", keys.Select(key => key.ToString())));
            Set(paintDesktop, "BrushRadius", 40f);
            var paths = new string[keys.Length];
            var editScene = (Scene)Get(window, "_scene")!;
            for (int i = 0; i < keys.Length; i++)
            {
                string id = "sv94-paint:" + keys[i];
                TouchControl(id);
                check("The visible palette row selects the intended Paint tool and revision " + keys[i],
                    Equals(Get(paintDesktop, "_paintAsset18"), keys[i]) && Equals(Get(paintDesktop, "Tool"), SurveyorEditorTool.Paint), id);
                paths[i] = (string)Call(paintEditor, "GroundTexturePath94", keys[i])!;
                TouchWorld(Point(sites[i].X, sites[i].Y));
            }
            int Weight(SurveyorNativeGround bank, int site, SurveyorNativeKuid kuid)
            {
                int slot = Array.IndexOf(bank.PaletteAt(paintBoard.X, paintBoard.Y).ToArray(), kuid);
                if (slot < 0) return 0;
                return bank.VertexAt(paintBoard.X, paintBoard.Y, sites[site].X / 10 + 2, sites[site].Y / 10 + 2).Materials
                    .Where(material => material.Slot == slot).Sum(material => material.Weight);
            }
            bool IsPainted(byte[] bytes)
            {
                var bank = new SurveyorNativeGround(bytes);
                return Weight(bank, 0, keys[0]) > 0 && Weight(bank, 1, keys[1]) > 0 &&
                    Weight(bank, 1, keys[0]) == 0 && Weight(bank, 0, keys[1]) == 0;
            }
            bool TextureMatches(Scene scene, int index) => scene.Assets.Textures.TryGetValue(paths[index], out TextureImage? image) &&
                image.Width == authored[index].GetProperty("width").GetInt32() && image.Height == authored[index].GetProperty("height").GetInt32() &&
                Digest(image.Rgba) == authored[index].GetProperty("rgbaSha256").GetString();
            byte[] painted = CurrentGround();
            check("Two real brush strokes write different nonzero native weights at their own terrain vertices",
                !unchanged.SequenceEqual(painted) && IsPainted(painted), Digest(painted));
            check("Surveyor binds both exact source RGBA surfaces and creates the live terrain texture array", paths.Distinct().Count() == keys.Length &&
                Enumerable.Range(0, keys.Length).All(i => TextureMatches(editScene, i)) && editScene.GroundArray != null, string.Join(", ", paths));

            Call(window, "TeleportCamera", middle, new Vector3(0, 180, 75));
            Pump(6);
            Call(window, "CaptureUiReference74", "raw-classic-ground-surveyor");

            uint PointOnRail(int x)
            {
                var position = SurveyorNativeCoordinate.FromLocal((short)paintBoard.X, (short)paintBoard.Y, x, 280, Point(x, 280).Y);
                return (uint)Call(paintEditor, "CreateTrackPoint18", position, paintLayer)!;
            }
            Call(paintEditor, "BeginTrackStroke20", paintLayer);
            Call(paintEditor, "CreateTrackStretch20", PointOnRail(310), PointOnRail(410), Rail, paintLayer, false, (byte)0, (byte)1, true);
            Call(paintEditor, "EndStroke");
            string manualSave = Call(window, "SaveSurveyorCopy98") as string ?? throw new InvalidOperationException("Manual save: " + Message());
            string Gnd(string save) => Path.Combine(save, "native", "route", "mapfile.gnd");
            byte[] manualBytes = File.ReadAllBytes(Gnd(manualSave));
            check("Manual Save preserves both exact painted KUIDs and cell weights", IsPainted(manualBytes), Digest(manualBytes));
            Call(window, "StartDriverFromSurveyor96");
            Until(() => Get(window, "_svDriverEnvelope98") is string || State() is "Driver" or "Paused");
            string f2Save = Get(window, "_svDriverEnvelope98") as string ?? throw new InvalidOperationException("F2 save: " + Message());
            byte[] f2Bytes = File.ReadAllBytes(Gnd(f2Save));
            Until(() => State() is "Driver" or "Paused" || State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
            check("F2 opens the painted route in Driver", State() is "Driver" or "Paused", Message());
            if (State() is not ("Driver" or "Paused")) return;
            Pump(6);
            check("F2 consumes the byte-identical manually saved GND, including both exact ground identities and cells",
                f2Bytes.SequenceEqual(manualBytes) && IsPainted(f2Bytes), Digest(f2Bytes));
            var reloadedScene = (Scene)Get(window, "_scene")!;
            var terrain = reloadedScene.Assets.Ground!;
            check("Driver resolves both painted materials to their exact source RGBA pixels and a live GPU ground array",
                Enumerable.Range(0, keys.Length).All(i => TextureMatches(reloadedScene, i) && terrain.Palette.Contains(paths[i]) &&
                terrain.PaletteMaterials.Any(id => reloadedScene.Assets.Materials[id].Texture == paths[i])) && reloadedScene.GroundArray != null,
                string.Join(", ", paths));
            for (int step = 0; step < 6 && Get(window, "_quickDriveTipOpen") is true; step++)
            { Call(window, "AcceptQuickDriveTip"); Pump(2); }
            if (Get(window, "_quickDriveOpen") is true) Call(window, "CloseQuickDrive");
            Pump(3);
            Call(window, "TeleportCamera", middle, new Vector3(0, 180, 75));
            Call(window, "CaptureUiReference74", "raw-classic-ground-driver");
            foreach (string phase in new[] { "surveyor", "driver" })
            {
                string capturePath = Path.Combine(output, "captures", "raw-classic-ground-" + phase + ".png");
                var render = StbImageSharp.ImageResult.FromMemory(File.ReadAllBytes(capturePath), StbImageSharp.ColorComponents.RedGreenBlueAlpha);
                int cyan = 0, rose = 0;
                for (int y = render.Height / 4; y < 3 * render.Height / 4; y++)
                for (int x = render.Width / 4; x < 3 * render.Width / 4; x++)
                {
                    int offset = (y * render.Width + x) * 4;
                    int r = render.Data[offset], g = render.Data[offset + 1], b = render.Data[offset + 2];
                    if (g > r + 34 && b > r + 44) cyan++;
                    if (r > g + 42 && b > g + 34) rose++;
                }
                check("The live " + phase + " render shows both authored terrain colors in the central world area",
                    cyan > 1000 && rose > 1000, $"cyan={cyan} rose={rose}");
            }
            return;
        }
''')
source = replace(source, '        string output = args[1];\n', '''        if (Environment.GetEnvironmentVariable("B98_RAW_GROUND_WINDOW_COMPILE_ONLY") == "1") return 0;
        string output = args[1];
''')

stage_start = '            string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");'
stage_end = '            DebugLog.Install();'
original = source[source.index(stage_start):source.index(stage_end)]
source = replace(source, original, '''            string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");
            Directory.CreateDirectory(inbox);
            string groundFixture = Environment.GetEnvironmentVariable("B98_RAW_GROUND_FIXTURE")!;
            string resources = Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_ASSETS")!;
            var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.NonPublic | BindingFlags.Static)!;
            if (Environment.GetEnvironmentVariable("B98_RAW_GROUND_PREPARED_CONTROL") == "1")
                File.Copy(Path.Combine(groundFixture, "python-stock-control.tlkuid"), Path.Combine(inbox, "python-stock-control.tlkuid"));
            else
            {
                string loose = Directory.GetFiles(Path.Combine(groundFixture, "provider"), "config.txt", SearchOption.AllDirectories).Single();
                CopyFixture(Path.GetDirectoryName(loose)!, Path.Combine(inbox, "loose-ground-provider"));
                startup.Invoke(null, [resources, state]);
                if (Environment.GetEnvironmentVariable("B98_RAW_GROUND_WINDOW_HASH_WRAPPER") == "1")
                    CopyFixture(Path.Combine(groundFixture, "hash-owners"), Path.Combine(inbox, "hash-owners"));
                else File.Copy(Path.Combine(groundFixture, "paint-pair.cdp2"), Path.Combine(inbox, "paint-pair.cdp2"));
            }
            startup.Invoke(null, [resources, state]);
''')

with Path(sys.argv[1]).open("x", encoding="utf-8", newline="\n") as target:
    target.write(source)
