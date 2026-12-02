"""Read Classic horn banks and their independent optional bell."""

from pathlib import PurePosixPath

from classic_engine_sound98 import AUDIO_EXTENSIONS, MAX_WAV_BYTES, read_pcm_sample
from import_local_kuid98 import scalar


MEMBERS = {"main": "horn.wav", "start": "horn_start.wav", "loop": "horn_loop.wav",
           "end": "horn_end.wav", "bell": "idle 1.wav"}
THREE_PART_MEMBERS = {"start": "horn/start.wav", "loop": "horn/idle 1.wav",
                      "end": "horn/stop.wav", "bell": "idle 1.wav"}


def horn_samples(config, members, read):
    try:
        two_part = float(scalar(config, "two-part", 0))
        three_part = float(scalar(config, "three-part", 0))
        build = float(scalar(config, "trainz-build", 1))
    except (ValueError, TypeError, OverflowError) as error:
        raise ValueError("Invalid authored HornSoundSpec flags") from error
    if not 0 < build <= 3.8:
        raise ValueError("HornSoundSpec exceeds the supported build through Trainz 12")
    if (str(scalar(config, "kind", "")).lower() != "hornsound" or two_part not in (0, 1) or
            three_part not in (0, 1) or two_part == three_part == 1):
        raise ValueError("Supported HornSoundSpec families are one-shot and authored two-part horns or separately authored three-part horns")
    if set(config) & {"class", "script", "soundscript"} or config.get("kuid-table", {}) != {}:
        raise ValueError("HornSoundSpec declares additional scripted or KUID-owned sound data")
    authored = {name for name in members if PurePosixPath(name).suffix.casefold() in AUDIO_EXTENSIONS}
    if three_part:
        paths = THREE_PART_MEMBERS
        required = {paths[role] for role in ("start", "loop", "end")}
        # The author may separately provide sounds for a script or extension.
        # Preserve the inputs through normal packaging without binding them to the horn button.
        authored = {name for name in authored if not name.startswith("sound/")}
    else:
        paths = MEMBERS
        required = {paths["start"], paths["loop"]} if two_part else {paths["main"]}
    missing = required - authored
    extra = authored - set(paths.values())
    if missing or extra:
        details = [*("missing " + path for path in sorted(missing)),
                   *("unsupported " + path for path in sorted(extra))]
        raise ValueError("Unsupported authored HornSoundSpec members: " + ", ".join(details))
    samples = {}
    formats = {}
    for role, member in paths.items():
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
