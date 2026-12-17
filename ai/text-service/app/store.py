"""Challenge vectors kept by the service (D38, D58), in a SQLite file.

Each challenge keeps its "passage" vector (for recommendations and duplicate checks) and the categories it was
classified into. The backend re-sends any open challenge the service is missing (POST /index).
"""

from __future__ import annotations

import json
import sqlite3
import threading
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Iterable, Sequence

import numpy as np


@dataclass(frozen=True)
class StoredChallenge:
    challenge_id: str
    vector: np.ndarray
    categories: list[str]
    organization_id: int | None = None


class VectorStore:
    def __init__(self, path: Path | str) -> None:
        if str(path) != ":memory:":
            Path(path).parent.mkdir(parents=True, exist_ok=True)
        self._db = sqlite3.connect(str(path), check_same_thread=False)
        self._lock = threading.Lock()
        with self._lock, self._db:
            self._db.execute(
                """create table if not exists challenges (
                       id text primary key,
                       vector blob not null,
                       categories text not null default '[]',
                       updated_at text not null)"""
            )
            # Added for D60; older files get the column on first start.
            columns = {row[1] for row in self._db.execute("pragma table_info(challenges)")}
            if "organization_id" not in columns:
                self._db.execute("alter table challenges add column organization_id integer")

    def upsert(
        self,
        challenge_id: str,
        vector: np.ndarray,
        categories: Sequence[str] | None = None,
        organization_id: int | None = None,
    ) -> None:
        """Stores the vector. Categories and organization are kept as they were when not given."""
        now = datetime.now(timezone.utc).isoformat()
        blob = np.asarray(vector, dtype=np.float32).tobytes()
        cats = None if categories is None else json.dumps(list(categories))
        with self._lock, self._db:
            self._db.execute(
                """insert into challenges(id, vector, categories, organization_id, updated_at)
                   values (?, ?, coalesce(?, '[]'), ?, ?)
                   on conflict(id) do update set
                       vector = excluded.vector,
                       categories = coalesce(?, challenges.categories),
                       organization_id = coalesce(excluded.organization_id, challenges.organization_id),
                       updated_at = excluded.updated_at""",
                (challenge_id, blob, cats, organization_id, now, cats),
            )

    def get_many(self, challenge_ids: Iterable[str]) -> dict[str, StoredChallenge]:
        ids = list(dict.fromkeys(challenge_ids))
        found: dict[str, StoredChallenge] = {}
        with self._lock:
            for start in range(0, len(ids), 500):
                chunk = ids[start : start + 500]
                marks = ",".join("?" * len(chunk))
                rows = self._db.execute(
                    f"select id, vector, categories, organization_id from challenges where id in ({marks})", chunk
                )
                for row in rows:
                    found[row[0]] = StoredChallenge(row[0], np.frombuffer(row[1], dtype=np.float32), json.loads(row[2]), row[3])
        return found

    def other_organizations(self, challenge_id: str, organization_id: int) -> tuple[list[str], np.ndarray]:
        """Vectors of challenges posted by other known organizations."""
        with self._lock:
            rows = self._db.execute(
                "select id, vector from challenges where id <> ? and organization_id is not null and organization_id <> ?",
                (challenge_id, organization_id),
            ).fetchall()
        if not rows:
            return [], np.zeros((0, 0), dtype=np.float32)
        return [r[0] for r in rows], np.stack([np.frombuffer(r[1], dtype=np.float32) for r in rows])

    def missing(self, challenge_ids: Iterable[str]) -> list[str]:
        ids = list(dict.fromkeys(challenge_ids))
        known = self.get_many(ids)
        return [i for i in ids if i not in known]

    def count(self) -> int:
        with self._lock:
            return int(self._db.execute("select count(*) from challenges").fetchone()[0])
