"""Runs every check on one ID image and combines the results (decision D59).

- score: the highest fake probability among the three crops.
- suspicious: the score reaches the threshold, or any hard finding fired.
- reasons: what the Admin reads; hard findings first, then the crops over the threshold, then context.
"""

from __future__ import annotations

import io
import logging
from dataclasses import dataclass, field

from PIL import Image, ImageOps, UnidentifiedImageError

from .checks import Finding
from .checks.barcode import check_barcodes, read_barcodes
from .checks.identity import check_name, check_university
from .checks.metadata import check_metadata
from .checks.mrz import check_mrz
from .checks.screen import check_screen
from .config import Settings
from .crops import make_crops
from .detector import FakeDetector
from .ocr import TextBox, TextReader

logger = logging.getLogger(__name__)

_MIME = {"JPEG": "image/jpeg", "PNG": "image/png", "WEBP": "image/webp"}


class UnreadableImage(ValueError):
    pass


@dataclass
class Result:
    suspicious: bool
    score: float
    reasons: list[str] = field(default_factory=list)
    crop_scores: dict[str, float] = field(default_factory=dict)


@dataclass
class Analyzer:
    detector: FakeDetector
    reader: TextReader | None
    settings: Settings

    def analyze(self, data: bytes, full_name: str | None = None, university_name: str | None = None) -> Result:
        try:
            original = Image.open(io.BytesIO(data))
            original.load()
        except (UnidentifiedImageError, OSError) as exc:
            raise UnreadableImage("The file is not a readable image.") from exc
        image_format = original.format
        mime_type = _MIME.get(image_format or "", "application/octet-stream")

        findings: list[Finding] = list(check_metadata(data, original, image_format, mime_type))
        # Phone photos are often stored sideways with an orientation tag; turn them upright before looking.
        image = ImageOps.exif_transpose(original).convert("RGB")

        boxes: list[TextBox] = []
        if self.reader is not None:
            try:
                boxes = self.reader.read(image)
            except Exception:  # OCR problems must not stop the other checks
                logger.exception("OCR failed.")
                findings.append(Finding("The card's text could not be read."))

        crop_set = make_crops(image, boxes)
        probabilities = self.detector.predict([c.image for c in crop_set.crops])
        crop_scores = {c.name: round(p, 4) for c, p in zip(crop_set.crops, probabilities)}
        score = max(probabilities) if probabilities else 0.0

        try:
            barcodes = read_barcodes(image)
        except Exception:
            logger.exception("Barcode reading failed.")
            barcodes = []
        findings += check_mrz(boxes)
        findings += check_barcodes(barcodes, boxes, full_name)
        findings += check_name(full_name, boxes) if self.reader is not None else []
        findings += check_university(university_name, boxes)
        findings += check_screen(
            image, self.settings.moire_soft_ratio, self.settings.moire_strong_ratio, self.settings.glare_min_fraction
        )

        over = [
            f"The {name} looks AI-generated or edited (detector score {p:.2f})."
            for name, p in crop_scores.items()
            if p >= self.settings.threshold
        ]
        hard_findings = [f.text for f in findings if f.hard]
        context = [f.text for f in findings if not f.hard] + crop_set.notes
        suspicious = score >= self.settings.threshold or bool(hard_findings)
        return Result(suspicious, round(score, 4), hard_findings + over + context, crop_scores)
