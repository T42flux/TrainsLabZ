"""Replay the independent original Track Object visual-eligibility branches."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE / "oracle-deps"), str(HERE / "oracle_native")]
from native81 import BINARY, Native
from unicorn import UC_HOOK_CODE
from unicorn.arm_const import UC_ARM_REG_PC, UC_ARM_REG_R0, UC_ARM_REG_R7


EXPECTED_SHA = "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66"
GOT = 0xE0C9BC
FLAG = 0x400
SPEED_FLAG = 0x2000
BUFFER_FLAG = 0x8000
EDITOR_CONTEXT = 0xF144D0
DRIVER_CONTEXT = 0xF142A0


def load_policy(native, decoded_value, independent_flag):
    spec = native.alloc(0x300)
    native.write(spec + 0x190, FLAG | independent_flag)
    native.uc.reg_write(UC_ARM_REG_R7, spec)
    native.uc.reg_write(UC_ARM_REG_R0, decoded_value)
    native.uc.emu_start(0x4DA7F4, 0x4DA81C, count=32)
    if native.uc.reg_read(UC_ARM_REG_PC) != 0x4DA81C:
        raise RuntimeError("Original visibility bit branch did not complete")
    result = native.read(spec + 0x190)
    if result != independent_flag | (FLAG if decoded_value else 0):
        raise RuntimeError("Original visibility value or independent movement flag changed")
    return result


def actor_visible(native, flags, driver, editor):
    actor = native.alloc(0x430)
    scene = native.alloc(0x500)
    native.write(actor + 0x18, flags)
    native.write(DRIVER_CONTEXT, driver)
    native.write(EDITOR_CONTEXT, editor)

    # Keep the normal scene byte +0x48b cleared for both modes. This only
    # supplies the actor's context object to the unmodified original branch.
    scene_getter = native.read(GOT + native.read(0x4DDBC4))
    native.hooks[scene_getter] = lambda sim: sim.uc.reg_write(UC_ARM_REG_R0, scene)
    admitted = []

    def before_visual_attachment(uc, address, _size, _data):
        admitted.append(address)
        uc.emu_stop()

    hook = native.uc.hook_add(UC_HOOK_CODE, before_visual_attachment, begin=0x4DDA30, end=0x4DDA30)
    try:
        native.call(0x4DD9E4, [actor], count=128)
    except RuntimeError:
        if not admitted:
            raise
    finally:
        native.uc.hook_del(hook)
        native.hooks.pop(scene_getter)
    result = len(admitted) == 1
    if result != (not flags & FLAG or (not driver and bool(editor))):
        raise RuntimeError("Original scene eligibility branch differs")
    return result


def main(output, rail_end):
    binary = BINARY.read_bytes()
    digest = sha256(binary).hexdigest()
    if digest != EXPECTED_SHA or binary[0xC8D7EC:0xC8D7FA] != b"surveyor-only\0":
        raise RuntimeError("Original ELF or exact visibility tag differs")
    native = Native()
    if (native.read(GOT + native.read(0x4DA9D8)) != 0xF15060 or
            native.read(GOT + native.read(0x4DDBE0)) != 0x11EF2C):
        raise RuntimeError("Original tag or mode predicate reference differs")
    independent_flag = BUFFER_FLAG if rail_end else SPEED_FLAG
    if rail_end and native.read(0x4BCC60) != 0xE3A0A902:
        raise RuntimeError("Original buffer blocking flag instruction differs")
    rows = []
    for value in (0, 1):
        flags = load_policy(native, value, independent_flag)
        for driver, editor in ((0, 0), (1, 0), (0, 1), (1, 1)):
            rows.append(dict(decodedValue=value, flags=hex(flags), driverContext=bool(driver),
                             editorContext=bool(editor), reachesVisualAttachment=actor_visible(native, flags, driver, editor)))
    with output.open("x", encoding="utf-8") as stream:
        json.dump(dict(elfSha256=digest, exactString="0xc8d7ec", tagStorage="0xf15060",
                       sourceReader="0x4da7d8", sourceFlag="0x400", actorReader="0x4dd9e4",
                       visualAttachmentTest="0x4dda30", modePredicate="0x11ef2c",
                       independentMovementFlag=hex(independent_flag),
                       scope="Original ARM flag and visual-eligibility decisions. Supplies decoded values and the scene context.",
                       rows=rows), stream, indent=2)
        stream.write("\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--rail-end", action="store_true")
    arguments = parser.parse_args()
    main(arguments.output, arguments.rail_end)
