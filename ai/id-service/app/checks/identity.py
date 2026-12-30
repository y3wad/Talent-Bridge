"""Does the card show the applicant's name and university?

Names are compared token by token with fuzzy matching, after normalizing Latin accents and common Arabic letter
variants. A name typed in one script (for example English) cannot be compared with a card printed in another
(Arabic), so that case is reported as not checked rather than as a mismatch.
"""

from __future__ import annotations

import difflib
import re
import unicodedata
from typing import Iterable, Sequence

from ..ocr import TextBox
from . import Finding, hard, soft

_ARABIC = re.compile(r"[؀-ۿ]")
_LATIN = re.compile(r"[A-Za-z]")
_TOKEN = re.compile(r"[\w؀-ۿ]+", re.UNICODE)
_TASHKEEL = re.compile(r"[ً-ْٰـ]")
_ARABIC_FIXES = str.maketrans({"أ": "ا", "إ": "ا", "آ": "ا", "ٱ": "ا", "ة": "ه", "ى": "ي", "ؤ": "و", "ئ": "ي"})
_UNIVERSITY_STOPWORDS = {
    "university", "of", "the", "for", "and", "college", "institute", "academy", "school", "faculty",
    "جامعه", "جامعة", "كليه", "كلية", "معهد", "اكاديميه", "اكاديمية", "ال",
}
_MATCH_RATIO = 0.8
_MIN_CARD_TOKENS = 6
_MIN_CARD_CONFIDENCE = 0.5


def script_of(text: str) -> str | None:
    arabic = len(_ARABIC.findall(text))
    latin = len(_LATIN.findall(text))
    if arabic == 0 and latin == 0:
        return None
    return "arabic" if arabic > latin else "latin"


def normalize(text: str) -> str:
    text = _TASHKEEL.sub("", text).translate(_ARABIC_FIXES)
    text = unicodedata.normalize("NFKD", text)
    text = "".join(c for c in text if not unicodedata.combining(c))
    return text.casefold()


def tokens(text: str) -> list[str]:
    return [t for t in _TOKEN.findall(normalize(text)) if len(t) >= 2 and not t.isdigit()]


def _strip_article(token: str) -> str:
    return token[2:] if token.startswith("ال") and len(token) > 3 else token


def token_found(token: str, candidates: Iterable[str]) -> bool:
    token = _strip_article(token)
    return any(difflib.SequenceMatcher(None, token, _strip_article(c)).ratio() >= _MATCH_RATIO for c in candidates)


def match_fraction(wanted: Sequence[str], card_tokens: Sequence[str]) -> float:
    if not wanted:
        return 0.0
    return sum(token_found(t, card_tokens) for t in wanted) / len(wanted)


def check_name(full_name: str | None, boxes: Sequence[TextBox]) -> list[Finding]:
    if not full_name or not full_name.strip():
        return []
    name_script = script_of(full_name)
    same_script = [b for b in boxes if script_of(b.text) == name_script]
    if not same_script:
        if boxes:
            return [soft("The name was not checked: the card's text is in a different script from the typed name.")]
        return [soft("The name was not checked: no text could be read on the card.")]
    card_tokens = [t for b in same_script for t in tokens(b.text)]
    wanted = tokens(full_name)
    fraction = match_fraction(wanted, card_tokens)
    if fraction > 0:
        if fraction < 0.5:
            return [soft("Only part of the applicant's name was found on the card.")]
        return []
    confidence = sum(b.confidence for b in same_script) / len(same_script)
    if len(card_tokens) >= _MIN_CARD_TOKENS and confidence >= _MIN_CARD_CONFIDENCE:
        return [hard("The applicant's name does not appear on the card.")]
    return [soft("The applicant's name could not be found in the little text that was readable on the card.")]


def check_university(university_name: str | None, boxes: Sequence[TextBox]) -> list[Finding]:
    if not university_name or not university_name.strip() or not boxes:
        return []
    # A name may be in both languages ("الجامعة الأردنية - University of Jordan"): each word is compared when the card
    # has text in its script, and one that is found is enough.
    card_tokens = [t for b in boxes for t in tokens(b.text)]
    readable = {script_of(t) for t in card_tokens}
    wanted = [t for t in tokens(university_name)
              if _strip_article(t) not in _UNIVERSITY_STOPWORDS and script_of(t) in readable]
    if not wanted:
        return []
    if match_fraction(wanted, card_tokens) == 0:
        return [soft("The university's name was not found on the card.")]
    return []
