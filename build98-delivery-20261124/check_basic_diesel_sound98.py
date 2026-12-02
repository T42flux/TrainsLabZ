"""Build an independently authored 24-clip Classic engine sound fixture and its portable traincar."""

import argparse
from contextlib import ExitStack
from hashlib import sha256
import json
import math
from pathlib import Path
import struct
from unittest.mock import patch
import wave

from check_basic_diesel_import98 import BOGEY, ENGINE, authored_engine, real
from check_classic_initial_product_queue98 import FixtureLocator, text, write_asset
from check_local_passive_track_objects98 import chunk
from check_vehicle_import98 import inspect
from classic_engine_sound98 import OPTIONAL_WAVS, RAMP_WAVS
from import_local_kuid98 import label, source_folder
from make_local_kuid_fixture98 import USER
from pack_prepared_traincar98 import describe_vehicle, write_package
from prepare_fresh_vehicle98 import prepare
from probe_classic_direct_product_queue98 import integer, ku, soup

DIESEL = (USER, 193175, 2)
SOUND = (USER, 193176, 2)


def authored_policy(file, style=0, ramping=1):
    fields = chunk("kuid", 13, ku(SOUND)) + text("kind", "enginesound") + real("trainz-build", 3.5)
    fields += text("username", "Fixture yard engine pulse bank")
    fields += integer("style", style) + integer("isramping", ramping) + integer("isfading", 0) + real("speedup", 1)
    file.write_bytes(soup(fields))


def authored_wave(file, number, transition):
    # Distinct oscillator-based test cues authored for this fixture.
    rate = 22050
    count = rate * 6 // 5 if transition else rate
    fundamental = 58 + number * 9
    frames = bytearray()
    for index in range(count):
        time = index / rate
        frequency = fundamental + (14 * index / count if transition else 0)
        phase = math.tau * frequency * time
        envelope = min(1, 40 * index / count, 40 * (count - index) / count) if transition else 1
        value = int(envelope * (2600 * math.sin(phase) + 1200 * math.sin(2 * phase)))
        frames.extend(struct.pack("<h", value))
    with wave.open(str(file), "wb") as writer:
        writer.setparams((1, 2, rate, count, "NONE", "uncompressed"))
        writer.writeframes(frames)


def generate(output):
    output.mkdir()
    root = output / "source"
    engine = root / source_folder(ENGINE)
    authored_engine(engine)
    bogey = write_asset(root, BOGEY, "bogey", "Fixture sound test truck", (.9, .9, .5),
                        {"a.ground0": (0, -.65, 0), "a.ground1": (0, .65, 0)}, b"")
    body = integer("engine", 1) + integer("mass", 48000)
    body += chunk("enginespec", 13, ku(ENGINE)) + chunk("bogey", 13, ku(BOGEY))
    body += chunk("enginesound", 13, ku(SOUND))
    body += chunk("kuid-table", 0, chunk("authored-engine-sound", 13, ku(SOUND)))
    car = write_asset(root, DIESEL, "traincar", "Fixture ramped yard diesel", (1.2, 4.5, 2.3),
                      {"a.bog0": (0, -3, 0), "a.bog1": (0, 3, 0),
                       "a.limfront": (0, -5, 0), "a.limback": (0, 5, 0)}, body)
    sound = root / source_folder(SOUND)
    sound.mkdir(parents=True)
    sound_config = sound / "config.chump"
    authored_policy(sound_config)
    for number, (role, file) in enumerate((RAMP_WAVS | OPTIONAL_WAVS).items()):
        authored_wave(sound / file, number, not role.startswith("idle"))
    folders = {key[:2]: (path, key[2]) for key, path in
               ((DIESEL, car), (ENGINE, engine), (BOGEY, bogey), (SOUND, sound))}
    prepared_path = output / "prepared" / label(DIESEL).replace(":", "-")
    package = output / f"{prepared_path.name}.tlkuid"

    def audit():
        with ExitStack() as scope:
            return inspect(FixtureLocator(scope, folders), DIESEL, {})

    def admit(path):
        with patch("prepare_fresh_vehicle98.Locator", lambda scope: FixtureLocator(scope, folders)):
            return prepare(DIESEL, path)

    report = audit()
    assert report["dieselAdmission"] == {"status": "supported", "gaps": []} and report["blocking"] == [], report
    result = admit(prepared_path)
    assert result["powered"] and result["engineSound"]["kuid"] == list(SOUND)
    samples = result["engineSound"]["samples"]
    assert len(samples) == 24 and len({sample["sha256"] for sample in samples.values()}) == 24
    descriptor, files = describe_vehicle(prepared_path)
    write_package(package, descriptor, files)

    failures = {}

    def refused(name, fragment):
        target = output / "refused" / name / prepared_path.name
        report = audit()
        assert any(fragment in gap for gap in report["dieselAdmission"]["gaps"]), report
        try:
            admit(target)
        except ValueError as error:
            assert fragment in str(error) and not target.exists(), error
            failures[name] = str(error)
        else:
            raise AssertionError(f"Invalid sound bank reached prep: {name}")

    authored_policy(sound_config, style=1)
    refused("different-style", "ramping style 0")
    authored_policy(sound_config, ramping=0)
    refused("non-ramping", "ramping style 0")
    authored_policy(sound_config)
    missing = sound / RAMP_WAVS["up_1_2"]
    original = missing.read_bytes()
    missing.unlink()
    refused("missing-transition", "missing up 1 - 2.wav")
    missing.write_bytes(original)
    other = sound / "engine_loop.wav"
    other.write_bytes(original)
    refused("loop-bank", "unsupported engine_loop.wav")
    other.unlink()
    missing.write_bytes(b"not a RIFF stream")
    refused("invalid-pcm", "Invalid authored WAV sample")
    missing.write_bytes(original)
    info = {"traincar": label(DIESEL), "engineSound": label(SOUND), "bank": samples,
            "packageSha256": sha256(package.read_bytes()).hexdigest(), "refusals": failures}
    (output / "producer-result.json").write_text(json.dumps(info, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"samples": len(samples), "refusals": len(failures), "package": str(package)}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    generate(parser.parse_args().output)
