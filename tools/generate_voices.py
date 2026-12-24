"""Generate the three Chinese reminder voice clips used by WhaleFocus v1.4.

Requires: network access, `edge-tts`, `soundfile`, `scipy`, `numpy`.
Each line is rendered with the warm female voice zh-CN-XiaoxiaoNeural at its natural
default rate (0%), resampled to 44.1 kHz, converted to 16-bit stereo PCM, padded/trimmed
to exactly 3.000 seconds, peak-normalized to -1 dBFS and written as
design/voices/<name>.wav plus the app asset.

Usage (from the repository root):
    python tools/generate_voices.py
"""

from __future__ import annotations

import asyncio
import hashlib
import wave
from pathlib import Path

import edge_tts
import numpy as np
import soundfile as sf
from scipy.signal import resample_poly

ROOT = Path(__file__).resolve().parents[1]
VOICE_DIR = ROOT / "design" / "voices"
RAW_DIR = VOICE_DIR / "_raw_tts"
ASSET_DIR = ROOT / "src" / "WhaleFocus" / "Assets" / "sounds"
VOICE = "zh-CN-XiaoxiaoNeural"
SR = 44100
TARGET_FRAMES = 3 * SR
TARGET_PEAK = 10 ** (-1.0 / 20.0)
SEED = 1400

# v1.4.1: use the voice's natural default speed for all three lines (the previous
# slowed-down -18% / -38% delivery felt too slow). The 3.000 s container is kept,
# with the extra time left as trailing silence after the faster spoken line.
JOBS = [
    ("护眼", "看远处，眨眨眼。", "+0%"),
    ("久坐", "起来走两步。", "+0%"),
    ("喝水", "喝点水吧。", "+0%"),
]


async def render_mp3s() -> None:
    RAW_DIR.mkdir(parents=True, exist_ok=True)
    for name, text, rate in JOBS:
        output = RAW_DIR / f"{name}.mp3"
        communicate = edge_tts.Communicate(
            text, VOICE, rate=rate, pitch="+0Hz", volume="+0%"
        )
        await communicate.save(str(output))
        print(f"TTS {name}: {text!r} voice={VOICE} rate={rate} -> {output.name}")


def process_clip(name: str, rng: np.random.Generator) -> None:
    raw_path = RAW_DIR / f"{name}.mp3"
    audio, sample_rate = sf.read(str(raw_path), dtype="float64", always_2d=True)
    mono = audio.mean(axis=1)
    if sample_rate != SR:
        from math import gcd

        divisor = gcd(SR, sample_rate)
        mono = resample_poly(mono, SR // divisor, sample_rate // divisor)

    if len(mono) >= TARGET_FRAMES:
        mono = mono[:TARGET_FRAMES]
    else:
        mono = np.pad(mono, (0, TARGET_FRAMES - len(mono)))

    # Very small edge ramps only protect against start/end clicks.
    fade_in = int(0.005 * SR)
    fade_out = int(0.025 * SR)
    mono[:fade_in] *= np.sin(np.linspace(0, np.pi / 2, fade_in)) ** 2
    mono[-fade_out:] *= np.cos(np.linspace(0, np.pi / 2, fade_out)) ** 2

    stereo = np.column_stack([mono, mono])
    peak = float(np.max(np.abs(stereo))) or 1.0
    stereo *= TARGET_PEAK / peak
    dither = (rng.random(stereo.shape) - rng.random(stereo.shape)) / 32768.0
    pcm = np.int16(np.clip(np.round((stereo + dither) * 32767), -32768, 32767))

    for output_dir in (VOICE_DIR, ASSET_DIR):
        output_dir.mkdir(parents=True, exist_ok=True)
        output_path = output_dir / f"{name}.wav"
        with wave.open(str(output_path), "wb") as stream:
            stream.setnchannels(2)
            stream.setsampwidth(2)
            stream.setframerate(SR)
            stream.writeframes(pcm.tobytes())

    decoded = pcm.astype(np.float64) / 32768.0
    rms_db = 20 * np.log10(np.sqrt(np.mean(decoded ** 2)) + 1e-30)
    peak_db = 20 * np.log10(np.max(np.abs(decoded)) + 1e-30)
    print(
        f"{name}.wav: {len(decoded) / SR:.3f}s  peak={peak_db:.2f} dBFS  "
        f"rms={rms_db:.2f} dBFS  bytes={pcm.nbytes + 44}  "
        f"sha256={hashlib.sha256(pcm.tobytes()).hexdigest()[:16]}"
    )


def main() -> None:
    asyncio.run(render_mp3s())
    rng = np.random.default_rng(SEED)
    for name, _, _ in JOBS:
        process_clip(name, rng)


if __name__ == "__main__":
    main()
