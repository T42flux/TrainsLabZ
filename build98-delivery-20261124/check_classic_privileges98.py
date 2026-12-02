"""Recheck the original CDP permissions and Classic host rights entry points."""

import hashlib
import json
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
from types import SimpleNamespace

from import_local_kuid98 import convert_consist, make_source, read_config, rights_restricted, scan_cdp, unsupported
from prepare_classic_route_pair98 import config_identity
from prepare_local_vehicle98 import Corpus


HERE = Path(__file__).parent
KEY = 8123456, 198410, 0


def chunk(name, kind, raw):
    name = name.encode() + b"\0"
    return struct.pack("<IB", len(name) + len(raw) + 2, len(name)) + name + bytes([kind]) + raw


def integer(name, value):
    return chunk(name, 1, struct.pack("<i", value))


def text(name, value):
    return chunk(name, 3, value.encode() + b"\0")


def privileges(*fields):
    return chunk("privileges", 0, b"".join(fields))


def config(kind, *fields):
    raw = chunk("kuid", 13, struct.pack("<II", *KEY[:2]))
    body = raw + text("kind", kind) + text("username", "Rights fixture") + b"".join(fields)
    return b"ACS$" + struct.pack("<III", 1, 0, len(body)) + body


def denial(call, expected):
    try:
        call()
    except ValueError as error:
        if expected.casefold() in str(error).casefold():
            return str(error)
        raise
    raise AssertionError("Expected refusal for " + expected)


def check_originals():
    audit = json.loads((HERE / "classic-privileges-full3-rights98.json").read_bytes())["blocks"]
    archives = sorted({row["archive"] for row in audit})
    for archive in archives:
        sources = {":".join(map(str, src.key)): src for src in scan_cdp(Path(archive), [])}
        for row in (row for row in audit if row["archive"] == archive):
            source = sources[row["provider"]]
            assert hashlib.sha256(source.config_bytes).hexdigest() == row["configSha256"]
            assert source.config["privileges"] == row["privileges"]
            assert not rights_restricted(source.config), row["provider"]
    return len(audit), len(archives)


def controls():
    out = {}
    permits = privileges(integer("permit-edit", 0), integer("permit-commit", 0), integer("permit-listing", 1))
    payware = privileges(integer("permit-edit", 0), integer("is-payware-content", 1))
    cases = [
        ("binary-permits", False, permits),
        ("nested-payware", True, payware),
        ("top-level-payware", True, permits, integer("is-payware-content", 1)),
        ("top-level-drm", True, permits, integer("drm", 1)),
        ("unknown-privilege", True, privileges(integer("permit-download", 0))),
        ("nonbinary-permit-value", True, privileges(integer("permit-edit", 2))),
        ("empty-privileges-container", True, privileges()),
        ("freeware-license", False, permits, text("license", "Use in any payware is strictly prohibited.")),
        ("payware-license", True, permits, text("license", "This asset requires purchase.")),
    ]
    for name, restricted, *fields in cases:
        raw = config("scenery", *fields)
        assert rights_restricted(read_config("config.chump", raw)) is restricted, name
        out[name] = dict(restricted=restricted)

    for name, raw in [
        ("duplicate-binary-permit", config("scenery", privileges(integer("permit-edit", 2), integer("permit-edit", 0)))),
        ("duplicate-binary-payware", config("scenery", permits, integer("payware", 1), integer("payware", 0))),
        ("malformed-binary-permit", config("scenery", privileges(chunk("permit-edit", 1, b"\0" * 5)))),
    ]:
        out[name] = dict(error=denial(lambda: read_config("config.chump", raw), "invalid or repeated Classic rights field"))

    assert config_identity({"config.chump": config("map", permits)}, "map")[1] == KEY
    out["classic-route-positive"] = dict(accepted=True)
    out["classic-route-payware"] = dict(error=denial(
        lambda: config_identity({"config.chump": config("map", payware)}, "map"), "rights-restricted"))

    archive = Corpus([], None)
    for name, allowed, rights in [("classic-vehicle-positive", True, permits), ("classic-vehicle-payware", False, payware)]:
        archive.assets[KEY] = [SimpleNamespace(read=lambda _: config("traincar", rights))]
        if allowed:
            assert archive.resolve(KEY)[2] == KEY
            out[name] = dict(accepted=True)
        else:
            out[name] = dict(error=denial(lambda: archive.resolve(KEY), "rights-restricted"))

    consist = '''kuid <kuid:8123456:198410>
kind consist
username "Rights fixture"
license "Use in any payware is strictly prohibited."
privileges { permit-edit 0 permit-commit 0 permit-listing 1 }
consist-list { car0 { car-kuid <kuid:8123456:198412> car-dir 1 } }
'''
    with TemporaryDirectory() as folder:
        for name, allowed, source in [
                ("text-consist-positive", True, consist),
                ("text-consist-payware", False, consist.replace("permit-edit 0", "is-payware-content 1")),
                ("text-consist-unknown", False, consist.replace("permit-edit 0", "permit-download 0")),
        ]:
            payload = Path(folder) / name
            payload.mkdir()
            raw = source.encode()
            (payload / "config.txt").write_bytes(raw)
            owner = make_source(str(payload), KEY, read_config("config.txt", raw), lambda _: None)
            output = payload.parent / (name + "-converted")
            if allowed:
                assert unsupported(owner) is None
                _, result = convert_consist(owner, payload, output)
                assert result["vehicles"] == [{"kuid": "8123456:198412:0", "facing": True}]
                out[name] = dict(vehicle=result["vehicles"][0])
            else:
                out[name] = dict(error=denial(lambda: convert_consist(owner, payload, output), "rights-restricted"))
                assert not output.exists()
    return out


if __name__ == "__main__":
    original_count, archive_count = check_originals()
    results = controls()
    print(json.dumps(dict(originals=original_count, archives=archive_count, controls=results), indent=2))
