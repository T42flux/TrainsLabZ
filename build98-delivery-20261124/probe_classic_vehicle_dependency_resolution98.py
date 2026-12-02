"""Replay original Classic traincar dependency resolution against approved local providers."""

import argparse
from contextlib import ExitStack
from hashlib import sha256
import json
from pathlib import Path, PurePosixPath
from tempfile import TemporaryDirectory

from check_vehicle_import98 import Locator
from chump_read import decode_kuid
from import_local_kuid98 import checked_key, write_json
from kuid_hash import asset_dir
from probe_older_highland_daylight_original_resolver98 import (
    BINARY, CAPTURE, CAPTURE_SHA, CAPTURED_USER_ROOT, ELF_SHA, CapturedClock, ProductDirectoryReplay,
    STOCK, bind_asset_directory_print, bind_bionic_divmod, bind_captured_division_abi, bind_search_pattern,
    initialize_snapshot, install_directory, lookup, lower_priority, read_path, trace_first_lookup,
)
from priority_marker_source98 import GUEST


def resolve_source(locator, key, kind):
    source, rule, origin = locator.resolve(key)
    if source is None or source.kind != kind:
        raise ValueError(f"No approved original {kind} source for {key}")
    return source, rule, origin


def mount_exact_directory(files, source, local):
    source.extract(local)
    config = (local / "config.chump").read_bytes()
    if config != source.config_bytes:
        raise ValueError(f"Mounted {source.key} differs from its source config")
    folder = asset_dir(source.key[1], source.key[0], source.key[2])
    guest = CAPTURED_USER_ROOT + "/local/" + folder
    for member in sorted(local.rglob("*")):
        if member.is_file():
            path = guest + "/" + member.relative_to(local).as_posix()
            files.mount_readonly_file(path, member)
            files.directories.update(map(str, PurePosixPath(path).parents))
    files.add_directory_alias(guest, GUEST + "/UserData/local/" + folder)
    return guest, sha256(config).hexdigest()


def replay(vehicle, fields, fixture):
    if sha256(BINARY.read_bytes()).hexdigest() != ELF_SHA or \
            sha256((CAPTURE / "manifest.json").read_bytes()).hexdigest() != CAPTURE_SHA:
        raise ValueError("Original Classic ELF or capture differs")
    files = ProductDirectoryReplay(compiler_cache=True)
    files.declared_clocks[0] = CapturedClock().words
    rows = []
    with ExitStack() as scope, TemporaryDirectory(prefix=".classic-vehicle-dependencies-", dir=fixture) as inputs:
        locator = Locator(scope)
        body, _, origin = resolve_source(locator, vehicle, "traincar")
        body_bytes = body.config_bytes
        for field in fields:
            tag, value = read_path(body_bytes, (field,))
            if tag != 13 or len(value) != 8:
                raise ValueError(f"{field} is not an authored full KUID")
            request = decode_kuid(value)
            source, rule, provider_origin = resolve_source(locator, request, field)
            guest, config_sha = mount_exact_directory(files, source, Path(inputs, field))
            rows.append(dict(field=field, requested=request, wireHex=value.hex(), physical=source.key,
                configSha256=config_sha, providerOrigin=provider_origin, locatorRule=rule, guest=guest))

    lower_priority()
    native, _, _, _ = initialize_snapshot(files)
    bind_search_pattern(native, files.product_directories.keys())
    bind_asset_directory_print(native)
    bind_captured_division_abi(native)
    bind_bionic_divmod(native)
    control = lookup(native, STOCK)
    if control["state"]["status"] != "executed" or control["nativeResource"] != STOCK:
        raise ValueError("Original Classic positive control differs")
    for row in rows:
        worker = row["fileWorker"] = install_directory(native, row["guest"])
        if worker["status"] != "executed" or not worker["r0"]:
            continue
        result, trace = trace_first_lookup(native, row["requested"], instructions=10_000_000)
        row["lookup"] = result
        row["selectedRows"] = [event for event in trace if event["call"] in ("resolved-index-row", "spec-factory")]
        row["matchedProvider"] = result["nativeRevisedQuery"] == row["physical"] and bool(row["selectedRows"])
    return dict(schema="trainzlab-classic-traincar-dependency-replay/1", nativeSha256=ELF_SHA,
        captureSha256=CAPTURE_SHA, traincar=vehicle, source=origin, configSha256=sha256(body_bytes).hexdigest(),
        originalPositiveControl=control, dependencies=rows)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--vehicle", type=lambda value: checked_key(*map(int, value.split(":"))), required=True)
    parser.add_argument("--fields", nargs="+", choices=("interior", "enginesound", "hornsound"), required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if args.output.exists():
        raise FileExistsError(args.output)
    report = replay(args.vehicle, args.fields, args.output.resolve().parent)
    write_json(args.output, report)
    print(json.dumps([{key: row.get(key) for key in ("field", "requested", "physical", "matchedProvider")}
        for row in report["dependencies"]]))
    raise SystemExit(0 if all(row.get("matchedProvider") for row in report["dependencies"]) else 1)
