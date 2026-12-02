"""Prepare authored rail visibility controls and an isolated normal-window probe."""
import argparse
import json
from pathlib import Path
import shutil

from prepare_highland_turntable_editor_check98 import replace, section

HERE = Path(__file__).resolve().parent


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir()
    source = HERE / "raw-classic-spline-fixture98-r3" / "rail-loose"
    config = next(source.rglob("config.txt"))
    rows = []
    for content, name, flag in ((196495, "Hidden", 0), (196496, "Visible", 1), (196497, "Unspecified", None)):
        target = args.output / "raw" / f"kuid2 8123456 {content} 2"
        shutil.copytree(config.parent, target)
        title = f"Fixture {name} Map Rail"
        authored = config.read_text(encoding="utf-8").replace("196441", str(content)).replace("Fixture Vermilion Tram Rail", title)
        if flag is not None:
            authored += f"\nvisible-on-minimap {flag}\n"
        (target / config.name).write_text(authored, encoding="utf-8")
        rows.append(dict(kuid=f"8123456:{content}:2", name=title, visibility=flag))
    (args.output / "fixture.json").write_text(json.dumps(dict(assets=rows), indent=2) + "\n", encoding="utf-8")

    window = (HERE / "classic-spline-intake-window.generated.cs").read_text(encoding="utf-8")
    window = replace(window, "Build98ClassicSplineWindowProbe", "Build98ClassicSplineMinimapWindowProbe")
    window = replace(window, section(window, '            if (phase == "prepared-visible")', '            typeof(AssetLoader).GetMethod'), '''            string raw = Path.Combine(fixture, "raw");
            foreach (string file in Directory.EnumerateFiles(raw, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(inbox, Path.GetRelativePath(raw, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
''')
    window = replace(window, "Classic spline intake acceptance", "Classic explicit minimap visibility")
    window = replace(window, section(window, "            Vector3[][] sites", "        catch (Exception failure)"),
                     (HERE / "Build98ClassicSplineMinimapWindowBody98.cs.txt").read_text(encoding="utf-8") + "        }\n")
    (args.output / "minimap-window.generated.cs").write_text(window, encoding="utf-8")


if __name__ == "__main__":
    main()
