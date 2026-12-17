"""Photos of a screen (screen replays): moire patterns and glare.

A screen photographed by a camera shows moire: a strong periodic pattern, which appears as sharp isolated peaks in
the image's frequency spectrum. Glare shows as bright, colourless blobs. ID cards have fine printed patterns
(guilloche) and laminated cards reflect flash, so moire alone is only context and glare alone is not reported; a strong moire
peak together with glare is a hard finding. The thresholds are uncalibrated starting values (see README).
"""

from __future__ import annotations

import cv2
import numpy as np
from PIL import Image

from . import Finding, hard, soft


def moire_ratio(image: Image.Image, size: int = 512) -> float:
    """Highest spectral peak in the mid and high frequencies, relative to its smoothed surroundings."""
    gray = np.asarray(image.convert("L"), dtype=np.float32)
    gray = cv2.resize(gray, (size, size), interpolation=cv2.INTER_AREA)
    gray -= gray.mean()
    window = np.outer(np.hanning(size), np.hanning(size)).astype(np.float32)
    spectrum = np.abs(np.fft.fftshift(np.fft.fft2(gray * window)))
    log = np.log1p(spectrum).astype(np.float32)
    background = cv2.blur(log, (15, 15))
    yy, xx = np.mgrid[0:size, 0:size]
    radius = np.hypot(yy - size / 2, xx - size / 2)
    band = (radius > size * 0.08) & (radius < size * 0.48)
    # Ignore the centre cross: edges and borders put energy on the axes.
    band &= (np.abs(yy - size / 2) > 2) & (np.abs(xx - size / 2) > 2)
    peaks = np.expm1(log[band]) / np.maximum(np.expm1(background[band]), 1e-6)
    return float(peaks.max()) if peaks.size else 0.0


def glare_fraction(image: Image.Image, size: int = 768) -> float:
    """Share of the image covered by the largest bright, colourless blob."""
    rgb = np.asarray(image.convert("RGB"))
    scale = min(1.0, size / max(rgb.shape[:2]))
    if scale < 1:
        rgb = cv2.resize(rgb, None, fx=scale, fy=scale, interpolation=cv2.INTER_AREA)
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV)
    mask = ((hsv[..., 2] >= 245) & (hsv[..., 1] <= 30)).astype(np.uint8)
    mask = cv2.morphologyEx(mask, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    count, _, stats, _ = cv2.connectedComponentsWithStats(mask, connectivity=8)
    if count <= 1:
        return 0.0
    largest = stats[1:, cv2.CC_STAT_AREA].max()
    return float(largest) / float(mask.size)


def check_screen(image: Image.Image, soft_ratio: float, strong_ratio: float, glare_min: float) -> list[Finding]:
    ratio = moire_ratio(image)
    glare = glare_fraction(image) >= glare_min
    if ratio >= strong_ratio and glare:
        return [hard("The image looks like a photo of a screen (moire pattern and screen glare).")]
    # Glare alone is not reported: white card areas, paper and flash on a laminated card all look like it.
    if ratio >= soft_ratio and glare:
        return [soft("A periodic pattern like the moire of a photographed screen was found, with a bright glare spot.")]
    if ratio >= soft_ratio:
        return [soft("A periodic pattern like the moire of a photographed screen was found.")]
    return []
