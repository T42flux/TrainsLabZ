"""Run the retained real Surveyor placement and F2 proof from a dropped prepared folder."""

from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

from passive_track_objects_window98 import replace


HERE = Path(__file__).resolve().parent
with TemporaryDirectory(prefix="trainzlab-prepared-folder-window-") as temporary:
    source_path = Path(temporary) / "mixed-window.cs"
    subprocess.run([sys.executable, "-B", str(HERE / "mixed_vehicle_package_window98.py"), str(source_path)], check=True)
    source = source_path.read_text(encoding="utf-8")

source = replace(source, '''        if (Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_PACKAGE") is string mixedPackage)
        {
            using var archive = System.IO.Compression.ZipFile.OpenRead(mixedPackage);
            using var descriptor = JsonDocument.Parse(archive.GetEntry("package.json")!.Open());''', '''        if (Environment.GetEnvironmentVariable("B98_WIN_PREPARED_FIXTURE") is string preparedSource)
        {
            string originalFolder = Path.Combine(preparedSource, "mixed-folder");
            using var descriptor = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(originalFolder, "package.json")));''')
source = replace(source, '''            var routeMenu = (ShellMenuModel)Get(window, "_shellMenu")!;
''', '''            string userData = Path.Combine(state, "UserData");
            string receivedFolder = Path.Combine(userData, "editing", "kuid-inbox", "Mixed prepared test folder");
            string archiveRoot = Path.Combine(userData, "editing", "classic-source-imports");
            string[] retainedManifests = Directory.Exists(archiveRoot)
                ? Directory.GetFiles(archiveRoot, "package.json", SearchOption.AllDirectories) : [];
            check("Windows startup archived the actual prepared folder under its original name and manifest bytes",
                !Directory.Exists(receivedFolder) && retainedManifests.Length == 1 &&
                Path.GetFileName(Path.GetDirectoryName(retainedManifests[0])) == "Mixed prepared test folder" &&
                File.ReadAllBytes(retainedManifests[0]).SequenceEqual(File.ReadAllBytes(Path.Combine(originalFolder, "package.json"))), null);

            var routeMenu = (ShellMenuModel)Get(window, "_shellMenu")!;
''')
source = replace(source, '''            var trainDesktop = Get(window, "_surveyorDesktop90")!;
''', '''            var trainDesktop = Get(window, "_surveyorDesktop90")!;
            var ordinaryPaint = new SurveyorNativeKuid(193001, Packed);
            var ordinaryObject = new SurveyorNativeKuid(193002, Packed);
            var ordinarySpline = new SurveyorNativeKuid(193003, Packed);
            string paintPath = (string)Call(trainEditor, "GroundTexturePath94", ordinaryPaint)!;
            var editScene = (Scene)Get(window, "_scene")!;
            check("The same folder's exact paint, scenery and spline are offered by the actual Surveyor palettes",
                ((IEnumerable<SurveyorNativeKuid>)Get(trainEditor, "GroundPalette18")!).Contains(ordinaryPaint) &&
                ((IEnumerable<SurveyorNativeKuid>)Get(trainEditor, "TrackPalette18")!).Contains(ordinarySpline) &&
                ((IEnumerable)Get(trainEditor, "Palette")!).Cast<object>().Any(row => Equals(Get(row, "Key"), ordinaryObject)) &&
                paintPath is not null && editScene.Assets.Textures.ContainsKey(paintPath), paintPath);
''')

first = '            string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");'
last = '            DebugLog.Install();'
old_setup = source[source.index(first):source.index(last)]
source = replace(source, old_setup, '''            string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");
            Directory.CreateDirectory(inbox);
            string fixtureRoot = Environment.GetEnvironmentVariable("B98_WIN_PREPARED_FIXTURE")!;
            CopyFixture(Path.Combine(fixtureRoot, "mixed-folder"), Path.Combine(inbox, "Mixed prepared test folder"));
            typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, [Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_ASSETS")!, state]);
''')
source = replace(source, '        string output = args[1];\n', '''        if (Environment.GetEnvironmentVariable("B98_WIN_PREPARED_WINDOW_COMPILE_ONLY") == "1") return 0;
        string output = args[1];
''')

with Path(sys.argv[1]).open("x", encoding="utf-8", newline="\n") as target:
    target.write(source)
