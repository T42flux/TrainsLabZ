"""Bind two public CLI scene ZIPs to their real Windows writer checkpoints."""

import argparse
import json
from pathlib import Path

from stage_prepared_classic_playtest98 import sha


def read(path):
    return json.loads(path.read_bytes())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("template", "cli_proof", "loose_writer", "archive_writer", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    proof = read(args.cli_proof / "result.json")
    template = read(args.template)
    for row, check, writer in zip(template["cases"], ("loose", "cdp2"), (args.loose_writer, args.archive_writer), strict=True):
        exported, = proof["checks"][check]
        window = read(writer)
        checkpoint, = (item["facts"] for item in window["checks"] if item["name"] == "Save the F2 Driver checkpoint")
        saved = Path(checkpoint["Path"])
        state = next(parent for parent in saved.parents if parent.name == "UserData")
        scene = Path(exported["path"])
        document = args.cli_proof / (row["map"] + ".zip")
        assert proof["passed"] and window["passed"] and window["dat"] == row["datSha256"]
        assert (exported["map"], exported["kuid"], exported["authoredProfile"]) == (row["map"], row["routeKuid"], row["profileKuid"])
        assert exported["sceneSha256"] == window["package"] == checkpoint["Package"] == sha(scene / "scene.json")
        assert sha(saved) == checkpoint["Digest"] and sha(document) == proof["portableZipSha256"][document.name]
        row.update(sceneSha256=exported["sceneSha256"], sceneFiles=len(read(scene / "scene.json")["files"]),
                   sourceState=str(state), folder=str(scene), document=str(document.resolve()),
                   documentSha256=sha(document), checkpoint=saved.relative_to(state).as_posix(), checkpointSha256=sha(saved))
    args.output.mkdir()
    (args.output / "fixture.json").write_text(json.dumps(template, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
