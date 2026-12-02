"""Read Classic one-shot and two-part horn banks, including their optional bell."""

from pathlib import PurePosixPath

from classic_engine_sound98 import AUDIO_EXTENSIONS, MAX_WAV_BYTES, read_pcm_sample
from import_local_kuid98 import scalar


MEMBERS = {"main": "horn.wav", "start": "horn_start.wav", "loop": "horn_loop.wav",
           "end": "horn_end.wav", "bell": "idle 1.wav"}


def horn_samples(config, members, read):
    try:
        two_part = float(scalar(config, "two-part", 0))
        three_part = float(scalar(config, "three-part", 0))
    except (ValueError, TypeError, OverflowError) as error:
        raise ValueError("Invalid authored HornSoundSpec flags") from error
    if str(scalar(config, "kind", "")).lower() != "hornsound" or two_part not in (0, 1) or three_part != 0:
        raise ValueError("Supported HornSoundSpec families are one-shot and authored two-part horns")
    if set(config) & {"class", "script", "soundscript"} or config.get("kuid-table", {}) != {}:
        raise ValueError("HornSoundSpec declares additional scripted or KUID-owned sound data")
    authored = {name for name in members if PurePosixPath(name).suffix.casefold() in AUDIO_EXTENSIONS}
    required = {"horn_start.wav", "horn_loop.wav"} if two_part else {"horn.wav"}
    missing = required - authored
    extra = authored - set(MEMBERS.values())
    if missing or extra:
        details = [*("missing " + path for path in sorted(missing)),
                   *("unsupported " + path for path in sorted(extra))]
        raise ValueError("Unsupported authored HornSoundSpec members: " + ", ".join(details))
    samples = {}
    formats = {}
    for role, member in MEMBERS.items():
        if member not in authored:
            continue
        raw = read(member)
        if len(raw) > MAX_WAV_BYTES:
            raise ValueError(f"Authored HornSoundSpec exceeds the PCM member limit at {member}")
        sample, width = read_pcm_sample(raw, member, "hornsound", widths=(1, 2, 3))
        if sample["frames"] <= 0 or not 1 <= sample["sampleRate"] <= 192000:
            raise ValueError(f"Invalid prepared PCM extent for {member}")
        samples[role] = sample
        formats[role] = (min(width, 2), sample["channels"], sample["sampleRate"])
    if two_part and formats["start"] != formats["loop"]:
        raise ValueError("Authored two-part horn attack and sustain PCM formats differ")
    return samples
