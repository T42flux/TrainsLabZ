"""Bind an authored Classic numbered EngineSoundSpec to a private prepared steam component."""

from pathlib import Path
import re
from hashlib import sha256
from tempfile import TemporaryDirectory

from classic_engine_sound98 import pcm_sample
from import_local_kuid98 import config_key, read_config, reparse, rights_restricted, scalar


REFERENCE_RPM = (30, 35, 40, 50, 60, 75, 90, 100, 125, 150, 175, 200, 250, 300, 350,
                 400, 500, 600, 700, 800, 1000, 1200, 1400, 1600, 2000)
MAX_SAMPLE = 16 * 1024 * 1024
MAX_BANK = 128 * 1024 * 1024


def read_member(path, size):
    if reparse(path):
        raise ValueError(f"Numbered steam source member changed while being prepared: {path.name}")
    with path.open("rb") as stream:
        data = stream.read(size + 1)
    if len(data) != size:
        raise ValueError(f"Numbered steam source member changed while being prepared: {path.name}")
    return data


def bind(stage: Path, body: dict, engine_sound: Path) -> tuple[dict, dict]:
    """Return manifest metadata and retain the exact source files in a fresh staging directory."""
    if reparse(engine_sound) or not engine_sound.is_dir():
        raise ValueError("Numbered EngineSoundSpec requires a physical loose source directory")
    sources = {}
    total = 0
    for member in engine_sound.iterdir():
        name = member.name.lower()
        if reparse(member) or not member.is_file() or not re.fullmatch(r"[a-z0-9_.-]+", name) or name in sources:
            raise ValueError(f"Unsupported or duplicate numbered steam source member {member.name}")
        size = member.stat().st_size
        total += size
        if size <= 0 or size > MAX_SAMPLE or total > MAX_BANK or len(sources) >= 256:
            raise ValueError("Numbered steam source bank exceeds its member or byte limit")
        sources[name] = member, size

    config_path = sources.get("config.chump")
    if config_path is None or config_path[1] > 1024 * 1024:
        raise ValueError("Numbered steam sound requires its original bounded config.chump")
    raw_config = read_member(*config_path)
    config = read_config("config.chump", raw_config)
    requested = config_key(body.get("enginesound"))
    provider = config_key(config.get("kuid"))
    if (requested[:2] != provider[:2] or provider[2] < requested[2] or config.get("kind") != "enginesound" or
            rights_restricted(config) or config.get("script") or config.get("class")):
        raise ValueError("Numbered steam sound differs from the traincar's authored provider")

    build = scalar(config, "trainz-build", 1)
    if not isinstance(build, (int, float)) or not 0 < build <= 3.8:
        raise ValueError("Unsupported numbered steam sound build")
    for name, default, maximum, minimum in (
        ("number-cylinders", 2, 32, 1), ("number-power-strokes", 1 if build < 2.8 else 2, 32, 1),
        ("number-slow-sounds", 4, 128, 1), ("style", 1, 1, 0), ("isramping", 1, 1, 0), ("isfading", 0, 1, 0),
    ):
        value = scalar(config, name, default)
        if not isinstance(value, (int, float)) or not minimum <= value <= maximum or value != int(value):
            raise ValueError(f"Invalid numbered steam sound field {name}")
    speedup = scalar(config, "speedup", 1)
    if not isinstance(speedup, (int, float)) or not 0 < speedup < float("inf"):
        raise ValueError("Invalid numbered steam sound speedup")

    loop_names = {f"steam_loop_{rpm}rpm.wav" for rpm in REFERENCE_RPM} & sources.keys()
    if not loop_names:
        raise ValueError("The declared steam sound has no supported numbered loops")
    variants = int(scalar(config, "number-slow-sounds", 4))
    playable = loop_names | {f"piston_stroke{index}.wav" for index in range(1, variants + 1)}
    original = stage / "original"
    original.mkdir(exist_ok=True)
    members = {}
    with TemporaryDirectory(prefix=".numbered-steam-", dir=original) as temp:
        folder = Path(temp) / "enginesound"
        folder.mkdir()
        for name, source in sorted(sources.items()):
            data = raw_config if name == "config.chump" else read_member(*source)
            if name in playable:
                sample = pcm_sample(data, name, "enginesound")
                if sample["channels"] != 1 or sample["sampleRate"] != 22050 or not sample["frames"]:
                    raise ValueError(f"Numbered steam sample must retain mono 22050 Hz PCM: {name}")
            target = folder / name
            target.write_bytes(data)
            members[name] = {"bytes": len(data), "sha256": sha256(data).hexdigest()}
        folder.rename(original / folder.name)
    return {"requested": requested}, {"kuid": provider, "members": members}
