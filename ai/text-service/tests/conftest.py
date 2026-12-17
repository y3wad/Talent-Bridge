from __future__ import annotations

import hashlib
import re
import sys
import uuid
from pathlib import Path

import numpy as np
import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from app.config import Settings  # noqa: E402
from app.schemas import ChallengeText  # noqa: E402
from app.store import VectorStore  # noqa: E402
from app.tasks import TextAi  # noqa: E402

_WORD = re.compile(r"[a-z]+")


class BagOfWordsEmbedder:
    """Deterministic stand-in for e5: hashed bag of words, normalized. Shared words mean similar vectors."""

    name = "bag-of-words-test-embedder"

    def embed(self, texts, kind):
        rows = []
        for text in texts:
            vector = np.zeros(256, dtype=np.float32)
            for word in _WORD.findall(text.lower()):
                vector[int(hashlib.md5(word.encode()).hexdigest(), 16) % 256] += 1.0
            norm = np.linalg.norm(vector)
            rows.append(vector / norm if norm else vector)
        return np.stack(rows) if rows else np.zeros((0, 256), dtype=np.float32)


def challenge(title="Inventory web app", description=None, deliverables=None, skills=None, **kwargs) -> ChallengeText:
    return ChallengeText(
        challengeId=kwargs.pop("challengeId", uuid.uuid4()),
        title=title,
        description=description
        or "Build a web app for inventory tracking with a database, user accounts, stock alerts and reports for the store team.",
        deliverables=deliverables if deliverables is not None else ["Web app source code with a database", "Inventory reports"],
        skills=skills if skills is not None else ["Web development", "Databases"],
        **kwargs,
    )


@pytest.fixture
def settings():
    # The bag-of-words stand-in gives lower similarities than e5, so the tests use their own thresholds.
    return Settings(database=Path(":memory:"), unclear_below=0.2, duplicate_at=0.95, vague_below=0.1, deliverables_below=0.1)


@pytest.fixture
def ai(settings):
    return TextAi(BagOfWordsEmbedder(), VectorStore(":memory:"), settings)
