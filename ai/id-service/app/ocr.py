"""Text reading with EasyOCR (Apache-2.0), English and Arabic.

OCR runs on a reduced copy of the image so one card takes a few seconds on a CPU; boxes are scaled back to the
original image's pixels.

In Docker the models are already there (D111). Outside it EasyOCR downloads them on the first start, with no network
timeout, so one stalled connection would hang the startup for good. Loading runs under a socket timeout instead: a
stalled download fails and the service exits (D78).

EasyOCR's compressed ("quantized") model is several times faster, but it needs a processor with AVX2. On an older one
the first image ends the whole process with an illegal instruction, so the full model is loaded there (D99).
"""

from __future__ import annotations

import logging
import socket
import threading
from collections.abc import Iterator
from contextlib import contextmanager
from dataclasses import dataclass
from typing import Protocol

import numpy as np
from PIL import Image

logger = logging.getLogger("id-service")


@dataclass(frozen=True)
class TextBox:
    left: int
    top: int
    right: int
    bottom: int
    text: str
    confidence: float

    @property
    def area(self) -> int:
        return max(0, self.right - self.left) * max(0, self.bottom - self.top)

    @property
    def center(self) -> tuple[float, float]:
        return ((self.left + self.right) / 2, (self.top + self.bottom) / 2)


class TextReader(Protocol):
    def read(self, image: Image.Image) -> list[TextBox]:
        """Text boxes in the coordinates of the given image."""


MODEL_DOWNLOAD_TIMEOUT_SECONDS = 60.0


@contextmanager
def socket_timeout(seconds: float) -> Iterator[None]:
    """A default timeout for new sockets while the block runs; the previous default comes back afterwards."""
    previous = socket.getdefaulttimeout()
    socket.setdefaulttimeout(seconds)
    try:
        yield
    finally:
        socket.setdefaulttimeout(previous)


def can_use_compressed_model() -> bool:
    import torch

    return torch.backends.cpu.get_cpu_capability() in {"AVX2", "AVX512"}


class EasyOcrReader:
    def __init__(self, max_side: int = 1024, languages: tuple[str, ...] = ("en", "ar")) -> None:
        import easyocr

        compressed = can_use_compressed_model()
        if not compressed:
            logger.warning("This processor has no AVX2: reading a card's text takes minutes. ID_AI_OCR=false turns it off.")
        # Runs at startup, before the server accepts requests, so the process-wide default touches nothing else.
        with socket_timeout(MODEL_DOWNLOAD_TIMEOUT_SECONDS):
            self._reader = easyocr.Reader(list(languages), gpu=False, verbose=False, quantize=compressed)
        self._max_side = max_side
        self._lock = threading.Lock()  # EasyOCR is not documented as thread-safe.

    def read(self, image: Image.Image) -> list[TextBox]:
        rgb = image.convert("RGB")
        scale = min(1.0, self._max_side / max(rgb.size))
        if scale < 1.0:
            rgb = rgb.resize((round(rgb.width * scale), round(rgb.height * scale)), Image.Resampling.LANCZOS)
        with self._lock:
            results = self._reader.readtext(np.asarray(rgb))
        boxes = []
        for points, text, confidence in results:
            xs = [p[0] / scale for p in points]
            ys = [p[1] / scale for p in points]
            boxes.append(TextBox(int(min(xs)), int(min(ys)), int(max(xs)), int(max(ys)), str(text), float(confidence)))
        return boxes
