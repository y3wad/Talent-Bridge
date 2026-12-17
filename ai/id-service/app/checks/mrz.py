"""Machine readable zone (ICAO 9303) check digits.

Most student cards have no MRZ, so this usually finds nothing. When OCR reads MRZ lines, every check digit is
recomputed. A wrong digit is a hard finding only when OCR was confident about the lines; otherwise it is soft,
because a misread character also breaks the arithmetic.
"""

from __future__ import annotations

import re
from typing import Sequence

from ..ocr import TextBox
from . import Finding, hard, soft

_WEIGHTS = (7, 3, 1)
_VALID = re.compile(r"^[A-Z0-9<]+$")
_CONFIDENT = 0.85
# Letters OCR often reads in place of digits; applied only to fields that must be numeric.
_DIGIT_FIXES = str.maketrans({"O": "0", "Q": "0", "D": "0", "I": "1", "L": "1", "Z": "2", "S": "5", "B": "8", "G": "6"})


def char_value(char: str) -> int:
    if char.isdigit():
        return int(char)
    if "A" <= char <= "Z":
        return ord(char) - ord("A") + 10
    if char == "<":
        return 0
    raise ValueError(f"Not an MRZ character: {char!r}")


def check_digit(field: str) -> int:
    return sum(char_value(c) * _WEIGHTS[i % 3] for i, c in enumerate(field)) % 10


def _digit_ok(field: str, digit: str) -> bool:
    if digit == "<":
        return set(field) <= {"<"}
    return digit.isdigit() and check_digit(field) == int(digit)


def normalize_line(text: str) -> str:
    return text.upper().replace(" ", "").replace("«", "<<").replace("‹", "<")


def _numeric(text: str) -> str:
    return text.translate(_DIGIT_FIXES)


def _verify_td3(line2: str) -> list[str]:
    """Passport format: two lines of 44 characters; the digits are on the second line."""
    l2 = line2[:9] + _numeric(line2[9:10]) + line2[10:13] + _numeric(line2[13:28]) + line2[28:42] + _numeric(line2[42:44])
    failures = []
    if not _digit_ok(l2[0:9], l2[9]):
        failures.append("document number")
    if not _digit_ok(l2[13:19], l2[19]):
        failures.append("birth date")
    if not _digit_ok(l2[21:27], l2[27]):
        failures.append("expiry date")
    if not _digit_ok(l2[28:42], l2[42]):
        failures.append("personal number")
    composite = l2[0:10] + l2[13:20] + l2[21:43]
    if not _digit_ok(composite, l2[43]):
        failures.append("overall")
    return failures


def _verify_td2(line2: str) -> list[str]:
    """Two lines of 36 characters."""
    l2 = line2[:9] + _numeric(line2[9:10]) + line2[10:13] + _numeric(line2[13:28]) + line2[28:35] + _numeric(line2[35:36])
    failures = []
    if not _digit_ok(l2[0:9], l2[9]):
        failures.append("document number")
    if not _digit_ok(l2[13:19], l2[19]):
        failures.append("birth date")
    if not _digit_ok(l2[21:27], l2[27]):
        failures.append("expiry date")
    if not _digit_ok(l2[0:10] + l2[13:20] + l2[21:35], l2[35]):
        failures.append("overall")
    return failures


def _verify_td1(line1: str, line2: str) -> list[str]:
    """ID card format: three lines of 30 characters; digits on the first two."""
    l1 = line1[:14] + _numeric(line1[14:15]) + line1[15:]
    l2 = _numeric(line2[0:7]) + line2[7:8] + _numeric(line2[8:15]) + line2[15:29] + _numeric(line2[29:30])
    failures = []
    if not _digit_ok(l1[5:14], l1[14]):
        failures.append("document number")
    if not _digit_ok(l2[0:6], l2[6]):
        failures.append("birth date")
    if not _digit_ok(l2[8:14], l2[14]):
        failures.append("expiry date")
    if not _digit_ok(l1[5:30] + l2[0:7] + l2[8:15] + l2[18:29], l2[29]):
        failures.append("overall")
    return failures


def find_mrz(boxes: Sequence[TextBox]) -> tuple[str, list[str], float] | None:
    """(format, lines, lowest confidence) of the first MRZ found, reading boxes top to bottom."""
    ordered = sorted(boxes, key=lambda b: (b.top, b.left))
    lines = [(normalize_line(b.text), b.confidence) for b in ordered]
    lines = [(text, conf) for text, conf in lines if "<" in text and _VALID.match(text)]
    for length, count, name in ((44, 2, "TD3"), (36, 2, "TD2"), (30, 3, "TD1")):
        matching = [(t, c) for t, c in lines if len(t) == length]
        if len(matching) >= count:
            chosen = matching[:count]
            return name, [t for t, _ in chosen], min(c for _, c in chosen)
    return None


def check_mrz(boxes: Sequence[TextBox]) -> list[Finding]:
    found = find_mrz(boxes)
    if found is None:
        return []
    name, lines, confidence = found
    if name == "TD3":
        failures = _verify_td3(lines[1])
    elif name == "TD2":
        failures = _verify_td2(lines[1])
    else:
        failures = _verify_td1(lines[0], lines[1])
    if not failures:
        return []
    message = f"MRZ check digits do not match ({', '.join(failures)})."
    if confidence >= _CONFIDENT:
        return [hard(message)]
    return [soft(message + " The MRZ was hard to read, so this may be a reading error.")]
