"""Author a mixed Classic diesel audio selection and prepare its independent host output."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import runpy
import shutil
import struct
import wave

from check_basic_diesel_import98 import real
from check_classic_initial_product_queue98 import text
from check_classic_vehicle_source_cli98 import write_stored_cdp
from check_local_passive_track_objects98 import chunk
from classic_engine_sound98 import OPTIONAL_WAVS, RAMP_WAVS
from import_local_kuid98 import folder_key, label, package_sources, source_folder
from make_classic_raw_basic_diesel_fixture98 import DIESEL, ENGINE, FRONT, REAR, WAGON
from make_local_kuid_fixture98 import USER
from probe_classic_direct_product_queue98 import integer, ku, soup


ENGINE_AUDIO, HORN, ONE_SHOT = ((USER, value, 2) for value in (196501, 196502, 196503))
ARCHIVE_WRITER = "r711-classic-consist-source-isolated/build_envelope_cases.py"


def wav(path, cue, width=2, rate=12000, channels=1):
    # Integer saws with distinct periods and amplitudes provide reproducible fixture cues.
    period = 37 + cue * 3
    frames = bytearray()
    for index in range(481 if width == 1 else 480):
        for channel in range(channels):
            step = (index * (channel + 1) % period) - period // 2
            sample = step * (max(1, 83 // period) if width == 1 else 47)
            frames.extend(bytes((128 + sample,)) if width == 1 else
                          (sample << (8 if width == 3 else 0)).to_bytes(width, "little", signed=True))
    with wave.open(str(path), "wb") as file:
        file.setparams((channels, width, rate, 0, "NONE", "uncompressed"))
        file.writeframes(frames)


def config(path, key, kind, fields):
    path.mkdir(parents=True)
    (path / "config.chump").write_bytes(soup(chunk("kuid", 13, ku(key)) + text("kind", kind) +
        text("username", "Fixture authored " + kind) + real("trainz-build", 3.5) + fields))


def add_fields(path, fields):
    path.write_bytes(soup(path.read_bytes()[16:] + fields))


def generate(base, assets, output):
    output.mkdir()
    archive_writer = runpy.run_path(str(Path(__file__).parent / ARCHIVE_WRITER))
    diagnoses = {
        "missing-engine": ("needs exact enginesound", label(ENGINE_AUDIO)),
        "wrong-horn-revision": ("needs exact hornsound", label(HORN)),
        "missing-transition": ("missing down 8 - 7.wav",),
        "invalid-wav": ("Invalid or unsupported authored WAV sample",),
        "engine-pcm24": ("Invalid or unsupported authored WAV sample",),
        "horn-mismatched-rate": ("attack and sustain PCM formats differ",),
        "unadmitted-horn": ("one-shot and authored two-part horns",),
        "renamed-bell": ("unsupported Bell.wav",),
        "unowned-bank": ("dependency has no included traincar owner", label(ONE_SHOT)),
    }
    cases = {}
    for name in ("engine-and-two-part", "horn-only", "engine-only", *diagnoses):
        case = output / name
        owners = case / "owners"
        shutil.copytree(base / "shared-providers" / "owners", owners)
        carcfg = owners / source_folder(DIESEL) / "config.chump"
        engine_folder = owners / source_folder(ENGINE_AUDIO)
        horn_key = ONE_SHOT if name in ("horn-only", "unowned-bank") else HORN
        actual_horn_key = (*HORN[:2], 1) if name == "wrong-horn-revision" else horn_key
        use_engine = name != "horn-only"
        use_horn = name not in ("engine-only", "unowned-bank")
        dependencies = [ENGINE, FRONT, REAR]
        if use_engine:
            add_fields(carcfg, chunk("enginesound", 13, ku(ENGINE_AUDIO)))
            dependencies.append(ENGINE_AUDIO)
        if use_horn:
            add_fields(carcfg, chunk("hornsound", 13, ku(horn_key)))
            dependencies.append(horn_key)
        if use_engine and name != "missing-engine":
            config(engine_folder, ENGINE_AUDIO, "enginesound", integer("style", 0) + integer("isramping", 1) +
                integer("isfading", 1) + real("speedup", 1.25))
            for i, member in enumerate((RAMP_WAVS | OPTIONAL_WAVS).values()):
                if name == "missing-transition" and member == "down 8 - 7.wav":
                    continue
                width = 3 if name == "engine-pcm24" and i == 0 else 2
                wav(engine_folder / member, i, width=width, channels=1 + i % 2)
            (engine_folder / "notes.txt").write_text("Independent authored ramping PCM fixture.\n", encoding="utf-8")
            if name == "invalid-wav":
                target = engine_folder / "start.wav"
                target.write_bytes(target.read_bytes()[:-7])
        if use_horn or name == "unowned-bank":
            horn_folder = owners / source_folder(actual_horn_key)
            two_part = int(horn_key == HORN)
            config(horn_folder, actual_horn_key, "hornsound", integer("two-part", two_part) +
                integer("three-part", int(name == "unadmitted-horn")))
            if two_part:
                wav(horn_folder / "horn_start.wav", 24, channels=2)
                # Native playback normalizes authored PCM24 sustain to PCM16, with format/rate unchanged.
                wav(horn_folder / "horn_loop.wav", 25, width=3,
                    rate=24000 if name == "horn-mismatched-rate" else 12000, channels=2)
                wav(horn_folder / "horn_end.wav", 26, channels=2)
                wav(horn_folder / ("Bell.wav" if name == "renamed-bell" else "idle 1.wav"), 27, width=1)
            else:
                wav(horn_folder / "horn.wav", 28, width=1)

        archive = case / "owners.cdp2"
        write_stored_cdp(owners, archive)
        keys = [label(folder_key(path.parent.name)) for path in sorted(owners.rglob("config.chump"))]
        tables = archive_writer["table"]("contents-table", keys) + archive_writer["table"]("kuid-table", [label(x) for x in dependencies])
        archive.write_bytes(archive_writer["envelope"](archive.read_bytes()[16:] + tables, 1))
        facts = cases[name] = {"archiveSha256": sha256(archive.read_bytes()).hexdigest(),
                              "engineAudio": label(ENGINE_AUDIO) if use_engine else None,
                              "hornAudio": label(horn_key) if use_horn else None,
                              "twoPart": use_horn and horn_key == HORN,
                              "error": diagnoses.get(name)}
        if name not in diagnoses:
            host = case / "host"
            package_sources([owners], assets, host, directory=True)
            facts["host"] = host.relative_to(output).as_posix()

    (output / "fixture.json").write_text(json.dumps({"diesel": label(DIESEL), "passive": label(WAGON), "cases": cases},
        indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    generate(args.base, args.assets, args.output)
