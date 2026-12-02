"""Replay the ANG1 counted ATCH reader on exact WS Kamin and Town Terrace meshes."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from import_local_kuid98 import scan_cdp
from probe_populated_bridge_join98 import ELF_SHA256, PROOF, InitializedRuntime, successful
from unicorn import UC_HOOK_CODE
from unicorn.arm_const import UC_ARM_REG_R0, UC_ARM_REG_R1


def section(mesh):
    offset = 12 if mesh[8:12] == b"IDXM" else 8
    while offset < len(mesh):
        tag, size = struct.unpack_from("<4sI", mesh, offset)
        end = offset + 8 + size
        assert end <= len(mesh)
        if tag == b"ATCH":
            return mesh[offset:end]
        offset = end
    raise ValueError("No authored ATCH section.")


def read(native, names, archive, mesh_name):
    errors = []
    source, = scan_cdp(archive, errors)
    assert not errors, errors
    with TemporaryDirectory() as scratch:
        destination = Path(scratch) / "asset"
        source.extract(destination)
        model, = destination.rglob(mesh_name)
        raw = model.read_bytes()
    block = section(raw)
    data, iterator, result, owner = (native.alloc(length) for length in (len(block), 12, 4, 256))
    native.uc.mem_write(data, block)
    native.uc.mem_write(iterator, struct.pack("<III", data, data, len(block)))
    native.uc.mem_write(owner, bytes(256))
    successful(native, 0x2afc38, [result, owner, iterator], count=2_000_000)
    assert native.read(result) == 0 and native.read(iterator) - data == len(block)
    table = native.read(owner + 0x6c)
    count = native.read(owner + 0x48)
    assert struct.unpack_from("<II", block, 8) == (100, count)
    offset = 16
    rows = []
    for index in range(count):
        size, = struct.unpack_from("<I", block, offset)
        encoded = block[offset + 4:offset + 4 + size]
        offset += 4 + size
        native_frame = bytes(native.uc.mem_read(table + 52 * index, 48))
        name = names[native.read(table + 52 * index + 48)]
        assert encoded.rstrip(b"\0") == name and block[offset:offset + 48] == native_frame
        frame = struct.unpack("<12f", native_frame)
        rows.append(dict(name=name.decode("ascii"), countedNameHex=encoded.hex(), orientation=frame[:9],
                         nativePosition=frame[9:], renderPosition=[frame[9], frame[11], -frame[10]]))
        offset += 48
    return dict(kuid=source.key, member=mesh_name, meshSha256=sha256(raw).hexdigest(),
                atchSha256=sha256(block).hexdigest(), consumedBytes=len(block), rows=rows)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("download_cache", type=Path)
    cli.add_argument("output", type=Path)
    args = cli.parse_args()
    native = InitializedRuntime(PROOF / "live-20261005T143916.055075Z")
    assert native.manifest["nativeSha256"] == ELF_SHA256
    names, tokens = {}, {}
    call = native.base + 0x2aff38
    # The captured process's global name interning buckets aren't initialized.
    # Preserve the native decoded C string and return its stable test token.
    # All the surrounding stream and frame decoding runs in the source ELF.
    assert native.read(call) == 0xe796f002  # ldr pc, [r6, r2]
    native.uc.mem_write(call, struct.pack("<I", 0xe1a00000))  # mov r0, r0

    def intern(uc, _pc, _size, _context):
        text = native.string(uc.reg_read(UC_ARM_REG_R1))
        if text not in tokens:
            token = native.alloc(4)
            names[token], tokens[text] = text, token
        uc.reg_write(UC_ARM_REG_R0, tokens[text])

    native.uc.hook_add(UC_HOOK_CODE, intern, begin=call, end=call)
    cases = [read(native, names, args.download_cache / archive, member) for archive, member in (
        ("6w1glp4f2596.cdp", "bau.im"), ("274hyci22641.cdp", "town_terrace_6_far.im"),
    )]
    with args.output.open("x", encoding="utf-8") as stream:
        json.dump(dict(nativeSha256=ELF_SHA256, entry="0x2afc38", nameInternShim="0x2aff38", cases=cases),
                  stream, indent=2)
        stream.write("\n")


if __name__ == "__main__":
    main()
