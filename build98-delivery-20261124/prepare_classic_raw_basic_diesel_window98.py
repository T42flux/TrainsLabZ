"""Adapt the ordinary Surveyor wagon lifecycle to the sealed powered Classic case."""
from pathlib import Path

from prepare_highland_turntable_editor_check98 import replace, section


HERE = Path(__file__).resolve().parent
source = (HERE / "classic-passive-vehicle-intake-window.generated.cs").read_text(encoding="utf-8")
source = replace(source, "Build98ClassicPassiveVehicleWindowProbe", "Build98ClassicRawBasicDieselWindowProbe")
source = replace(source, "Classic passive wagon acceptance", "Classic raw diesel acceptance")
source = replace(source, "classic-passive-wagon-failure.png", "classic-raw-basic-diesel-failure.png")
source = replace(source, 'string fixture = Environment.GetEnvironmentVariable("B98_SCENERY_FIXTURE")!;',
                 'string fixture = Environment.GetEnvironmentVariable("B98_DIESEL_RAW_FIXTURE")!;')
source = replace(source, section(source, '            if (phase == "prepared-visible")', '            typeof(AssetLoader).GetMethod'), '''            string poweredCase = Path.Combine(fixture, "powered");
            bool fromFolder = phase == "diesel-folder";
            string sourceInput = Path.Combine(poweredCase, fromFolder ? "owners" : "owners.cdp2");
            string inputName = fromFolder ? "raw-diesel" : "owners.cdp2";
            string received = Path.Combine(inbox, inputName);
            if (!fromFolder) File.Copy(sourceInput, received);
            else foreach (string file in Directory.GetFiles(sourceInput, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(received, Path.GetRelativePath(sourceInput, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
''')
source = replace(source, section(source, '            var authored = specification.RootElement;', '            var inventory'), '''            var authored = specification.RootElement;
            var test = authored.GetProperty("cases").GetProperty("powered");
            string identity = test.GetProperty("owners").EnumerateObject().Single().Name;
            string family = identity[..identity.LastIndexOf(':')];
            string host = Path.Combine(fixture, test.GetProperty("host").GetString()!, "vehicles", identity.Replace(':', '-'));
            using var authoredVehicle = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(host, "vehicle.json")));
            var hostVehicle = authoredVehicle.RootElement;
            string titleName = hostVehicle.GetProperty("name").GetString()!;
            string[] Snapshot(string path) => File.Exists(path) ? [Hash(path)] : Directory.GetFiles(path, "*", SearchOption.AllDirectories)
                .Select(name => Path.GetRelativePath(path, name) + "=" + Hash(name)).Order(StringComparer.Ordinal).ToArray();
            string[] original = Snapshot(sourceInput);
            string retained = Directory.GetFileSystemEntries(Path.Combine(userData, "editing", "classic-source-imports"),
                inputName, SearchOption.AllDirectories).Single();
            Require(Snapshot(retained).SequenceEqual(original) && !File.Exists(received) && !Directory.Exists(received),
                "Ordinary startup did not archive the exact raw input transport.");
            if (!fromFolder) Require(Hash(retained) == test.GetProperty("archiveSha256").GetString(), "The CDP2 differs from the sealed fixture.");
            string installed = Directory.GetFiles(Path.Combine(userData, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories)
                .Select(path => Path.GetDirectoryName(path)!).Single(path => Path.GetFileName(path) == identity.Replace(':', '-'));
            string installedManifest = Path.Combine(installed, "vehicle.json");
            string manifestHash = Hash(installedManifest);
            Require(Hash(Path.Combine(installed, "meshes.bin")) == Hash(Path.Combine(host, "meshes.bin")) &&
                Snapshot(Path.Combine(installed, "original")).SequenceEqual(Snapshot(Path.Combine(host, "original"))),
                "Published mesh or original authored providers differ from the independent sealed host.");
            Pass("Normal startup archives the raw transport and installs host-equal meshes and original providers",
                new { phase, identity, retained, sourceMembers = original.Length, manifestHash });
''')
source = replace(source, 'Ordinary startup installs the exact donor-free wagon for Surveyor and Railyard',
                 'Ordinary startup installs the exact authored powered diesel for Surveyor and Railyard')
body = (HERE / "Build98ClassicRawBasicDieselWindowBody98.cs.txt").read_text(encoding="utf-8")
source = replace(source, section(source, '            string[] provider =', '            void RenderWagon('), body + '\n')
source = replace(source, 'draws the independently colored body and trucks', 'draws the independently colored diesel body and front truck')
source = source.replace("wagon", "diesel")
(HERE / "classic-raw-basic-diesel-window.generated.cs").write_text(source, encoding="utf-8")
