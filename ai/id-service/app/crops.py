"""The three 384x384 crops the detector scores (multi-crop ensemble).

1. The face or portrait at native resolution: catches generated portraits and face swaps without losing pixel detail.
2. The densest text area (name, birth date, document number) at 1:1 pixel scale: keeps font edges and background
   guilloche patterns intact.
3. The whole card resized to 384x384: global lighting and layout coherence.

Native crops are only possible when the image is at least 384 pixels on each side; a smaller image is enlarged first
and a reason says so.
"""

from __future__ import annotations

import threading
from dataclasses import dataclass
from pathlib import Path
from typing import Sequence

import cv2
import numpy as np
from PIL import Image

from .detector import INPUT_SIZE
from .ocr import TextBox

Box = tuple[int, int, int, int]  # left, top, right, bottom


@dataclass(frozen=True)
class Crop:
    name: str  # "face", "text" or "full card"
    image: Image.Image
    box: Box | None  # where it came from, in the working image


@dataclass(frozen=True)
class CropSet:
    crops: list[Crop]
    notes: list[str]
    scale: float  # working image size / original size


def _window(width: int, height: int, cx: float, cy: float, size: int = INPUT_SIZE) -> Box:
    left = int(round(cx - size / 2))
    top = int(round(cy - size / 2))
    left = min(max(left, 0), width - size)
    top = min(max(top, 0), height - size)
    return (left, top, left + size, top + size)


def _overlap(a: Box, b: Box) -> int:
    width = min(a[2], b[2]) - max(a[0], b[0])
    height = min(a[3], b[3]) - max(a[1], b[1])
    return max(0, width) * max(0, height)


_FACE_MODEL = Path(__file__).resolve().parent / "models" / "face_detection_yunet_2023mar.onnx"
_FACE_DETECTOR: "cv2.FaceDetectorYN | None" = None
_FACE_LOCK = threading.Lock()
# YuNet runs on a copy whose longest side is at most this, which is plenty for the portrait on an ID card.
_FACE_MAX_SIDE = 1024
_FACE_MIN_SCORE = 0.7


def find_face(image: Image.Image) -> Box | None:
    """Largest face, found with OpenCV's YuNet detector (bundled ONNX model) on a reduced copy."""
    global _FACE_DETECTOR
    bgr = cv2.cvtColor(np.asarray(image.convert("RGB")), cv2.COLOR_RGB2BGR)
    scale = min(1.0, _FACE_MAX_SIDE / max(bgr.shape[:2]))
    small = cv2.resize(bgr, None, fx=scale, fy=scale, interpolation=cv2.INTER_AREA) if scale < 1 else bgr
    height, width = small.shape[:2]
    with _FACE_LOCK:  # one detector instance; its input size changes per image
        if _FACE_DETECTOR is None:
            _FACE_DETECTOR = cv2.FaceDetectorYN.create(str(_FACE_MODEL), "", (width, height), _FACE_MIN_SCORE, 0.3, 50)
        _FACE_DETECTOR.setInputSize((width, height))
        _, faces = _FACE_DETECTOR.detect(small)
    if faces is None or len(faces) == 0:
        return None
    x, y, w, h = max((f[:4] for f in faces), key=lambda f: f[2] * f[3])
    left, top = max(0.0, x), max(0.0, y)
    right, bottom = min(float(width), x + w), min(float(height), y + h)
    return (int(left / scale), int(top / scale), int(right / scale), int(bottom / scale))


def text_window(width: int, height: int, boxes: Sequence[TextBox], avoid: Box | None) -> Box:
    """The 384x384 window covering the most text, preferring windows away from the face crop."""
    best: tuple[float, Box] | None = None
    for box in boxes:
        cx, cy = box.center
        window = _window(width, height, cx, cy)
        covered = sum(_overlap(window, (b.left, b.top, b.right, b.bottom)) * max(b.confidence, 0.1) for b in boxes)
        if avoid is not None:
            covered -= 0.5 * _overlap(window, avoid)
        if best is None or covered > best[0]:
            best = (covered, window)
    if best is None:
        return _window(width, height, width / 2, height / 2)
    return best[1]


def make_crops(image: Image.Image, text_boxes: Sequence[TextBox]) -> CropSet:
    notes: list[str] = []
    work = image.convert("RGB")
    scale = 1.0
    if min(work.size) < INPUT_SIZE:
        scale = INPUT_SIZE / min(work.size)
        work = work.resize((round(work.width * scale), round(work.height * scale)), Image.Resampling.BICUBIC)
        notes.append("The image is small (under 384 pixels on a side), so fine detail could not be checked.")
    boxes = [
        TextBox(int(b.left * scale), int(b.top * scale), int(b.right * scale), int(b.bottom * scale), b.text, b.confidence)
        for b in text_boxes
    ]

    crops: list[Crop] = []
    face_window: Box | None = None
    face = find_face(work)
    if face is not None:
        face_window = _window(work.width, work.height, (face[0] + face[2]) / 2, (face[1] + face[3]) / 2)
        crops.append(Crop("face", work.crop(face_window), face_window))
    else:
        notes.append("No face was found on the card, so the portrait was not checked on its own.")

    window = text_window(work.width, work.height, boxes, face_window)
    crops.append(Crop("text", work.crop(window), window))
    crops.append(Crop("full card", work.resize((INPUT_SIZE, INPUT_SIZE), Image.Resampling.BICUBIC), None))
    return CropSet(crops, notes, scale)
