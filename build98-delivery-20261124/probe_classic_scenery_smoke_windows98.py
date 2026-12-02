"""Read the exact remaining Classic smoke shapes and run the original scheduler."""

import argparse
from hashlib import sha256
import json
import math
from pathlib import Path
import struct

from import_local_kuid98 import scan_cdp
from probe_classic_scenery_smoke_source98 import bind_decimal_format, native_spec, smoke_block
from probe_populated_bridge_join98 import ELF_SHA256, PROOF, InitializedRuntime, successful
from probe_native_wind98 import bits, single
from initialized_runtime import REGS, elf


def bind_fmod(native):
    slot, = (slot for slot, name in elf.IMPORTS.items() if name == "fmodf")
    target = native.alloc(4)
    native.write(native.base + slot, target)

    def fmod(runtime):
        first, second = (single(runtime.uc.reg_read(reg)) for reg in REGS[:2])
        runtime.uc.reg_write(REGS[0], bits(math.fmod(first, second)))

    native.hooks[target] = fmod


def measure(native, source, name):
    spec = native_spec(native, smoke_block(source.config_bytes, name))
    count, table = struct.unpack("<II", native.uc.mem_read(spec + 0x94, 8))
    assert 0 < count <= 64 and table
    windows = [struct.unpack("<21f", native.uc.mem_read(table + i * 0x54, 84)) for i in range(count)]
    assert native.read(spec + 0xc) == 3
    assert native.read(spec + 0x60, "f") == 1 and native.read(spec + 0x70, "f") == .5

    def write(address, fmt, value):
        native.uc.mem_write(address, struct.pack(fmt, value))

    emitter = native.alloc(0x150)
    native.uc.mem_write(emitter, bytes(0x150))
    cache = native.alloc(count * 0x38)
    for index, row in enumerate(windows):
        write(cache + index * 0x38, "<f", row[2])
    write(emitter + 0xa0, "<I", spec)
    write(emitter + 0xb8, "<I", cache)
    write(emitter + 0xb0, "<f", native.read(spec + 0x74, "f"))
    write(emitter + 0xb4, "<f", native.read(spec + 0x78, "f"))
    write(emitter + 0xd0, "<f", 1)
    samples = []
    # Include phase zero, exactly 1, the two retained Town Hall ranges, all
    # authored boundaries and a phase before the single wrapped Terrace interval.
    for phase in sorted({0., .04, .175, .24, .25, .28, .4, .5, .55, .625, .75, .875, 1.,
                         *(row[0] for row in windows), *(row[0] + row[1] for row in windows if row[1] >= 0)}):
        native_phase_input = phase - .5 if .5 <= phase <= 1 else phase + .5
        write(emitter + 0x34, "<f", 0)
        write(emitter + 0xbc, "<f", native_phase_input)
        emitted = successful(native, 0x275d28, [emitter, 0x3f800000], count=100_000)
        credit = native.read(emitter + 0x34, "f")
        samples.append(dict(phase=phase, input=native_phase_input, emitted=emitted, credit=credit,
                            index=native.read(emitter + 0x10c) if emitted or credit else None))
    return dict(authored=source.config[name], nativeWindows=windows, samples=samples)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("download_cache", type=Path)
    cli.add_argument("census", type=Path)
    cli.add_argument("output", type=Path)
    args = cli.parse_args()
    root = Path(__file__).resolve().parent
    export = root / "trainz22-route-dependencies-live98"
    census = json.loads(args.census.read_text(encoding="utf-8-sig"))
    paths = {}
    for row in census["assets"]:
        if "scenery field: smoke" in row["needs"]:
            provider = tuple(map(int, row["provider"].split(":")))
            paths.setdefault(row["source"].split(":", 1)[1], set()).add(provider)
    assert sum(map(len, paths.values())) == 9
    paths["274hyci22641.cdp"] = {(1942, 25027, 1)}
    native = InitializedRuntime(PROOF / "live-20261005T143916.055075Z")
    assert native.manifest["nativeSha256"] == ELF_SHA256
    bind_decimal_format(native)
    bind_fmod(native)
    cases = []
    for name, keys in sorted(paths.items()):
        archive = next(path for path in (args.download_cache / name, export / "approved-export-r1" / name,
                                        export / name) if path.is_file())
        errors = []
        for source in scan_cdp(archive, errors):
            if source.key not in keys:
                continue
            emitters = {field: measure(native, source, field) for field in source.config
                        if field.startswith("smoke") and field[5:].isdigit()}
            cases.append(dict(kuid=source.key, name=source.name, archive=name,
                              configSha256=sha256(source.config_bytes).hexdigest(), emitters=emitters))
        assert not errors, errors
    assert len(cases) == 10
    with args.output.open("x", encoding="utf-8") as stream:
        json.dump(dict(nativeSha256=ELF_SHA256, parser="0x27389c", scheduler="0x275d28", hostScalarImport="fmodf", cases=cases), stream, indent=2)
        stream.write("\n")


if __name__ == "__main__":
    main()
