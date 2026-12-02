"""Exercise the public importer with versioned Classic DAT fixture packets."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import struct
import subprocess
import sys
from zipfile import ZipFile

from check_classic_route_pair98 import SECOND


ROOT = Path(__file__).resolve().parent
WORK = ROOT / "r738-classic-dat-layout-work"
SECOND_PROFILE = "973022:403289:3"


def words(*values):
    return struct.pack(f"<{len(values)}I", *values)


def version4(source, rule_version):
    assert source[:4] == words(3)
    at, packets = 4, []
    for _ in range(6):
        width, = struct.unpack_from("<I", source, at)
        at += 4
        packets.append(source[at:at + width])
        at += width
    assert source[at:] == packets[5]
    first = packets[0]
    assert first[12:16] == b"RVHB"
    size, = struct.unpack_from("<I", first, 24)
    body = first[28:28 + size]
    assert body[:4] == words(3)
    chump_at = body.index(b"ACS$")
    length, = struct.unpack_from("<I", body, 13)
    text_and_tree = body[13:chump_at]
    assert len(text_and_tree) == 8 + length and text_and_tree[-4:] == words(0)
    active = b"\x01" if rule_version == 5 else b"\0\0\x01"
    payload = active + words(0, 1) + b"\0" + text_and_tree + body[chump_at:]
    sized_rule = words(rule_version, len(payload)) + payload
    packets[0] = first[:24] + words(len(sized_rule)) + sized_rule + first[28 + size:]
    return packets + [words(1, 0, 0)]


def write_version(version, packets, suffix):
    return words(version) + b"".join(words(len(packet)) + packet for packet in packets) + suffix


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("stock", "route_fixture", "profile_fixture", "wagon", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--baseline-modules", type=Path, default=ROOT / "r738-classic-dat-layout-baseline",
                        help="Frozen host modules for the before cases")
    opts = parser.parse_args()
    opts.output.mkdir()
    stock, route, profile, wagon, output = (getattr(opts, name).resolve()
        for name in ("stock", "route_fixture", "profile_fixture", "wagon", "output"))
    source = (profile / "profile.dat").read_bytes()
    packets = version4(source, 6)
    cases, generated = {}, {}
    common = ["--assets", stock, "--vehicle-package", wagon,
              "--route-environment", route / "second-environment.json",
              "--route-track-materials", route / "track-materials.json"]

    def check(name, original, data, failure=None):
        folder = output / (name + "-source")
        shutil.copytree(profile, folder)
        (folder / "profile.dat").write_bytes(data)
        entry = ([WORK / "run_public_import.py", "--dat-module-dir", opts.baseline_modules.resolve(strict=True)]
                 if original else [ROOT / "import_local_kuid98.py"])
        target, state = output / (name + ".zip"), output / (name + "-state")
        args = [sys.executable, "-B", *entry, *common, "--state-dir", state, "--package", target,
                route / "second-map", folder, route / "second-paint"]
        result = subprocess.run(list(map(str, args)), capture_output=True, timeout=120)
        (output / (name + ".log")).write_bytes(result.stdout + result.stderr)
        assert not state.exists()
        assert (folder / "profile.dat").read_bytes() == data
        if failure:
            assert result.returncode and failure.encode() in result.stderr, (name, result.stderr)
            assert not target.exists()
            cases[name] = dict(refused=failure)
        else:
            assert result.returncode == 0, (name, result.stderr)
            result_row, = json.loads(result.stdout)["assets"]
            assert result_row["authoredProfile"] == SECOND_PROFILE
            with ZipFile(target) as zip_file:
                members = [member for member in zip_file.namelist() if member.endswith("/session/profile.dat")]
                native, = members
                assert zip_file.read(native) == data
                prefix = f"maps/{SECOND['map']}/authored/"
                rules = json.loads(zip_file.read(prefix + "programs.json"))["sessions"][0]["rules"]
                assert rules[0]["properties"]["timeraterule.hour"] == [5]
                assert rules[0]["properties"]["timeraterule.mins"] == [37]
            cases[name] = dict(route=result_row, packageSha256=sha256(target.read_bytes()).hexdigest(),
                               nativeDatSha256=sha256(data).hexdigest())
            generated[name] = target

    check("v3-before", True, source)
    check("v3-after", False, source)
    assert generated["v3-before"].read_bytes() == generated["v3-after"].read_bytes()
    dat4 = write_version(4, packets, packets[5])
    check("v4-before", True, dat4, "Unsupported session profile container version")
    check("v4-after", False, dat4)
    check("v4-rule-version-5", False, write_version(4, version4(source, 5), packets[5]))
    check("unknown-envelope", False, write_version(5, packets, packets[5]), "Unsupported session profile container version")
    check("short-clock-copy", False, dat4[:-1], "matching native clock suffix")
    check("active-extension", False, write_version(4, packets[:6] + [words(1, 1, 0)], packets[5]),
          "Unsupported extension in editable native profile DAT")
    body = bytearray(packets[0])
    struct.pack_into("<I", body, 32, 0)
    check("wrong-rule-size", False, write_version(4, [body, *packets[1:]], packets[5]),
          "Unsupported ScenarioBehavior6 body framing")
    assert (profile / "profile.dat").read_bytes() == source
    (output / "result.json").write_text(json.dumps(dict(passed=True, cases=cases), indent=2) + "\n", encoding="utf-8")
    print(f"{len(cases)} public Classic DAT compatibility checks passed")


if __name__ == "__main__":
    main()
