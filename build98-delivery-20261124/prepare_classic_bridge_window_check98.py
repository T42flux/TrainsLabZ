"""Generate a nonactivating bridge lifecycle probe from the existing Surveyor input harness."""

import argparse
from pathlib import Path

from prepare_highland_turntable_editor_check98 import replace, section


HERE = Path(__file__).resolve().parent


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--original-archives", action="store_true",
                        help="stage loose KUID folders extracted from the fixture's pinned original CDPs")
    args = parser.parse_args()
    source = (HERE / "classic-spline-intake-window.generated.cs").read_text(encoding="utf-8")
    source = replace(source, "Build98ClassicSplineWindowProbe", "Build98ClassicBridgeWindowProbe")
    source = replace(source, 'if (phase == "prepared-visible")', 'if (phase == "loose")')
    source = replace(source, 'Path.Combine(fixture, "prepared-folder")', 'Path.Combine(fixture, "authored-owners")')
    source = replace(source, '"prepared scenery", Path.GetRelativePath', '"authored bridges", Path.GetRelativePath')
    source = replace(source, '            else File.Copy(Path.Combine(fixture, "splines.cdp2"), Path.Combine(inbox, "splines.cdp2"));',
                     '            else File.Copy(Path.Combine(fixture, "bridges-and-carried-rail.cdp2"), Path.Combine(inbox, "bridges-and-carried-rail.cdp2"));')
    source = replace(source, 'GetProperty("assets").EnumerateArray().ToArray();', 'GetProperty("bridges").EnumerateArray().ToArray();')
    source = replace(source, 'Classic spline intake acceptance', 'Classic bridge intake acceptance')
    source = replace(source, 'classic-spline-intake-failure.png', 'classic-bridge-intake-failure.png')
    source = replace(source, '''        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left"
            ? work.Left + 12 : work.Right - width - 12;''', '''        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") switch
        {
            "left" => work.Left + 12,
            "center" => work.Left + (work.Right - work.Left - width) / 2,
            _ => work.Right - width - 12,
        };''')
    source = replace(source, '            Pass("Ordinary startup installed the exact three authored spline revisions", inventory.Rows.Select(row => row.Kuid).ToArray());', '''            string carried = specification.RootElement.GetProperty("carried").GetString()!;
            Require(inventory.Find(carried).SingleOrDefault() is { Kind: "track" }, "Exact independently authored carried rail is absent.");
            Pass("Ordinary startup admitted both bridge owners and their exact carried rail", new { bridges = expected.Select(Key).ToArray(), carried });''')
    trailer = section(source, "            Vector3[][] sites", "        catch (Exception failure)")
    body = (HERE / "Build98ClassicBridgeWindowBody98.cs.txt").read_text(encoding="utf-8")
    source = replace(source, trailer, body + "        }\n")
    if args.original_archives:
        source = replace(source, '''            using var specification = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
''', "")
        source = replace(source, section(source, "            string inbox =", "            DebugLog.Install();"), '''            using var specification = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
            var picker = typeof(AssetLoader).Assembly.GetType("TrainzLab.Engine.WindowsLocalImportSelection98", true)!
                .GetMethod("StageSelection", BindingFlags.Static | BindingFlags.NonPublic)!;
            foreach (var archive in specification.RootElement.GetProperty("originalArchives").EnumerateObject())
            {
                Require(archive.Name == Path.GetFileName(archive.Name), "Original archive must be a local fixture file.");
                string path = Path.Combine(fixture, "original-archives", archive.Name);
                Require(Hash(path) == archive.Value.GetString(), "Original fixture archive bytes differ: " + archive.Name);
            }
            foreach (var owner in specification.RootElement.GetProperty("originalFolders").EnumerateArray())
            {
                string folder = owner.GetProperty("folder").GetString()!;
                Require(folder == Path.GetFileName(folder), "Original owner must be a local fixture folder.");
                string path = Path.Combine(fixture, "original-folders", folder);
                var members = owner.GetProperty("members").EnumerateObject().ToArray();
                Require(Directory.GetFiles(path, "*", SearchOption.AllDirectories).Length == members.Length,
                    "The selected original folder member count differs: " + folder);
                foreach (var member in members)
                    Require(Hash(Path.Combine(path, member.Name)) == member.Value.GetString(),
                        "Original fixture member bytes differ: " + folder + "/" + member.Name);
                Require((string?)picker.Invoke(null, [state, path]) == folder,
                    "The Windows import handler did not stage " + folder);
            }
            typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, [assets, state]);
''')
        source = replace(source, '''            Require(inventory.Find(carried).SingleOrDefault() is { Kind: "track" }, "Exact independently authored carried rail is absent.");
            Pass("Ordinary startup admitted both bridge owners and their exact carried rail", new { bridges = expected.Select(Key).ToArray(), carried });''', '''            string carriedProvider = specification.RootElement.GetProperty("carriedProvider").GetString()!;
            Require(inventory.Rows.SingleOrDefault(row => row.Kuid == carriedProvider) is { Kind: "track" },
                "The original physical carried rail did not publish.");
            Pass("Normal startup publishes original bridge and carried rail", new { bridges = expected.Select(Key).ToArray(), carried, carriedProvider });''')
    args.output.write_text(source, encoding="utf-8")


if __name__ == "__main__":
    main()
