from __future__ import annotations

import io
import sys
from pathlib import Path
from typing import Sequence

import numpy as np
import pytest
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from app.config import Settings  # noqa: E402
from app.ocr import TextBox  # noqa: E402
from app.pipeline import Analyzer  # noqa: E402


class FixedDetector:
    """Returns preset probabilities by crop order, and records the crops it saw."""

    name = "fixed-test-detector"

    def __init__(self, probabilities: Sequence[float] = (0.1, 0.1, 0.1)) -> None:
        self.probabilities = list(probabilities)
        self.seen: list[Image.Image] = []

    def predict(self, crops):
        self.seen = list(crops)
        return [self.probabilities[min(i, len(self.probabilities) - 1)] for i in range(len(crops))]


class FixedReader:
    def __init__(self, boxes: Sequence[TextBox] = ()) -> None:
        self.boxes = list(boxes)

    def read(self, image):
        return list(self.boxes)


def card_image(width: int = 1000, height: int = 640, seed: int = 1) -> Image.Image:
    """A plain synthetic card: textured background, a 'photo' block and some text."""
    rng = np.random.default_rng(seed)
    base = rng.normal(200, 12, (height, width, 3)).clip(0, 255).astype(np.uint8)
    image = Image.fromarray(base)
    draw = ImageDraw.Draw(image)
    draw.rectangle((40, 120, 300, 460), fill=(150, 120, 100))
    for i, line in enumerate(("STUDENT CARD", "NAME: LAYLA HADDAD", "ID: 20231234", "FACULTY OF SCIENCE")):
        draw.text((360, 140 + i * 60), line, fill=(20, 20, 20))
    return image


def to_bytes(image: Image.Image, fmt: str = "JPEG", **kwargs) -> bytes:
    buffer = io.BytesIO()
    image.save(buffer, fmt, **kwargs)
    return buffer.getvalue()


@pytest.fixture
def settings() -> Settings:
    return Settings()


@pytest.fixture
def make_analyzer(settings):
    def build(probabilities=(0.1, 0.1, 0.1), boxes=(), ocr=True):
        return Analyzer(FixedDetector(probabilities), FixedReader(boxes) if ocr else None, settings)

    return build
