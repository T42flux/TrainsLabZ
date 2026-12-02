"""Build the isolated ordinary-window probe around the shared nonactivating harness."""
from pathlib import Path

from prepare_highland_turntable_editor_check98 import replace, section


HERE = Path(__file__).resolve().parent
source = (HERE / "raw-static-scenery-window.generated.cs").read_text(encoding="utf-8")
source = replace(source, "Build98ClassicSceneryWindowProbe", "Build98ClassicPassiveVehicleWindowProbe")
source = replace(source, "using TrainzLab.Platform;", "using TrainzLab.Platform;\nusing TrainzLab.Engine.Surveyor.TrainAuthoring;")
source = replace(source, '"prepared-folder"', '"host-folder"')
source = replace(source, '"prepared scenery"', '"prepared wagon"')
source = replace(source, 'else if (phase != "remove-restart") File.Copy(Path.Combine(fixture, "scenery.cdp2"), Path.Combine(inbox, "scenery.cdp2"));',
                 'else File.Copy(Path.Combine(fixture, "wagon.cdp2"), Path.Combine(inbox, "wagon.cdp2"));')
source = replace(source, "Classic scenery acceptance", "Classic passive wagon acceptance")
source = replace(source, "native-scenery-failure.png", "classic-passive-wagon-failure.png")
source = replace(source, section(source, "            var expected =", '            Click("main-routes");'), '''
            var authored = specification.RootElement;
            string identity = authored.GetProperty("wagon").GetString()!;
            string titleName = authored.GetProperty("name").GetString()!;
            string family = identity[..identity.LastIndexOf(':')];
            var inventory = ImportedContentInventory98.Read(assets, userData);
            Require(inventory.Rows.Count == 1 && inventory.Find(identity).SingleOrDefault() is
                { Kind: "traincar", RailyardManifestSha256.Length: 64 } item && item.Name == titleName,
                "Ordinary startup did not install the exact authored passive wagon.");
            Pass("Ordinary startup installs the exact donor-free wagon for Surveyor and Railyard", new { identity, titleName });
''')
source = replace(source, section(source, "            Vector3[] sites", "        catch (Exception failure)"),
                 (HERE / "Build98ClassicPassiveVehicleWindowBody98.cs.txt").read_text(encoding="utf-8") + "        }\n")
(HERE / "classic-passive-vehicle-intake-window.generated.cs").write_text(source, encoding="utf-8")
