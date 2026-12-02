"""Prepare an independent three-part horn bank and compare caller-supplied source metadata."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil

from check_classic_horn_import98 import synthesize
from check_classic_initial_product_queue98 import text
from check_classic_vehicle_source_cli98 import write_stored_cdp
from check_local_passive_track_objects98 import chunk
from classic_horn_sound98 import horn_samples
from import_local_kuid98 import label, package_sources, read_config, source_folder
from make_classic_raw_diesel_audio_fixture98 import DIESEL, ONE_SHOT, config
from probe_classic_direct_product_queue98 import integer


def source_report(directory):
    if directory is None:
        return None
    raw = (directory / "config.txt").read_bytes()
    files = {path.relative_to(directory).as_posix(): path for path in directory.rglob("*") if path.is_file()}
    try:
        samples = horn_samples(read_config("config.txt", raw), files, lambda name: files[name].read_bytes())
        error = None
    except ValueError as refusal:
        samples, error = None, str(refusal)
    return {"configSha256": sha256(raw).hexdigest(), "samples": samples, "refusal": error,
            "memberHashes": {name: sha256(path.read_bytes()).hexdigest() for name, path in sorted(files.items())}}


def generate(template, assets, output, three_part_source, later_source):
    output.mkdir()
    folder = output / "owners"
    shutil.copytree(template, folder, ignore=shutil.ignore_patterns(Path(source_folder(ONE_SHOT)).name))
    horn = folder / source_folder(ONE_SHOT)
    metadata = chunk("extensions", 0, chunk("sound-length-base", 0, text("sound/auxiliary.wav", "0.400")))
    config(horn, ONE_SHOT, "hornsound", integer("three-part", 1) + metadata)
    (horn / "horn").mkdir()
    (horn / "sound").mkdir()
    for path, frequency, seconds in (("horn/start.wav", 387, 1.1), ("horn/idle 1.wav", 429, .72),
                                      ("horn/stop.wav", 371, .91), ("idle 1.wav", 711, .43),
                                      ("sound/auxiliary.wav", 259, .4)):
        synthesize(horn / path, frequency, seconds)
    archive = output / "owners.cdp2"
    write_stored_cdp(folder, archive)
    host = output / "host"
    package_sources([folder], assets, host, directory=True)
    report = {"vehicle": label(DIESEL), "provider": label(ONE_SHOT),
              "archiveSha256": sha256(archive.read_bytes()).hexdigest(),
              "actualThreePart": source_report(three_part_source), "actualLaterTwoPart": source_report(later_source)}
    if three_part_source is not None:
        assert set(report["actualThreePart"]["samples"]) == {"start", "loop", "end", "bell"}
    if later_source is not None:
        assert report["actualLaterTwoPart"]["refusal"] == "HornSoundSpec exceeds the supported build through Trainz 12"
    (output / "fixture.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("template", "assets", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--three-part-source", type=Path)
    parser.add_argument("--later-source", type=Path)
    generate(**vars(parser.parse_args()))
