"""Exercise the independently authored animated trucks through normal Surveyor Save/F2 and driving."""
from pathlib import Path

from prepare_highland_turntable_editor_check98 import replace, section


HERE = Path(__file__).resolve().parent
source = (HERE / "classic-passive-vehicle-intake-window.generated.cs").read_text(encoding="utf-8")
source = replace(source, "Build98ClassicPassiveVehicleWindowProbe", "Build98ClassicRawAnimatedBogieWindowProbe")
source = replace(source, "Classic passive wagon acceptance", "Classic animated bogie acceptance")
source = replace(source, "classic-passive-wagon-failure.png", "classic-raw-animated-bogie-failure.png")
source = replace(source, 'Environment.GetEnvironmentVariable("B98_SCENERY_FIXTURE")',
                 'Environment.GetEnvironmentVariable("B98_ANIMATED_BOGIE_FIXTURE")')
source = replace(source, section(source, '            if (phase == "prepared-visible")', '            typeof(AssetLoader).GetMethod'), '''            const string Scenario = "powered-and-declared-reverse";
            const string ArchiveName = "owners.cdp2";
            string sourceArchive = Path.Combine(fixture, Scenario, ArchiveName);
            string received = Path.Combine(inbox, ArchiveName);
            File.Copy(sourceArchive, received);
''')
source = replace(source, section(source, '            var authored = specification.RootElement;', '            var inventory'), '''            var authored = specification.RootElement;
            var test = authored.GetProperty("cases").GetProperty(Scenario);
            string identity = authored.GetProperty("wagon").GetString()!;
            string family = identity[..identity.LastIndexOf(':')];
            string titleName = test.GetProperty("title").GetString()!;
            string archiveHash = test.GetProperty("archiveSha256").GetString()!;
            string retained = Directory.GetFileSystemEntries(Path.Combine(userData, "editing", "classic-source-imports"),
                ArchiveName, SearchOption.AllDirectories).Single();
            Require(Hash(sourceArchive) == archiveHash && Hash(retained) == archiveHash && !File.Exists(received),
                "Ordinary startup did not import and retain the exact animated bogie CDP2.");
            string installed = Directory.GetFiles(Path.Combine(userData, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories)
                .Select(path => Path.GetDirectoryName(path)!).Single(path => Path.GetFileName(path) == identity.Replace(':', '-'));
            string manifest = Path.Combine(installed, "vehicle.json");
            string manifestHash = Hash(manifest);
            Pass("Normal startup consumes and archives the exact original CDP2", new { identity, archiveHash, manifestHash, retained });
''')
body = (HERE / "Build98ClassicRawAnimatedBogieWindowBody98.cs.txt").read_text(encoding="utf-8")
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
                 '                Require(cyan > 150 && red > 30, $"{mode} animated wagon pixels, cyan body {cyan}, red truck {red}.");\n'
                 '                Pass(mode + " visibly draws the authored cyan wagon and red truck", new { cyan, red, path });')
(HERE / "classic-raw-animated-bogie-window.generated.cs").write_text(source, encoding="utf-8")
