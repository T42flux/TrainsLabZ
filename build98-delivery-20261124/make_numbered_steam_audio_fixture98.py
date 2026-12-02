"""Author independent sparse steam PCM and pin the already retained GS-4 bank for playback checks."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import tempfile

from check_basic_diesel_import98 import real
from check_classic_initial_product_queue98 import text
from check_local_passive_track_objects98 import chunk
from import_local_kuid98 import config_key, read_config, write_json
from make_classic_raw_diesel_audio_fixture98 import wav
from prepare_numbered_steam_audio98 import bind
from probe_classic_direct_product_queue98 import integer, ku, soup


REQUEST = (8123456, 196520, 1)
PROVIDER = (*REQUEST[:2], 3)
BODY = (REQUEST[0], 196521, 2)
DELIVERY = Path(__file__).resolve().parent


def make(output):
    output.mkdir()
    for name, build, fields, pcm_rate in (
        ("sparse", 3.5, integer("number-cylinders", 3) + integer("number-power-strokes", 2) +
         integer("number-slow-sounds", 3), 22050),
        ("legacy-default", 2.7, b"", 22050),
        ("wrong-pcm-rate", 3.5, b"", 44100),
    ):
        package = output / name
        package.mkdir()
        body = soup(chunk("kuid", 13, ku(BODY)) + text("kind", "traincar") +
                    chunk("enginesound", 13, ku(REQUEST)))
        (package / "body.chump").write_bytes(body)
        with tempfile.TemporaryDirectory(prefix="numbered-steam-source-") as temp:
            source = Path(temp)
            (source / "config.chump").write_bytes(soup(chunk("kuid", 13, ku(PROVIDER)) +
                text("kind", "enginesound") + real("trainz-build", build) + fields))
            for cue, member in enumerate(("steam_loop_300RPM.wav", "piston_stroke3.wav", "steam_loop_30RPM.wav",
                    "steam_loop_75RPM.wav", "piston_stroke1.wav", "steam_loop_35RPM.wav",
                    "steam_loop_999rpm.wav", "loco_stationary_med.wav")):
                wav(source / member, cue, rate=pcm_rate if cue == 0 else 22050)
            parsed = read_config("config.chump", body)
            try:
                descriptor, source_owner = bind(package, parsed, source)
            except ValueError as error:
                if name != "wrong-pcm-rate" or "mono 22050" not in str(error):
                    raise
                write_json(package / "refusal.json", {"diagnostic": str(error)})
                continue
            if name == "wrong-pcm-rate":
                raise ValueError("The source sender accepted the mismatched PCM rate")
            write_json(package / "vehicle.json", {"steamRpmAudio": descriptor,
                                                  "sources": {"enginesound": source_owner}})

    original = DELIVERY / "r649-gs4-authored-chuff"
    receipt = json.loads((original / "audio.json").read_bytes())
    resource = receipt["resources"]["enginesound"]
    component = DELIVERY / "r657-gs4-steam-component/591356-100076-0"
    body_path = component / "original/body/config.chump"
    body = body_path.read_bytes()
    assert sha256(body).hexdigest() == receipt["bodyConfigSha256"]
    assert config_key(read_config("config.chump", body)["enginesound"]) == tuple(resource["requested"])
    pins = {"config.chump": resource["configSha256"],
            **{name: row["sha256"] for name, row in resource["samples"].items()}}
    members = {}
    for name, digest in pins.items():
        raw = (original / "original/enginesound" / name).read_bytes()
        assert sha256(raw).hexdigest() == digest
        members[name] = {"bytes": len(raw), "sha256": digest}
    write_json(output / "original.json", {"source": str(original), "body": str(body_path),
        "component": str(component), "steamRpmAudio": {"requested": resource["requested"]},
        "sources": {"enginesound": {"kuid": resource["provider"], "members": members}}})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    make(parser.parse_args().output)
