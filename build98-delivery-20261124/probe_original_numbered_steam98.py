"""Record the exact Trainz 12 numbered steam activation and RPM evidence."""

import argparse
import json
from pathlib import Path
from struct import unpack_from

import probe_camera_message_producers98  # Initialize the pinned Capstone dependency.
from capstone import Cs, CS_ARCH_X86, CS_MODE_32

from inspect_gs4_original_rpm98 import DESKTOP, DESKTOP_SHA, MOBILE, MOBILE_SHA, RPM, exact_bytes, read_tables


def verify(desktop, mobile):
    native = exact_bytes(desktop, DESKTOP_SHA)
    arm = exact_bytes(mobile, MOBILE_SHA)
    assert read_tables(native, 0x6BCFF8, 0x7C4C40, 0x400000) == read_tables(arm, 0xC72480, 0xDBEBA0, 0)
    decode = Cs(CS_ARCH_X86, CS_MODE_32)

    def exact(address, mnemonic, operands, length):
        instruction = next(decode.disasm(native[address - 0x400000:address - 0x400000 + length], address))
        assert (instruction.mnemonic, instruction.op_str) == (mnemonic, operands), hex(address)
        return f"{address:#x} {instruction.mnemonic} {instruction.op_str}"

    assert native[0xAE2368 - 0x400000:0xAE2368 - 0x400000 + 10] == b"isfreeway\x00"
    activation = [
        exact(0xA42037, "push", "0xae2368", 5),
        exact(0xA42048, "mov", "dword ptr [0xc3a5c0], eax", 5),
        exact(0x9D67A7, "push", "0xc3a5c0", 5),
        exact(0x9D67C7, "setne", "cl", 3),
        exact(0x9D67CE, "mov", "byte ptr [esi + 0xa4], cl", 6),
        exact(0x403D85, "mov", "al, byte ptr [eax + 0xa4]", 6),
        exact(0x403DB3, "call", "0x405550", 5),
    ]
    rate = [
        exact(0x935EFD, "mulss", "xmm0, xmm1", 4),
        exact(0x935F06, "divss", "xmm0, xmm1", 4),
        exact(0x935F0A, "cvttss2si", "edx, xmm0", 4),
        exact(0x935F0F, "call", "eax", 2),
    ]
    constants = {name: unpack_from("<f", native, addr - 0x400000)[0] for name, addr in
                 {"cutoffRpm": 0xABD878, "secondsPerMinute": 0xABD87C, "sourceRate": 0xB0A008,
                  "angularRateToRpm": 0xB0A018, "gainFloor": 0xABD9C4}.items()}
    assert constants["cutoffRpm"] == 30 and constants["secondsPerMinute"] == 60 and constants["sourceRate"] == 22050
    assert abs(constants["angularRateToRpm"] - 60 / 6.283185307179586) < 0.000001
    assert abs(constants["gainFloor"] - 0.1) < 0.000001
    return {"passed": True, "desktopSha256": DESKTOP_SHA, "mobileSha256": MOBILE_SHA,
            "ladder": RPM, "constants": constants, "activation": activation, "rate": rate,
            "sourceTag": "SplineBaseSpec.isfreeway", "scope": "Static original loader and updater evidence"}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--desktop", type=Path, default=DESKTOP)
    parser.add_argument("--mobile", type=Path, default=MOBILE)
    args = parser.parse_args()
    args.output.write_text(json.dumps(verify(args.desktop, args.mobile), indent=2) + "\n", encoding="utf-8")
