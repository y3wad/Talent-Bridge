"""multilingual-e5-base embeddings (768 numbers per text, L2-normalized, so cosine similarity is a dot product).

E5 expects a prefix: "query: " for what is searched with (a student's profile, a challenge being classified) and
"passage: " for what is searched in (stored challenges, category descriptions).
"""

from __future__ import annotations

import threading
from typing import Protocol, Sequence

import numpy as np


class Embedder(Protocol):
    name: str

    def embed(self, texts: Sequence[str], kind: str) -> np.ndarray:
        """One normalized float32 row per text; kind is "query" or "passage"."""


class E5Embedder:
    def __init__(self, model_name: str, device: str = "cpu", revision: str | None = None) -> None:
        from sentence_transformers import SentenceTransformer

        self.name = model_name
        self._model = SentenceTransformer(model_name, device=device, revision=revision)
        self._lock = threading.Lock()

    def embed(self, texts: Sequence[str], kind: str) -> np.ndarray:
        if kind not in ("query", "passage"):
            raise ValueError("kind must be 'query' or 'passage'")
        if not texts:
            return np.zeros((0, 768), dtype=np.float32)
        with self._lock:
            vectors = self._model.encode(
                [f"{kind}: {t}" for t in texts], normalize_embeddings=True, batch_size=32, show_progress_bar=False
            )
        return np.asarray(vectors, dtype=np.float32)
