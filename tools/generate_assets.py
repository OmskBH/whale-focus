"""Rebuild the bitmap, icon and combination-sound assets used by WhaleFocus.

Usage (from the repository root):
    python tools/generate_assets.py

Requires Pillow and numpy. The original user-supplied artwork lives in
design/source.webp and is never modified. The three sound-effect clips in
design/ (eye.wav, sedentary.wav, water.wav) and the three TTS clips in
design/voices/ (护眼.wav, 久坐.wav, 喝水.wav) are frozen stems. This script
copies them byte-for-byte and deterministically remixes the four combination
chime WAVs. Run tools/generate_voices.py separately when the TTS clips need
to be regenerated from the online neural voice.
"""

from __future__ import annotations

import shutil
import wave
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "design" / "source.webp"
ASSETS = ROOT / "src" / "WhaleFocus" / "Assets"
SOUNDS = ASSETS / "sounds"
SR = 44100
SEED = 42

APPROVED_STEMS = ("eye.wav", "sedentary.wav", "water.wav")
VOICE_STEMS = ("护眼.wav", "久坐.wav", "喝水.wav")
COMBO_PLANS = {
    "combo_eye_sedentary.wav": [("eye.wav", 0.64, 0.00), ("sedentary.wav", 0.68, 0.16)],
    "combo_eye_water.wav": [("eye.wav", 0.62, 0.00), ("water.wav", 0.66, 0.32)],
    "combo_sedentary_water.wav": [("sedentary.wav", 0.68, 0.00), ("water.wav", 0.62, 0.28)],
    "combo_all.wav": [("eye.wav", 0.56, 0.00), ("sedentary.wav", 0.60, 0.15), ("water.wav", 0.56, 0.50)],
}


def build_character(source: Image.Image) -> None:
    alpha = np.asarray(source)[:, :, 3]
    ys, xs = np.where(alpha > 8)
    pad = 12
    box = (
        max(0, int(xs.min()) - pad),
        max(0, int(ys.min()) - pad),
        min(source.width, int(xs.max()) + 1 + pad),
        min(source.height, int(ys.max()) + 1 + pad),
    )
    crop = source.crop(box)
    max_height = 900
    width = round(crop.width * max_height / crop.height)
    crop.resize((width, max_height), Image.Resampling.LANCZOS).save(
        ASSETS / "character.png", optimize=True
    )
    print(f"character.png <- {box} ({crop.width}x{crop.height}) -> {width}x{max_height}")


def build_icons(source: Image.Image) -> None:
    # Head/face crop with a readable soft-blue circular plate for taskbar and tray sizes.
    size = 512
    yy, xx = np.mgrid[0:size, 0:size]
    distance = np.sqrt((xx - size / 2 + 0.5) ** 2 + (yy - size / 2 + 0.5) ** 2)
    mix = (xx + yy) / (2 * size)
    background = np.zeros((size, size, 4), dtype=np.float32)
    background[..., 0] = 211 + (255 - 211) * mix
    background[..., 1] = 239 + (255 - 239) * mix
    background[..., 2] = 255
    background[..., 3] = np.clip((size * 0.48 - distance) / 2.0, 0, 1) * 255
    plate = Image.fromarray(background.astype(np.uint8), "RGBA")

    draw = ImageDraw.Draw(plate)
    draw.ellipse((10, 10, size - 11, size - 11), outline=(42, 66, 148, 255), width=12)
    draw.ellipse((25, 25, size - 26, size - 26), outline=(255, 255, 255, 190), width=5)

    face = source.crop((455, 340, 1025, 910)).resize((400, 400), Image.Resampling.LANCZOS)
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).ellipse((44, 30, size - 44, size - 30), fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(1.2))
    layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    layer.alpha_composite(face, (56, 46))
    layer_data = np.asarray(layer).copy()
    mask_alpha = np.asarray(mask, dtype=np.float32) / 255.0
    layer_data[:, :, 3] = (
        layer_data[:, :, 3].astype(np.float32) * mask_alpha
    ).astype(np.uint8)
    layer = Image.fromarray(layer_data, "RGBA")

    icon = Image.alpha_composite(plate, layer)
    icon.save(ASSETS / "app-icon.png", optimize=True)
    icon.save(
        ASSETS / "app.ico",
        format="ICO",
        bitmap_format="bmp",
        sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (24, 24), (16, 16)],
    )
    icon.save(
        ASSETS / "tray.ico",
        format="ICO",
        bitmap_format="bmp",
        sizes=[(64, 64), (48, 48), (32, 32), (24, 24), (16, 16)],
    )
    print("app-icon.png, app.ico, tray.ico written")


def load_wave(path: Path) -> np.ndarray:
    with wave.open(str(path), "rb") as stream:
        channels = stream.getnchannels()
        data = np.frombuffer(stream.readframes(stream.getnframes()), dtype=np.int16).astype(np.float64) / 32768.0
    if channels == 2:
        return data.reshape(-1, 2).copy()
    return np.column_stack([data, data])


def normalize_peak(stereo: np.ndarray, target_peak: float = 0.70) -> np.ndarray:
    peak = float(np.max(np.abs(stereo))) or 1.0
    return stereo * (target_peak / peak)


def save_wave(rng: np.random.Generator, name: str, stereo: np.ndarray) -> None:
    clipped = np.clip(stereo, -1, 1)
    dither = (rng.random(clipped.shape) - rng.random(clipped.shape)) / 32768.0
    data = np.int16(np.round((clipped + dither) * 32767))
    path = SOUNDS / name
    with wave.open(str(path), "wb") as stream:
        stream.setnchannels(2)
        stream.setsampwidth(2)
        stream.setframerate(SR)
        stream.writeframes(data.tobytes())
    print(f"{name}: {len(clipped) / SR:.2f}s, {path.stat().st_size} bytes")


def build_combinations(rng: np.random.Generator) -> None:
    """Layer only the sounds that correspond to the reminders that fired together."""
    stems = {name: load_wave(SOUNDS / name) for name in APPROVED_STEMS}
    for output_name, entries in COMBO_PLANS.items():
        length = max(len(stems[name]) + int(offset * SR) for name, _, offset in entries)
        mix = np.zeros((length, 2), dtype=np.float64)
        for name, gain, offset in entries:
            stem = stems[name] * gain
            position = int(offset * SR)
            mix[position:position + len(stem)] += stem
        fade = int(0.38 * SR)
        mix[-fade:] *= np.linspace(1, 0, fade)[:, None] ** 1.3
        save_wave(rng, output_name, normalize_peak(mix, 0.72))


def build_sounds() -> None:
    """Copy the approved stems unchanged, then rebuild the four combination mixes."""
    (SOUNDS / "combo.wav").unlink(missing_ok=True)
    sources = [(name, ROOT / "design" / name) for name in APPROVED_STEMS]
    sources += [(name, ROOT / "design" / "voices" / name) for name in VOICE_STEMS]
    for name, stem in sources:
        if not stem.exists():
            raise FileNotFoundError(f"Missing frozen reminder stem: {stem.relative_to(ROOT)}")
        shutil.copyfile(stem, SOUNDS / name)
        print(f"{name}: preserved approved stem ({stem.stat().st_size} source bytes)")

    rng = np.random.default_rng(SEED + 909)
    build_combinations(rng)


def main() -> None:
    ASSETS.mkdir(parents=True, exist_ok=True)
    SOUNDS.mkdir(parents=True, exist_ok=True)
    source = Image.open(SOURCE).convert("RGBA")
    build_character(source)
    build_icons(source)
    build_sounds()


if __name__ == "__main__":
    main()
