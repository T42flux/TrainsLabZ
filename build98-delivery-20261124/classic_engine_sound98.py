"""Read the authored Classic eight-notch engine bank shared by the port's ramping sound owner."""

from hashlib import sha256
from io import BytesIO
import math
from pathlib import PurePosixPath
import wave

from import_local_kuid98 import scalar


RAMP_WAVS = {
    **{f"idle_{notch}": f"idle {notch}.wav" for notch in range(1, 9)},
    **{f"up_{notch}_{notch + 1}": f"up {notch} - {notch + 1}.wav" for notch in range(1, 8)},
    **{f"down_{notch}_{notch - 1}": f"down {notch} - {notch - 1}.wav" for notch in range(2, 9)},
}
OPTIONAL_WAVS = {"start": "start.wav", "stop": "stop.wav"}
MAX_WAV_BYTES = 16 * 1024 * 1024
MAX_BANK_BYTES = 128 * 1024 * 1024
AUDIO_EXTENSIONS = {".wav", ".ogg", ".mp3", ".flac", ".aac", ".aiff", ".aif", ".wma"}


def pcm_sample(raw, member, directory):
    sample, _ = read_pcm_sample(raw, member, directory, widths=(2,))
    return sample


def read_pcm_sample(raw, member, directory, *, widths):
    try:
        with wave.open(BytesIO(raw)) as wav:
            params = wav.getparams()
            if params.comptype != "NONE" or params.nchannels not in (1, 2) or params.sampwidth not in widths:
                raise ValueError(f"Unsupported authored WAV encoding {member}")
            if len(wav.readframes(params.nframes)) != params.nframes * params.nchannels * params.sampwidth:
                raise ValueError(f"Truncated authored WAV sample {member}")
    except (wave.Error, EOFError) as error:
        raise ValueError(f"Invalid authored WAV sample {member}: {error}") from error
    return ({"file": f"original/{directory}/{member}", "sha256": sha256(raw).hexdigest(),
             "frames": params.nframes, "channels": params.nchannels, "sampleRate": params.framerate}, params.sampwidth)


def ramping_samples(config, members, read):
    try:
        style = float(scalar(config, "style", 0))
        ramping = float(scalar(config, "isramping", 1))
        fading = float(scalar(config, "isfading", 0))
        speedup = float(scalar(config, "speedup", 1))
    except (TypeError, ValueError, OverflowError) as error:
        raise ValueError("Invalid authored EngineSoundSpec policy") from error
    if str(scalar(config, "kind", "")).lower() != "enginesound" or style != 0 or ramping != 1:
        raise ValueError("The supported EngineSoundSpec must use Classic ramping style 0")
    if fading not in (0, 1) or not 0 < speedup <= 3.4028234663852886e38 or not math.isfinite(speedup):
        raise ValueError("Invalid authored EngineSoundSpec fading or speedup")
    if set(config) & {"class", "script", "soundscript"} or config.get("kuid-table", {}) != {}:
        raise ValueError("EngineSoundSpec declares additional scripted or KUID-owned sound data")
    authored = {name for name in members if PurePosixPath(name).suffix.casefold() in AUDIO_EXTENSIONS}
    missing = set(RAMP_WAVS.values()) - authored
    extra = authored - set(RAMP_WAVS.values()) - set(OPTIONAL_WAVS.values())
    if missing or extra:
        details = [*("missing " + path for path in sorted(missing)),
                   *("unsupported " + path for path in sorted(extra))]
        raise ValueError("Unsupported authored EngineSoundSpec members: " + ", ".join(details))
    samples = {}
    total = 0
    for clip, member in (RAMP_WAVS | OPTIONAL_WAVS).items():
        if member not in authored:
            continue
        raw = read(member)
        total += len(raw)
        if len(raw) > MAX_WAV_BYTES or total > MAX_BANK_BYTES:
            raise ValueError(f"Authored EngineSoundSpec exceeds the PCM member or bank size limit at {member}")
        sample = pcm_sample(raw, member, "enginesound")
        if sample["frames"] <= 0 or not 1 <= sample["sampleRate"] <= 192000:
            raise ValueError(f"Invalid prepared PCM extent for {member}")
        samples[clip] = sample
    return samples
