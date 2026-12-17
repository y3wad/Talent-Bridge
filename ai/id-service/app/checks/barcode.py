"""Barcodes, QR codes and PDF417 on the card, decoded with zxing-cpp and compared with what is printed.

- A number in a barcode should also be printed on the card (usually the student number). When the card shows
  numbers of the same length but none of them is the barcode's, the number may have been edited: hard finding.
- A barcode that holds a name is compared with the applicant's name.
- A QR code holding a web address is reported so the Admin can open it (many universities link to a verification page).
"""

from __future__ import annotations

import re
from dataclasses import dataclass
from typing import Sequence
from urllib.parse import urlparse

import numpy as np
from PIL import Image

from ..ocr import TextBox
from . import Finding, hard, soft
from .identity import match_fraction, script_of, tokens

_DIGITS = re.compile(r"\d+")
_CONFIDENT = 0.6


@dataclass(frozen=True)
class Barcode:
    format: str
    text: str


def read_barcodes(image: Image.Image) -> list[Barcode]:
    import zxingcpp

    results = zxingcpp.read_barcodes(np.asarray(image.convert("RGB")))
    return [Barcode(str(r.format).split(".")[-1], r.text) for r in results if r.text]


def _printed_numbers(boxes: Sequence[TextBox]) -> list[tuple[str, float]]:
    found = []
    for box in boxes:
        for digits in _DIGITS.findall(box.text.replace(" ", "")):
            found.append((digits, box.confidence))
    return found


def check_barcodes(barcodes: Sequence[Barcode], boxes: Sequence[TextBox], full_name: str | None) -> list[Finding]:
    findings: list[Finding] = []
    printed = _printed_numbers(boxes)
    for code in barcodes:
        payload = code.text.strip()
        if payload.lower().startswith(("http://", "https://")):
            host = urlparse(payload).hostname or payload
            findings.append(soft(f"A {code.format} code links to {host}; the Admin can open it to confirm the card."))
            continue
        if payload.isdigit() and 4 <= len(payload) <= 20:
            if any(payload in digits or (len(digits) >= 4 and digits in payload) for digits, _ in printed):
                continue
            same_length = [(d, c) for d, c in printed if len(d) == len(payload)]
            if any(c >= _CONFIDENT for _, c in same_length):
                findings.append(hard(f"The {code.format} number does not match the number printed on the card."))
            continue
        if full_name and script_of(payload) == script_of(full_name) and len(tokens(payload)) >= 2:
            if match_fraction(tokens(full_name), tokens(payload)) == 0:
                findings.append(hard(f"The name in the {code.format} code does not match the applicant."))
    return findings
