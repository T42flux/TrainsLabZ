"""Replay the proven wagon placement harness with independent prepared finish oracles."""
from pathlib import Path

from prepare_highland_turntable_editor_check98 import replace, section


HERE = Path(__file__).resolve().parent
source = (HERE / "classic-passive-vehicle-intake-window.generated.cs").read_text(encoding="utf-8")
source = replace(source, "Build98ClassicPassiveVehicleWindowProbe", "Build98ClassicPassiveVehicleMaterialsWindowProbe")
source = replace(source, "classic-passive-wagon-failure.png", "classic-vehicle-materials-failure.png")
source = replace(source, '''            else File.Copy(Path.Combine(fixture, "wagon.cdp2"), Path.Combine(inbox, "wagon.cdp2"));''', '''            string materialsSource = Environment.GetEnvironmentVariable("B98_WAGON_MATERIAL_FIXTURE")!;
            const string MaterialsCase = "reflect-and-bump";
            File.Copy(Path.Combine(materialsSource, MaterialsCase, "owners.cdp2"), Path.Combine(inbox, "owners.cdp2"));''')
source = replace(source, '            Click("main-routes");',
                 (HERE / "Build98ClassicPassiveVehicleMaterialsWindowBody98.cs.txt").read_text(encoding="utf-8") + '\n            Click("main-routes");')
source = replace(source, '''            RenderWagon("Surveyor", site);''', '''            RenderWagon("Surveyor", site);
            CheckSceneMaterials("Surveyor");''')
source = replace(source, '''            RenderWagon("Driver", site);''', '''            RenderWagon("Driver", site);
            CheckSceneMaterials("Driver");
            bool durable = Hash(retainedArchive) == archiveHash && Hash(installedManifest) == manifestHash &&
                Hash(Path.Combine(installed, "bump_tangents.bin")) == tangentHash &&
                ImportedContentInventory98.Read(assets, userData).Find(identity).Count == 1;
            Require(durable, "Railyard, Surveyor or F2 changed one of the admitted source owners.");
            Pass("The original raw CDP2, installed vehicle manifest, tangent stream and exact registration persist", new { archiveHash, manifestHash, tangentHash });
            Require(materialFailures.Count == 0, string.Join("; ", materialFailures));''')
source = replace(source, section(source, '                int ochre = 0, turquoise = 0;', '            }\n        }\n        catch'), '''                CheckVisibleFinish(mode, image, path);
''')
(HERE / "classic-passive-vehicle-materials-window.generated.cs").write_text(source, encoding="utf-8")
