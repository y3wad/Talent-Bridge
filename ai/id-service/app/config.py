"""Settings, read from environment variables so the service runs the same locally and when hosted."""

from __future__ import annotations

import os
from dataclasses import dataclass


def _float(name: str, default: float) -> float:
    value = os.environ.get(name)
    return float(value) if value else default


def _int(name: str, default: int) -> int:
    value = os.environ.get(name)
    return int(value) if value else default


def _bool(name: str, default: bool) -> bool:
    value = os.environ.get(name)
    return default if value is None else value.strip().lower() in {"1", "true", "yes", "on"}


@dataclass(frozen=True)
class Settings:
    # A crop whose fake probability reaches this marks the image suspicious. Not calibrated on real ID cards yet.
    threshold: float = 0.5
    device: str = "cpu"
    # Pinned model revision; empty means the latest on the Hugging Face hub.
    model_revision: str | None = None
    ocr_enabled: bool = True
    # OCR runs on a copy whose longest side is at most this, to keep CPU time per image to a few seconds.
    ocr_max_side: int = 1024
    # Largest upload the service accepts. The backend already refuses images over 5 MB.
    max_image_bytes: int = 25 * 1024 * 1024
    # Screen replay heuristics (uncalibrated; see README).
    moire_soft_ratio: float = 12.0
    moire_strong_ratio: float = 20.0
    glare_min_fraction: float = 0.004

    @staticmethod
    def from_env() -> "Settings":
        return Settings(
            threshold=_float("ID_AI_THRESHOLD", 0.5),
            device=os.environ.get("ID_AI_DEVICE", "cpu"),
            model_revision=os.environ.get("ID_AI_MODEL_REVISION") or None,
            ocr_enabled=_bool("ID_AI_OCR", True),
            ocr_max_side=_int("ID_AI_OCR_MAX_SIDE", 1024),
            max_image_bytes=_int("ID_AI_MAX_IMAGE_BYTES", 25 * 1024 * 1024),
            moire_soft_ratio=_float("ID_AI_MOIRE_SOFT", 12.0),
            moire_strong_ratio=_float("ID_AI_MOIRE_STRONG", 20.0),
            glare_min_fraction=_float("ID_AI_GLARE_MIN", 0.004),
        )
