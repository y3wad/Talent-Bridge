"""Deterministic checks that run next to the detector.

Each check returns findings. A hard finding marks the image suspicious on its own; a soft finding is only shown to
the Admin as context. The service never rejects anything: an Admin always decides.
"""

from __future__ import annotations

from dataclasses import dataclass


@dataclass(frozen=True)
class Finding:
    text: str
    hard: bool = False


def hard(text: str) -> Finding:
    return Finding(text, True)


def soft(text: str) -> Finding:
    return Finding(text, False)
