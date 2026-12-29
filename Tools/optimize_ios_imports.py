#!/usr/bin/env python3
"""Patch Unity .meta import settings for smaller iOS player. No Unity required."""
from __future__ import annotations

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "Assets"

AUDIO_VOICE = """AudioImporter:
  externalObjects: {}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 1
    sampleRateSetting: 2
    sampleRateOverride: 22050
    compressionFormat: 1
    quality: 0.6
    conversionMode: 0
    preloadAudioData: 0
  platformSettingOverrides: {}
  forceToMono: 1
  normalize: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

IOS_VIDEO_TARGET = """  targetSettings:
    iOS:
      enableTranscoding: 1
      codec: 1
      resizeFormat: 10
      aspectRatio: 0
      customWidth: 1280
      customHeight: 720
      bitrateMode: 1
      spatialQuality: 1
"""

PITCH_KEEP = ("Pitch_Match", "Pitch_Dis")


def keep_pitch(path: Path) -> bool:
    s = str(path).replace("\\", "/")
    return any(p in s for p in PITCH_KEEP)


def patch_audio(path: Path) -> bool:
    if keep_pitch(path):
        return False
    text = path.read_text(encoding="utf-8")
    orig = text
    if "DefaultImporter:" in text and path.name.lower().endswith((".ogg.meta", ".wav.meta", ".mp3.meta")):
        m = re.search(r"^guid: .+$", text, re.M)
        guid_line = m.group(0) if m else ""
        text = f"fileFormatVersion: 2\n{guid_line}\n{AUDIO_VOICE}"
    elif "AudioImporter:" in text:
        text = re.sub(r"(loadType:) \d+", r"\1 1", text)
        text = re.sub(r"(sampleRateSetting:) \d+", r"\1 2", text)
        text = re.sub(r"(sampleRateOverride:) \d+", r"\1 22050", text)
        text = re.sub(r"(compressionFormat:) \d+", r"\1 1", text)
        text = re.sub(r"(quality:) [\d.]+", r"\1 0.6", text)
        text = re.sub(r"(forceToMono:) \d+", r"\1 1", text)
    else:
        return False
    if text != orig:
        path.write_text(text, encoding="utf-8", newline="\n")
        return True
    return False


def patch_video(path: Path) -> bool:
    text = path.read_text(encoding="utf-8")
    if "VideoClipImporter:" not in text:
        return False
    orig = text
    text = text.replace("  targetSettings: {}\n", IOS_VIDEO_TARGET)
    if text != orig:
        path.write_text(text, encoding="utf-8", newline="\n")
        return True
    return False


def patch_texture(path: Path) -> bool:
    text = path.read_text(encoding="utf-8")
    if "TextureImporter:" not in text:
        return False
    orig = text
    was_uncompressed = "textureCompression: 0" in text
    text = text.replace("textureCompression: 0", "textureCompression: 1")
    if was_uncompressed:
        text = text.replace("maxTextureSize: 2048", "maxTextureSize: 1024")
    if text != orig:
        path.write_text(text, encoding="utf-8", newline="\n")
        return True
    return False


def patch_font(path: Path) -> bool:
    # Unity UI Text still ships source OTF/TTF. Do not strip includeFontData.
    return False


def main() -> None:
    audio = video = tex = font = 0
    for meta in ROOT.rglob("*.meta"):
        name = meta.name.lower()
        if name.endswith((".wav.meta", ".ogg.meta", ".mp3.meta")):
            audio += int(patch_audio(meta))
        elif name.endswith(".mp4.meta"):
            video += int(patch_video(meta))
        elif name.endswith((".png.meta", ".jpg.meta", ".jpeg.meta", ".tga.meta", ".gif.meta")):
            tex += int(patch_texture(meta))
        elif name.endswith((".ttf.meta", ".otf.meta", ".ttc.meta")):
            font += int(patch_font(meta))
    print(f"patched audio={audio} video={video} tex={tex} font={font}")


if __name__ == "__main__":
    main()
