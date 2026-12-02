"""Adapt the normal Surveyor wagon lifecycle to the sealed raw resource queue case."""
from pathlib import Path

from prepare_highland_turntable_editor_check98 import replace, section


HERE = Path(__file__).resolve().parent
source = (HERE / "classic-passive-vehicle-intake-window.generated.cs").read_text(encoding="utf-8")
source = replace(source, "Build98ClassicPassiveVehicleWindowProbe", "Build98ClassicRawResourceQueueWindowProbe")
source = replace(source, "Classic passive wagon acceptance", "Classic resource queue acceptance")
source = replace(source, "classic-passive-wagon-failure.png", "classic-raw-resource-queue-failure.png")
source = replace(source, '    private const BindingFlags Members',
                 '    private delegate int VehicleStateExtent(ReadOnlySpan<byte> state);\n    private const BindingFlags Members')
source = replace(source, 'Environment.GetEnvironmentVariable("B98_SCENERY_FIXTURE")',
                 'Environment.GetEnvironmentVariable("B98_RESOURCE_QUEUE_RAW_FIXTURE")')
source = replace(source, section(source, '            if (phase == "prepared-visible")', '            typeof(AssetLoader).GetMethod'), '''            const string CaseName = "loaded-and-filter";
            const string ArchiveName = "owners.cdp2";
            string originalArchive = Path.Combine(fixture, CaseName, ArchiveName);
            string received = Path.Combine(inbox, ArchiveName);
            File.Copy(originalArchive, received);
''')
source = replace(source, section(source, '            var authored = specification.RootElement;', '            var inventory'), '''            var authored = specification.RootElement;
            var test = authored.GetProperty("cases").GetProperty(CaseName);
            string identity = authored.GetProperty("wagon").GetString()!;
            string family = identity[..identity.LastIndexOf(':')];
            string product = authored.GetProperty("product").GetString()!;
            string productFamily = product[..product.LastIndexOf(':')];
            string category = authored.GetProperty("category").GetString()!;
            float unitMass = authored.GetProperty("unitMass").GetSingle();
            string leaf = identity.Replace(':', '-');
            string host = Path.Combine(fixture, test.GetProperty("host").GetString()!, "vehicles", leaf);
            using var authoredVehicle = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(host, "vehicle.json")));
            var hostVehicle = authoredVehicle.RootElement;
            string titleName = hostVehicle.GetProperty("name").GetString()!;
            string archiveHash = Hash(originalArchive);
            string retained = Directory.GetFileSystemEntries(Path.Combine(userData, "editing", "classic-source-imports"),
                ArchiveName, SearchOption.AllDirectories).Single();
            Require(archiveHash == test.GetProperty("archiveSha256").GetString() && Hash(retained) == archiveHash && !File.Exists(received),
                "Ordinary startup did not archive the exact raw queue transport.");
            string installed = Directory.GetFiles(Path.Combine(userData, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories)
                .Select(path => Path.GetDirectoryName(path)!).Single(path => Path.GetFileName(path) == leaf);
            string installedManifest = Path.Combine(installed, "vehicle.json");
            string manifestHash = Hash(installedManifest);
            Pass("Ordinary startup archives the unmodified CDP2 and publishes the exact wagon resource", new { identity, product, category, archiveHash, retained, manifestHash });
''')
source = replace(source, '            RenderWagon("Surveyor", site);\n\n            const string Trc = "route/mapfile.trc";', '''            const string Trc = "route/mapfile.trc";

            byte[] QueueWire(byte[] trc, bool session)
            {
                var trainBank = new NativeTrainAuthoringBank93(trc, session);
                var match = trainBank.Read().Single(train => train.Vehicles.Any(vehicle => vehicle.Resource == wagon.Vehicle.Resource));
                Require(match.Vehicles.Count == 1, "The queue comparison needs one vehicle in its owning record.");
                byte[] record = (byte[])Call(trainBank, "Record", match.Key.Id)!;
                byte[] vehicleState = new NativeTrainTrailer93(record.AsSpan(match.TailOffset).ToArray(), match.Vehicles.Count).VehicleStatePass();
                uint Word(int offset) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(vehicleState.AsSpan(offset));
                int scriptOffset = 8 + checked((int)Word(4));
                Require(Word(0) == 102 && vehicleState[scriptOffset] == 0 && Word(scriptOffset + 1) == 2,
                    "The train record does not have the authored un-scripted Vehicle102 and two ordered Queue100 states.");
                var extent = typeof(NativeTrainStockSource93).Assembly.GetType("TrainzLab.Engine.Surveyor.TrainAuthoring.NativeTrainStockBroker93")!
                    .GetMethod("VehicleStateSize98", BindingFlags.NonPublic | BindingFlags.Static)!.CreateDelegate<VehicleStateExtent>();
                int end = extent(vehicleState);
                Require(end > scriptOffset + 5, "The native stock reader rejected one or both source queue frames.");
                return vehicleState[(scriptOffset + 5)..end];
            }

            var loader = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", BindingFlags.NonPublic | BindingFlags.Static)!;
            var hostStock = ((IEnumerable)loader.Invoke(null, [null, assets, new List<MeshData>(), new List<MaterialData>(),
                new Dictionary<string, TextureImage>(StringComparer.Ordinal), host])!).Cast<object>().Single();
            var sourceBank = (NativeTrainStockSource93)Get(hostStock, "Donor")!;
            byte[] authoredQueueWire = QueueWire(sourceBank.NativeBytes, sourceBank.Session);
            byte[] surveyorQueueWire = QueueWire(Native(Trc), false);
            Require(authoredQueueWire.AsSpan().SequenceEqual(surveyorQueueWire), "Surveyor did not preserve the host-derived native queue bytes at placement.");
            Pass("Normal Surveyor placement retains the two exact source-derived Queue100 states", new { bytes = surveyorQueueWire.Length, sha256 = Digest(surveyorQueueWire) });
            RenderWagon("Surveyor", site);''')
body = (HERE / "Build98ClassicRawResourceQueueWindowBody98.cs.txt").read_text(encoding="utf-8")
source = replace(source, section(source, '            string[] provider =', '            void RenderWagon('), body + '\n')
source = replace(source, 'int ochre = 0, turquoise = 0;', 'int cyan = 0, red = 0;')
source = replace(source,
                 '                    if (r > 110 && r > g + 20 && g > b + 45 && r > b + 95) ochre++;\n'
                 '                    if (g > r + 42 && b > r + 42 && g > 75 && b > 75) turquoise++;',
                 '                    if (b > 120 && b > g + 7 && g > r + 65) cyan++;\n'
                 '                    if (r > 78 && r > g + 42 && r > b + 63) red++;')
source = replace(source,
                 '                Require(ochre > 150 && turquoise > 50, $"{mode} wagon color pixels, body {ochre}, trucks {turquoise}.");\n'
                 '                Pass(mode + " draws the independently colored body and trucks", new { ochre, turquoise, path });',
                 '                Require(cyan > 150 && red > 30, $"{mode} wagon color pixels, cyan body {cyan}, red truck {red}.");\n'
                 '                Pass(mode + " visibly draws the authored cyan wagon and red truck", new { cyan, red, path });')
(HERE / "classic-raw-resource-queue-window.generated.cs").write_text(source, encoding="utf-8")
