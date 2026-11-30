"""Guard and replay JA per-member error handling through the normal KUID importer."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct
import sys
from tempfile import TemporaryDirectory
from types import ModuleType

import import_local_kuid98 as stock
from ja_format import crc32_bzip2
from make_local_kuid_fixture98 import USER, create


def prior_converter98(source):
    current = b"                yield from scan_ja(path, scope, errors=errors)"
    if source.count(current) != 1:
        raise ValueError("The Build 98 JA entry-point anchor changed.")
    return source.replace(current, b"                yield from scan_ja(path, scope)")


def write_ja(path, records):
    """Write a small raw FIL/IDX archive used only for the replay."""
    data = bytearray(44)
    index = bytearray()
    for name, content, corrupt in records:
        encoded = name.encode("ascii")
        assert len(encoded) < 260
        checksum = crc32_bzip2(content) ^ int(corrupt)
        offset = len(data) + 296
        header = bytearray(288)
        header[:len(encoded)] = encoded
        struct.pack_into("<III", header, 260, len(content), len(content), checksum)
        data += b"FIL " + struct.pack("<I", len(header) + len(content)) + header + content
        row = bytearray(296)
        struct.pack_into("<II", row, 0, offset, len(content))
        row[8:8 + len(encoded)] = encoded.lower()
        struct.pack_into("<III", row, 0x10C, len(content), len(content), checksum)
        index += row
    struct.pack_into("<12s4sIIIII", data, 0, b"ARCHINFO ", b"0CRA", 0x102, len(records), len(data), 0, 2)
    path.write_bytes(data + b"IDX " + struct.pack("<I", len(index)) + index)


def replay(assets):
    source = Path(stock.__file__)
    old_bytes = prior_converter98(source.read_bytes())
    module = ModuleType("build98_ja_member_isolation_probe")
    module.__file__ = str(source)
    sys.modules[module.__name__] = module
    exec(compile(old_bytes, str(source), "exec"), module.__dict__)
    with TemporaryDirectory(prefix="r550-ja-isolation-") as temporary:
        scratch = Path(temporary)
        loose = scratch / "loose"
        create(loose)
        bad_folder = stock.source_folder((USER, 193000, 2)).as_posix()
        bad = bad_folder + "/config.txt"
        records = [(bad, f"kuid <kuid2:{USER}:193000:2>\nkind scenery\n".encode(), True)]
        for item in sorted(loose.rglob("*")):
            if item.is_file():
                records.append((item.relative_to(loose).as_posix(), item.read_bytes(), False))
        archive = scratch / "corrupt-then-valid.ja"
        write_ja(archive, records)

        before = module.add_sources([archive], scratch / "before", assets)
        assert [row["status"] for row in before] == ["unreadable"], before
        assert not (stock.data_root(scratch / "before") / "assets-index.json").exists()

        state = scratch / "after"
        after = stock.add_sources([archive], state, assets)
        assert [row["status"] for row in after] == ["unreadable", "installed", "installed", "installed"], after
        assert after[0]["source"].endswith(bad_folder)
        root = stock.data_root(state)
        installed = json.loads((root / "assets-index.json").read_bytes())["assets"]
        assert {row["kind"] for row in installed} == {"scenery", "track", "groundtexture"}
        for member, payload, corrupt in records:
            target = root / "local" / member
            if corrupt:
                assert not target.exists()
            else:
                assert target.read_bytes() == payload
        return dict(
            archiveSha256=sha256(archive.read_bytes()).hexdigest(), priorConverterSha256=sha256(old_bytes).hexdigest(),
            before=[row["status"] for row in before], after=[row["status"] for row in after],
            installed=[f"{row['user']}:{row['content']}:{row['version']}" for row in installed],
            originalMembersReadBack=len(records) - 1,
        )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path, help="The candidate's read-only TrainzResources directory")
    args = parser.parse_args()
    print(json.dumps(replay(args.assets), indent=2))
