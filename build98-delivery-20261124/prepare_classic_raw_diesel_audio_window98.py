"""Derive one visible raw diesel playback fixture from the sealed headless test."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import runpy
import shutil
import struct
import wave

from check_classic_vehicle_source_cli98 import write_stored_cdp
from import_local_kuid98 import folder_key, label, package_sources, source_folder
from make_classic_raw_diesel_audio_fixture98 import ARCHIVE_WRITER, ENGINE_AUDIO, HORN
from prepare_highland_turntable_editor_check98 import replace, section


HERE = Path(__file__).resolve().parent
CASE = "engine-and-two-part"


def pcm(path):
    with wave.open(str(path), "rb") as stream:
        return stream.getparams(), stream.readframes(stream.getnframes())


def extend(path, seconds):
    params, data = pcm(path)
    count = round(params.framerate * seconds) * params.nchannels * params.sampwidth
    data = (data * ((count + len(data) - 1) // len(data)))[:count]
    with wave.open(str(path), "wb") as stream:
        stream.setparams(params)
        stream.writeframes(data)


def fixture(source, basic, assets, output):
    original = json.loads((source / "fixture.json").read_bytes())
    control = json.loads((basic / "fixture.json").read_bytes())
    original_case = original["cases"][CASE]
    case = output / CASE
    owners = case / "owners"
    shutil.copytree(source / CASE / "owners", owners)
    for key in (ENGINE_AUDIO, HORN):
        for path in (owners / source_folder(key)).glob("*.wav"):
            extend(path, .32 if path.name == "horn_start.wav" else 1.2)

    archive = case / "owners.cdp2"
    write_stored_cdp(owners, archive)
    writer = runpy.run_path(str(HERE / ARCHIVE_WRITER))
    keys = [label(folder_key(path.parent.name)) for path in sorted(owners.rglob("config.chump"))]
    dependencies = [control["engine"], *control["bogeys"], original_case["engineAudio"], original_case["hornAudio"]]
    tables = writer["table"]("contents-table", keys) + writer["table"]("kuid-table", dependencies)
    archive.write_bytes(writer["envelope"](archive.read_bytes()[16:] + tables, 1))
    host = case / "host"
    package_sources([owners], assets, host, directory=True)

    _, attack = pcm(owners / source_folder(HORN) / "horn_start.wav")
    _, sustain24 = pcm(owners / source_folder(HORN) / "horn_loop.wav")
    sustain16 = b"".join(struct.pack("<h", int.from_bytes(sustain24[i:i + 3], "little", signed=True) >> 8)
                         for i in range(0, len(sustain24), 3))
    queued_data = attack + sustain16[len(attack):]
    case_facts = dict(original_case, host=host.relative_to(output).as_posix(),
                      archiveSha256=sha256(archive.read_bytes()).hexdigest(),
                      hornQueuedPcmSha256=sha256(queued_data).hexdigest())
    facts = {name: control[name] for name in ("engine", "bogeys", "engineFields")}
    facts.update(diesel=original["diesel"], passive=original["passive"], cases={CASE: case_facts},
                 immutableHeadlessSha256=sha256((source / "fixture.json").read_bytes()).hexdigest(),
                 rampSeconds=1.2, hornSeconds=1.2)
    (output / "fixture.json").write_text(json.dumps(facts, indent=2) + "\n", encoding="utf-8")


def probe(target):
    source = (HERE / "classic-raw-basic-diesel-window.generated.cs").read_text(encoding="utf-8")
    source = replace(source, "Build98ClassicRawBasicDieselWindowProbe", "Build98ClassicRawDieselAudioWindowProbe")
    source = replace(source, "Classic raw diesel acceptance", "Classic raw diesel audio acceptance")
    source = replace(source, '"classic-raw-basic-diesel-failure.png"', '"classic-raw-diesel-audio-failure.png"')
    source = replace(source, 'Path.Combine(fixture, "powered")', f'Path.Combine(fixture, "{CASE}")')
    source = replace(source, 'string fixture = Environment.GetEnvironmentVariable("B98_DIESEL_RAW_FIXTURE")!;',
                             'string fixture = Environment.GetEnvironmentVariable("B98_DIESEL_AUDIO_RAW_FIXTURE")!;')
    source = replace(source, 'var test = authored.GetProperty("cases").GetProperty("powered");',
                             f'var test = authored.GetProperty("cases").GetProperty("{CASE}");')
    source = replace(source, 'test.GetProperty("owners").EnumerateObject().Single().Name', 'authored.GetProperty("diesel").GetString()!')
    source = replace(source, 'inventory.Rows.Count == 1 && inventory.Find(identity).SingleOrDefault() is',
                             'inventory.Rows.Select(row => row.Kuid).ToHashSet(StringComparer.Ordinal)\n'
                             '                .SetEquals([identity, authored.GetProperty("passive").GetString()!]) && inventory.Find(identity).SingleOrDefault() is')
    source = replace(source, 'car.Spec.MassKg == test.GetProperty("owners").GetProperty(identity).GetProperty("mass").GetSingle()',
                             'car.Spec.MassKg == hostVehicle.GetProperty("massKg").GetSingle()')
    fragment = (HERE / "Build98ClassicRawDieselAudioWindowBody98.cs.txt").read_text(encoding="utf-8")
    source = replace(source, section(source, "            var beforeDrive = geometry.Coordinate;",
                                             "            Require(Snapshot(retained).SequenceEqual(original)"), fragment + "\n")
    with target.open("x", encoding="utf-8", newline="\n") as output:
        output.write(source)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("basic", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("probe", type=Path)
    args = parser.parse_args()
    fixture(args.source, args.basic, args.assets, args.output)
    probe(args.probe)
