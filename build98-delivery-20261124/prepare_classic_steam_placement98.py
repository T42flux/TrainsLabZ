"""Attach a source-backed native placement to a prepared Classic steam component."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import struct
from tempfile import TemporaryDirectory

from import_local_kuid98 import config_key, read_config, reparse, scan_cdp, scan_folder, write_json
from import_local_stock98 import HEADER, SENTINEL, extent, read_source, source_record, vehicle_key
from prepare_numbered_steam_audio98 import bind
from stage_inherited_candidate98 import walk_stage


COMPONENT = "trainzlab-classic-steam-component/1"
VEHICLE = "trainzlab-classic-steam-vehicle/1"


def digest(data):
    return sha256(data).hexdigest()


def empty_vehicle_extent(state, offset):
    if len(state) - offset < 13:
        raise ValueError("A selected native Vehicle102 state is truncated")
    version, length = struct.unpack_from("<II", state, offset)
    end = offset + 8 + length
    if version != 102 or length >= 65536 or end + 5 > len(state) or length and state[end - 1] != 0:
        raise ValueError("Unsupported native Vehicle102 name or extent")
    script = state[end]
    end += 1
    if script == 1:
        if state[end:end + 16] != struct.pack("<4sIII", b"ACS$", 1, 0, 0):
            raise ValueError("Unsupported selected native Vehicle102 script state")
        end += 16
    elif script != 0:
        raise ValueError("Unknown selected native Vehicle102 script marker")
    if state[end:end + 4] != bytes(4):
        raise ValueError("Selected Classic steam placement requires a queue-free native state prefix")
    return end + 4


def selected_frame(record, key, ordinal):
    user, content, revision = key
    if vehicle_key(record, ordinal) != (content, (revision << 25) | (user & 0x1ffffff)):
        raise ValueError("The native placement frame has a different TrainCar KUID or revision")
    count = struct.unpack_from("<I", record, 28)[0]
    cursor = 48
    for index in range(count):
        _, end = extent(record, cursor + 13)
        if index == ordinal:
            primary = record[cursor:end]
        cursor = end
    state = record[cursor + 120:-9]
    offset = 0
    for _ in range(ordinal + 1):
        end = empty_vehicle_extent(state, offset)
        secondary = state[offset:end]
        offset = end
    return primary, secondary


def attach_cab(stage, component, body, archive):
    if reparse(component) or not component.is_dir():
        raise ValueError("The Classic interior component must be a physical directory")
    proof = json.loads((component / "receipt.json").read_bytes())
    provider = tuple(proof["physical"])
    request = config_key(body.get("interior"))
    if (proof["schema"] != "trainzlab-classic-cab-component/1" or tuple(proof["requested"]) != request or
            provider[:2] != request[:2] or provider[2] < request[2]):
        raise ValueError("The Classic interior component belongs to a different traincar dependency")
    base = "_".join(map(str, provider[:2]))
    paths = {"cab_catalogue.json": f"catalog/cab/{base}/cab_manifest.json",
             "cab_control_sources.json": "catalog/cab_control_sources.json",
             "cab_materials.json": "catalog/cab_materials.json", "meshes.bin": "catalog/meshes.bin",
             "bump_tangents.bin": "catalog/bump_tangents.bin"}
    root = stage / "cab-sidecar"
    root.mkdir()
    pins = {}
    originals = proof["provider"]["members"]
    for folder, relative, _, names in walk_stage(component):
        for name in names:
            member = (relative / name).as_posix()
            if member.startswith("original/interior/"):
                expected = originals[member.removeprefix("original/interior/")]["sha256"]
                if digest((folder / name).read_bytes()) != expected:
                    raise ValueError("A retained Classic interior source file differs from its exact digest")
                paths[member] = member
            elif member.startswith("catalog/textures/"):
                paths[member.removeprefix("catalog/")] = member
    for name, path in sorted(paths.items()):
        data = (component / path).read_bytes()
        target = root / name
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
        pins[name] = digest(data)
    if archive is not None:
        pins.update(attach_cab_audio(root, archive, provider, proof["provider"]))
    sidecar = root / "cab.json"
    write_json(sidecar, {"schema": "trainzlab-classic-steam-cab/1", "requested": request,
                         "provider": provider, "files": pins,
                         "controlAudio": "source-not-supplied" if archive is None else "source-pinned"})
    return digest(sidecar.read_bytes())


def attach_cab_audio(root, audio_source, provider, proof):
    if reparse(audio_source):
        raise ValueError("Use a physical Classic cab export or original CDP for the sound table")
    errors = []
    if audio_source.is_dir():
        sources = [scan_folder(audio_source)]
    else:
        if digest(audio_source.read_bytes()) != proof["archiveSha256"]:
            raise ValueError("The exact caller-owned cab CDP is required for its original sound table")
        sources = scan_cdp(audio_source, errors)
    selected = [entry for entry in sources if entry.key == provider and entry.kind == "interior"]
    if errors or len(selected) != 1:
        raise ValueError("The cab sound source must resolve its exact original interior revision")
    originals = proof["members"]
    pins = {}
    with TemporaryDirectory(prefix=".classic-cab-sound-", dir=root.parent) as scratch:
        source = Path(scratch) / "interior"
        selected[0].extract(source)
        files = {file.relative_to(source).as_posix().casefold(): file
                 for file in source.rglob("*") if file.is_file()}
        members = [name for name in originals if name.startswith("sound/") and name.endswith(".wav")]
        for name in ["sound/cabin.txt", *members]:
            member = files.get(name)
            expected = originals[name]
            if member is None or member.stat().st_size != expected["bytes"]:
                raise ValueError(f"Missing or invalid extent for original Classic cab sound member {name}")
            data = member.read_bytes()
            if digest(data) != expected["sha256"]:
                raise ValueError("A Classic cab sound member differs from its exact retained source")
            output = root / "original/interior" / name
            output.parent.mkdir(parents=True, exist_ok=True)
            output.write_bytes(data)
            pins["original/interior/" + name] = digest(data)
    return pins


def prepare(component, source, train, ordinal, output, engine_sound, cab_component=None, cab_archive=None, member=None):
    if reparse(component) or not component.is_dir() or output.exists():
        raise ValueError("Use a physical steam component and a fresh output directory")
    metadata = json.loads((component / "vehicle.json").read_bytes())
    key = tuple(metadata["kuid"])
    if metadata["schema"] != COMPONENT or output.name != "-".join(map(str, key)) or "donor" in metadata:
        raise ValueError("Expected the prepared Classic steam component and its exact KUID folder name")
    raw, profile = read_source(source, member)
    record = source_record(raw, profile, train)
    primary, secondary = selected_frame(record, key, ordinal)
    bank = HEADER + record + SENTINEL
    if len(bank) > 8 * 1024 * 1024:
        raise ValueError("The original native placement record exceeds the portable donor budget")

    output.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=output.parent, prefix=".classic-steam-placement-") as scratch:
        stage = Path(scratch) / "vehicle"
        stage.mkdir()
        for folder, relative, _, names in walk_stage(component):
            for name in names:
                if (relative / name).as_posix() == "vehicle.json":
                    continue
                target = stage / relative / name
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(folder / name, target)
        if engine_sound is not None or cab_component is not None:
            body = (stage / "original/body/config.chump").read_bytes()
            if digest(body) != metadata["sources"]["body"]["members"]["config.chump"]["sha256"]:
                raise ValueError("The original steam traincar configuration changed")
            body = read_config("config.chump", body)
        if engine_sound is not None:
            audio, source_pin = bind(stage, body, engine_sound)
            metadata["steamRpmAudio"] = audio
            metadata["sources"]["enginesound"] = source_pin
        if cab_component is not None:
            metadata["classicCabSha256"] = attach_cab(stage, cab_component, body, cab_archive)
        metadata["schema"] = VEHICLE
        metadata["sourcePlacement"] = {"train": train, "ordinal": ordinal, "bankSha256": digest(bank),
                             "frameSha256": digest(primary + secondary)}
        (stage / "original/placement.trc").write_bytes(bank)
        write_json(stage / "vehicle.json", metadata)
        stage.rename(output)
    return {"kuid": key, "sourceSha256": digest(raw), "recordSha256": digest(record),
            "primaryBytes": len(primary), "secondaryBytes": len(secondary), **metadata["sourcePlacement"]}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("component", "source", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--train", type=int, required=True)
    parser.add_argument("--ordinal", type=int, required=True)
    parser.add_argument("--engine-sound", type=Path)
    parser.add_argument("--cab-component", type=Path)
    cab_audio = parser.add_mutually_exclusive_group()
    cab_audio.add_argument("--cab-archive", type=Path)
    cab_audio.add_argument("--cab-folder", type=Path, dest="cab_archive")
    parser.add_argument("--member")
    print(json.dumps(prepare(**vars(parser.parse_args())), indent=2))
