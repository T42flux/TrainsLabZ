"""Prepare authored TrainCar sound resources resolved by the original Classic loader."""

import argparse
from contextlib import ExitStack
from hashlib import sha256
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory

from check_vehicle_import98 import Locator
from chump_read import decode_kuid
from import_local_kuid98 import checked_key, chunks, write_json
from prepare_powered_vehicle98 import PreparedSource, read_audio_sample


def resolve_sound_provider(locator, evidence, selected, role):
    lookup = evidence["lookup"]
    resource = lookup.get("nativeResource")
    if resource is not None:
        if tuple(resource) != selected:
            raise ValueError(f"The original {role} factory returned a different resource")
        provider, _, origin = locator.resolve(selected)
        return provider, origin

    if tuple(lookup.get("nativeRevisedQuery") or ()) != selected:
        raise ValueError(f"The original {role} index used a different resource key")
    members = set()
    for row in evidence["selectedRows"]:
        if row["call"] != "resolved-index-row":
            continue
        record = row["record"]
        archive_ref = record.get("archiveRef", {}).get("pointer")
        member = record.get("archiveName", {}).get("text")
        if archive_ref and int(archive_ref, 16) and member:
            members.add(member.replace("\\", "/").casefold())
    if len(members) != 1:
        raise ValueError(f"The original {role} replay did not identify one archive member")

    candidates = {
        (path, member) for origin, path, revision, member in locator.candidates(*selected[:2])
        if origin == "ja" and revision == selected[2] and member and member.casefold() in members
    }
    if len(candidates) != 1:
        raise ValueError(f"The original {role} archive member is missing or ambiguous")
    path, member = candidates.pop()
    provider = locator.load("ja", path, member).get(selected)
    if provider is not None and (provider.archive_directory or "").casefold() != member.casefold():
        raise ValueError(f"The original {role} archive member does not own the selected config")
    return provider, f"ja:{path.name}/{member}"


def prepare(vehicle, proof, output):
    if output.exists():
        raise FileExistsError(output)
    if tuple(proof["traincar"]) != vehicle:
        raise ValueError("The resolver replay belongs to another original TrainCar")
    with ExitStack() as scope, TemporaryDirectory(prefix=".classic-train-sound-", dir=output.parent) as scratch:
        locator = Locator(scope)
        source, _, _ = locator.resolve(vehicle)
        if source is None or source.kind != "traincar":
            raise ValueError("No exact authored TrainCar source")
        raw_body = source.config_bytes
        body_sha = sha256(raw_body).hexdigest()
        if body_sha != proof["configSha256"]:
            raise ValueError("The original TrainCar config changed since the resolver replay")
        fields = {name: (tag, raw) for name, tag, raw, _ in chunks(raw_body[16:])}
        stage = Path(scratch, "out")
        data = {}
        for evidence in proof["dependencies"]:
            role = evidence["field"]
            if role not in ("enginesound", "hornsound"):
                continue
            tag, wire = fields[role]
            requested = decode_kuid(wire)
            selected = tuple(evidence["physical"])
            if tag != 13 or tuple(evidence["requested"]) != requested or evidence["wireHex"] != wire.hex() or \
                    not evidence.get("matchedProvider"):
                raise ValueError(f"The exact authored {role} lacks original resource selection evidence")
            provider, origin = resolve_sound_provider(locator, evidence, selected, role)
            if provider is None or provider.key != selected or provider.kind != role:
                raise ValueError(f"The selected original {role} is unavailable")
            asset = PreparedSource(provider, Path(scratch, role))
            config = asset.read("config.chump")
            config_sha = sha256(config).hexdigest()
            if config_sha != evidence["configSha256"]:
                raise ValueError(f"The selected original {role} config changed")
            files = sorted(name for name in asset.files if name.endswith(".wav"))
            if not files:
                raise ValueError(f"The selected original {role} has no PCM samples")
            samples = {name: read_audio_sample(asset, name, role) for name in files}
            target = stage / "original" / role
            target.mkdir(parents=True)
            (target / "config.chump").write_bytes(config)
            for name in files:
                leaf = target / name
                leaf.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(asset.files[name], leaf)
            data[role] = dict(requested=requested, provider=selected, origin=origin, configSha256=config_sha, samples=samples)
        if not data:
            raise ValueError("The original resolver replay contains no supported sound resource")
        write_json(stage / "audio.json", dict(schema="trainzlab-original-train-sound/1", traincar=vehicle,
            bodyConfigSha256=body_sha, originalNativeSha256=proof["nativeSha256"], captureSha256=proof["captureSha256"],
            resources=data))
        stage.replace(output)
        return {role: len(value["samples"]) for role, value in data.items()}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--vehicle", type=lambda value: checked_key(*map(int, value.split(":"))), required=True)
    parser.add_argument("--resolver", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    options = parser.parse_args()
    result = prepare(options.vehicle, json.loads(options.resolver.read_bytes()), options.output)
    print(json.dumps(result))
