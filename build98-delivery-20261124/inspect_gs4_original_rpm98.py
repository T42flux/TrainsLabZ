"""Verify the original SteamEngineSound RPM tables and preserved GS-4 provider."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import struct
import wave


DELIVERY = Path(__file__).resolve().parent
MOBILE = DELIVERY.parent / "TrainsLabZ/research/references/apk-libs/libtrainz_ang1gs.so"
DESKTOP = Path("D:/SteamLibrary/steamapps/common/TS2012/bin/trainz.exe")
MOBILE_SHA = "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66"
DESKTOP_SHA = "5617e3485a234923e08fed4f761e5775ebb4ac0eef8f7997d93bdc0e21cf5952"
CONFIG_SHA = "0687b0d37547cac2a9b20182f9ee6746784986cc4e8bc84d042963ba22c3567b"
RPM = (30, 35, 40, 50, 60, 75, 90, 100, 125, 150, 175, 200, 250, 300, 350,
       400, 500, 600, 700, 800, 1000, 1200, 1400, 1600, 2000)


def exact_bytes(path, expected_sha):
    data = path.read_bytes()
    actual_sha = hashlib.sha256(data).hexdigest()
    if actual_sha != expected_sha:
        raise ValueError(f"{path}: expected sha256 {expected_sha}, got {actual_sha}")
    return data


def read_tables(data, rpm_offset, pointer_offset, filename_base):
    rates = struct.unpack_from("<25I", data, rpm_offset)
    pointers = struct.unpack_from("<25I", data, pointer_offset)
    filenames = tuple(
        data[position:data.index(0, position)].decode("ascii")
        for address in pointers
        for position in (address - filename_base,)
    )
    assert rates == RPM
    assert tuple(name.lower() for name in filenames) == tuple(
        f"steam_loop_{rate}rpm.wav" for rate in rates
    )
    return filenames


def disassemble_desktop(data):
    # Reuse the workspace Capstone dependency bootstrap.
    import probe_camera_message_producers98  # noqa: F401
    from capstone import Cs, CS_ARCH_X86, CS_MODE_32

    decoder = Cs(CS_ARCH_X86, CS_MODE_32)
    for start, stop in (
        (0x571B3B, 0x571B50), (0x571C81, 0x571CC7),
        (0x5BBCE1, 0x5BBD48), (0x9357D0, 0x9357FC), (0x935893, 0x9358B8),
        (0x935D59, 0x935DDA), (0x935E88, 0x935F37), (0x936178, 0x9361BF),
    ):
        print(f"\n{start:#x}–{stop:#x}")
        for instruction in decoder.disasm(data[start - 0x400000:stop - 0x400000], start):
            print(f"{instruction.address:08x} {instruction.mnemonic} {instruction.op_str}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mobile", type=Path, default=MOBILE)
    parser.add_argument("--desktop", type=Path, default=DESKTOP)
    parser.add_argument("--desktop-disassembly", action="store_true")
    args = parser.parse_args()
    mobile = exact_bytes(args.mobile, MOBILE_SHA)
    desktop = exact_bytes(args.desktop, DESKTOP_SHA)
    mobile_names = read_tables(mobile, 0xC72480, 0xDBEBA0, 0)
    desktop_names = read_tables(desktop, 0x6BCFF8, 0x7C4C40, 0x400000)
    assert mobile_names == desktop_names
    assert struct.unpack_from("<2I", mobile, 0xDCC5E0) == (0x13D544, 0x13E228)
    assert struct.unpack_from("<2I", desktop, 0x6E0F90) == (0x9356D0, 0x935C00)

    capture = DELIVERY / "r649-gs4-authored-chuff"
    record = json.loads((capture / "audio.json").read_text(encoding="utf-8"))
    resource = record["resources"]["enginesound"]
    assert resource["requested"] == [126323, 53050, 1]
    assert resource["provider"] == [126323, 53050, 2]
    assert resource["configSha256"] == CONFIG_SHA
    sound_dir = capture / "original/enginesound"
    config = exact_bytes(sound_dir / "config.chump", CONFIG_SHA)
    assert b"trainz-build\0\x02" + struct.pack("<f", 2.8) in config
    assert all(
        tag not in config
        for tag in (b"number-cylinders", b"number-power-strokes", b"number-slow-sounds")
    )
    wav_files = {path.name.lower(): path for path in sound_dir.iterdir() if path.suffix.lower() == ".wav"}
    present = []
    for rate, name in zip(RPM, mobile_names):
        path = wav_files.get(name.lower())
        if path is not None:
            with wave.open(str(path), "rb") as pcm:
                assert pcm.getnchannels() == 1 and pcm.getframerate() == 22050
            present.append(rate)
    assert tuple(present) == RPM[:14]
    assert len(wav_files) == 22
    assert all(f"piston_stroke{slot}.wav" in wav_files for slot in range(1, 5))
    assert not wav_files.keys() & {"steam_loop.wav", "steam_loop_med.wav"}
    assert sum(re.fullmatch(r"steam_loop_\d+rpm\.wav", name) is not None for name in wav_files) == len(present)
    print(json.dumps({
        "mobileSha256": MOBILE_SHA,
        "desktopSha256": DESKTOP_SHA,
        "sameNativeRpmTable": list(RPM),
        "gs4Provider": resource["provider"],
        "configSha256": CONFIG_SHA,
        "gs4RpmClips": present,
        "gs4Waves": len(wav_files),
    }, indent=2))
    if args.desktop_disassembly:
        disassemble_desktop(desktop)


if __name__ == "__main__":
    main()
