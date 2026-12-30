"""Settings, read from environment variables. Thresholds were set on a small calibration set; re-check them with real challenges."""

from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path


MODEL_NAME = "intfloat/multilingual-e5-base"
# The fixed version of that model. ai/models/models.json lists its files, and both change together (D111).
MODEL_REVISION = "d128750597153bb5987e10b1c3493a34e5a4502a"


def _float(name: str, default: float) -> float:
    value = os.environ.get(name)
    return float(value) if value else default


@dataclass(frozen=True)
class Settings:
    model_name: str = MODEL_NAME
    model_revision: str | None = MODEL_REVISION
    device: str = "cpu"
    database: Path = Path(__file__).resolve().parents[1] / "data" / "vectors.db"
    # Classification (calibrated 17 Dec 2026 on English and Arabic challenges; see README). E5 similarities sit in a
    # narrow band (about 0.78-0.86), so a category counts by how far it stands above the other categories (z-score).
    # Unclear: the best category is not clearly above the rest, so the poster chooses.
    unclear_z: float = 2.0
    # A runner-up category is kept when it also stands out this much.
    related_z: float = 1.8
    max_categories: int = 3
    # Weight of the "work" text (title, deliverables, skills) against the full text: it pulls a software project for
    # a clinic towards the work it needs rather than the field it serves.
    work_weight: float = 0.4
    # With fewer than 5 categories a z-score means nothing: the best raw similarity must reach this instead.
    unclear_below: float = 0.80
    # Quality: another challenge at least this similar is a copy (near copies score about 0.99, related ones up to 0.92).
    duplicate_at: float = 0.95
    # Quality: description far from its title reads as vague or off-topic (good challenges score 0.85 and up).
    vague_below: float = 0.83
    # Quality: deliverables far from the description. Good challenges go as low as 0.77, so only extreme cases warn.
    deliverables_below: float = 0.75
    # Recommendation: bonus when the challenge's categories include the student's major or past categories.
    major_bonus: float = 0.15
    category_bonus: float = 0.05

    @staticmethod
    def from_env() -> "Settings":
        database = os.environ.get("TEXT_AI_DB")
        model_name = os.environ.get("TEXT_AI_MODEL") or MODEL_NAME
        return Settings(
            model_name=model_name,
            # Another model has its own versions: its latest is used unless one is named.
            model_revision=os.environ.get("TEXT_AI_MODEL_REVISION") or (MODEL_REVISION if model_name == MODEL_NAME else None),
            device=os.environ.get("TEXT_AI_DEVICE", "cpu"),
            database=Path(database) if database else Settings.database,
            unclear_z=_float("TEXT_AI_UNCLEAR_Z", 2.0),
            related_z=_float("TEXT_AI_RELATED_Z", 1.8),
            max_categories=int(_float("TEXT_AI_MAX_CATEGORIES", 3)),
            work_weight=_float("TEXT_AI_WORK_WEIGHT", 0.4),
            unclear_below=_float("TEXT_AI_UNCLEAR_BELOW", 0.80),
            duplicate_at=_float("TEXT_AI_DUPLICATE_AT", 0.95),
            vague_below=_float("TEXT_AI_VAGUE_BELOW", 0.83),
            deliverables_below=_float("TEXT_AI_DELIVERABLES_BELOW", 0.75),
            major_bonus=_float("TEXT_AI_MAJOR_BONUS", 0.15),
            category_bonus=_float("TEXT_AI_CATEGORY_BONUS", 0.05),
        )
