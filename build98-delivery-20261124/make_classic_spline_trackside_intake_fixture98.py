"""Wrap sealed authored spline and Track Objects sources in common mixed transports."""

import argparse
import json
from pathlib import Path
import shutil

from check_classic_source_ground_textures98 import archive
from make_classic_spline_intake_fixture98 import filenames, sha


def transport(out, spline, trackside, trackside_oracle, invalid_signal):
    oracle = json.loads((spline / "fixture.json").read_bytes())
    signals = json.loads(trackside_oracle.read_bytes())
    out.mkdir()
    mixed = out / "mixed-owners"
    shutil.copytree(spline / "mixed-owners", mixed)
    assets = [dict(key=row["kuid"], name=row["name"], kind="track", spline=row["spline"])
              for row in oracle["assets"]]
    assets.append(dict(key=oracle["mixedSceneryKey"], kind="scenery"))
    remove = [assets[0]["key"]]
    for subtype, source in trackside:
        source = Path(source).resolve()
        if subtype not in ("passive", "speedboard", "signal") or not (source / "config.chump").is_file():
            raise ValueError(f"Expected a sealed binary Track Objects fixture for {subtype}: {source}")
        tag, user, content, version = source.name.split()
        if tag != "kuid2":
            raise ValueError(f"Expected the exact revision in the Track Objects folder name: {source}")
        key = f"{int(user)}:{int(content)}:{int(version)}"
        shutil.copytree(source, mixed / source.parent.name / source.name)
        expected = signals[key]
        assets.append(dict(key=key, kind=expected["kind"], name=expected["name"], subtype=subtype,
                           trackside=expected["trackside"]))
        remove.append(key)

    invalid = out / "mixed-invalid"
    shutil.copytree(mixed, invalid)
    rejected_content = oracle["unsupportedKey"].split(":")[1]
    rejected = [path for path in (spline / "mixed-unsupported").glob("*/kuid2 *")
                if path.name.split()[2] == rejected_content]
    if len(rejected) != 1:
        raise ValueError("The authored refused spline has no unique source owner.")
    bad = rejected[0]
    shutil.copytree(bad, invalid / bad.parent.name / bad.name)

    invalid_signal = invalid_signal.resolve()
    invalid_objects = out / "mixed-invalid-trackside"
    shutil.copytree(mixed, invalid_objects)
    object_owner = invalid_objects / invalid_signal.parent.name / invalid_signal.name
    source_config = invalid_signal / "config.chump"
    if not object_owner.is_dir() or not source_config.is_file():
        raise ValueError("The refused signal must have the same exact owner as the valid mixed signal.")
    shutil.copyfile(source_config, object_owner / "config.chump")
    for name, source in (("mixed.cdp2", mixed), ("mixed-invalid.cdp2", invalid),
                         ("mixed-invalid-trackside.cdp2", invalid_objects)):
        (out / name).write_bytes(archive(source, 2))
    receipt = dict(schema="trainzlab-authored-classic-cross-category/1", assets=assets, remove=remove,
                   originals=filenames(mixed),
                   invalidOriginals={invalid.name: filenames(invalid), invalid_objects.name: filenames(invalid_objects)},
                   archiveSha256={path.name: sha(path.read_bytes()) for path in sorted(out.glob("*.cdp2"))})
    (out / "fixture.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("spline", type=Path)
    parser.add_argument("--trackside", nargs=2, action="append", metavar=("SUBTYPE", "KUID_FOLDER"), required=True)
    parser.add_argument("--trackside-oracle", type=Path, required=True)
    parser.add_argument("--invalid-signal", type=Path, required=True)
    options = parser.parse_args()
    transport(options.output, options.spline, options.trackside, options.trackside_oracle, options.invalid_signal)
