"""Classification, low-effort detection and recommendations, following the AI pipeline design
(Documentation/TalentBridge AI Model.docx) and the backend contract (D38, D58).
"""

from __future__ import annotations

import json
import re
import threading
from dataclasses import dataclass, field
from pathlib import Path
from typing import Sequence

import numpy as np

from .config import Settings
from .embedder import Embedder
from .schemas import ChallengeText, RecommendRequest
from .store import VectorStore

DEFAULT_DESCRIPTIONS: dict[str, str] = json.loads((Path(__file__).parent / "categories.json").read_text(encoding="utf-8"))

_WORD = re.compile(r"[\w؀-ۿ]+", re.UNICODE)
_REPEATED_CHARS = re.compile(r"(.)\1{5,}")
_FILLER = ("lorem ipsum", "asdf", "qwerty", "test test", "blah blah", "xxx xxx", "todo todo")


def challenge_text(c: ChallengeText) -> str:
    parts = [f"{c.title}.", c.description]
    if c.goals:
        parts.append(f"Goals: {c.goals}")
    if c.objectives:
        parts.append("Objectives: " + "; ".join(c.objectives))
    if c.deliverables:
        parts.append("Deliverables: " + "; ".join(c.deliverables))
    if c.skills:
        parts.append("Skills: " + ", ".join(c.skills))
    return " ".join(p.strip() for p in parts if p and p.strip())


def work_text(c: ChallengeText) -> str:
    """What the challenge asks to be made: title, deliverables and skills."""
    parts = [f"{c.title}."]
    if c.deliverables:
        parts.append("Deliverables: " + "; ".join(c.deliverables) + ".")
    if c.skills:
        parts.append("Skills: " + ", ".join(c.skills) + ".")
    return " ".join(parts)


@dataclass
class TextAi:
    embedder: Embedder
    store: VectorStore
    settings: Settings
    _prototypes: dict[str, np.ndarray] = field(default_factory=dict)
    _lock: threading.Lock = field(default_factory=threading.Lock)

    # ---------- categories ----------
    def prepare(self) -> None:
        """Computes the vectors of the usual categories at the start. An old processor needs more than 20 seconds for them,
        too long for the first challenge, which the backend waits for (D99)."""
        self._prototype_vectors([name.strip() for name in DEFAULT_DESCRIPTIONS])

    def _prototype_vectors(self, names: Sequence[str]) -> np.ndarray:
        """A "passage" vector per category: its name and description, or the name alone for a new category."""
        with self._lock:
            missing = [n for n in names if n not in self._prototypes]
            if missing:
                texts = [f"{n}: {DEFAULT_DESCRIPTIONS[n]}" if n in DEFAULT_DESCRIPTIONS else n for n in missing]
                for name, vector in zip(missing, self.embedder.embed(texts, "passage")):
                    self._prototypes[name] = vector
            return np.stack([self._prototypes[n] for n in names])

    def classify(self, c: ChallengeText) -> dict:
        names = list(dict.fromkeys(n.strip() for n in (c.categories or DEFAULT_DESCRIPTIONS) if n and n.strip()))
        if not names:
            return {"categories": [], "unclear": True}
        text = challenge_text(c)
        full, work = self.embedder.embed([text, work_text(c)], "query")
        prototypes = self._prototype_vectors(names)
        w = self.settings.work_weight
        similarities = (1 - w) * (prototypes @ full) + w * (prototypes @ work)
        order = [int(i) for i in np.argsort(-similarities)]
        best = order[0]
        limit = max(1, self.settings.max_categories)

        if len(names) >= 5:
            spread = float(similarities.std())
            z = (similarities - similarities.mean()) / spread if spread > 0 else np.zeros_like(similarities)
            unclear = float(z[best]) < self.settings.unclear_z
            related = [i for i in order[1:] if float(z[i]) >= self.settings.related_z]
        else:
            unclear = float(similarities[best]) < self.settings.unclear_below
            related = [i for i in order[1:] if float(similarities[i]) >= max(self.settings.unclear_below, float(similarities[best]) - 0.02)]

        # Unclear: the top suggestions still go back, for the poster to choose from.
        chosen = order[:limit] if unclear else ([best] + related)[:limit]
        ranked = [{"name": names[i], "score": round(float(similarities[i]), 4)} for i in chosen]
        # Keep the challenge's vector and its categories for recommendations.
        kept = [] if unclear else [r["name"] for r in ranked]
        self.store.upsert(str(c.challengeId), self.embedder.embed([text], "passage")[0], kept, c.organizationId)
        return {"categories": ranked, "unclear": bool(unclear)}

    # ---------- low-effort detection ----------
    def quality(self, c: ChallengeText) -> dict:
        text = challenge_text(c)
        own_id = str(c.challengeId)
        passage = self.embedder.embed([text], "passage")[0]
        self.store.upsert(own_id, passage, organization_id=c.organizationId)
        reasons: list[str] = []
        admin_notes: list[str] = []
        blocking = False
        score = 1.0

        # Copies (D60): only the organization's other challenges that are open now can block. Closed ones can be
        # run again, and drafts or blocked ones being fixed never count; a challenge is never compared with itself.
        open_ids = [str(i) for i in dict.fromkeys(c.openChallengeIds or []) if str(i) != own_id]
        same = self.store.get_many(open_ids)
        if same and max(float(s.vector @ passage) for s in same.values()) >= self.settings.duplicate_at:
            reasons.append("This challenge is nearly identical to another open challenge of your organization.")
            blocking = True
            score -= 0.8
        # A near match with another organization's challenge does not block; Admins get a note.
        if c.organizationId is not None:
            ids, others = self.store.other_organizations(own_id, c.organizationId)
            if ids:
                similarities = others @ passage
                best = int(np.argmax(similarities))
                if float(similarities[best]) >= self.settings.duplicate_at:
                    admin_notes.append(f"Nearly identical to challenge {ids[best]} of another organization.")

        filler = filler_reasons(c)
        if filler:
            reasons += filler
            blocking = True
            score -= 0.7

        title, description, deliverables = self.embedder.embed(
            [c.title, c.description, "; ".join(c.deliverables) or c.description], "query"
        )
        if float(title @ description) < self.settings.vague_below:
            reasons.append("The description is vague or does not seem to match the title.")
            score -= 0.25
        if c.deliverables and float(description @ deliverables) < self.settings.deliverables_below:
            reasons.append("The deliverables do not seem to match the description.")
            score -= 0.25

        score = max(0.0, min(1.0, score))
        level = "low_effort" if blocking else ("warning" if reasons else "ok")
        return {"score": round(score, 4), "level": level, "reasons": reasons, "adminNotes": admin_notes}

    # ---------- recommendations ----------
    def recommend(self, r: RecommendRequest) -> dict:
        candidates = [str(i) for i in dict.fromkeys(r.candidateChallengeIds)]
        limit = max(1, r.limit)
        profile_parts = []
        if r.major:
            profile_parts.append(r.major)
        if r.skills:
            profile_parts.append("Skills: " + ", ".join(r.skills))
        if r.categories:
            profile_parts.append("Interests: " + ", ".join(r.categories))
        stored = self.store.get_many(candidates)
        if not profile_parts or not stored:
            return {"challengeIds": candidates[:limit]}

        student = self.embedder.embed([". ".join(profile_parts)], "query")[0]
        major = (r.major or "").casefold()
        interests = {c.casefold() for c in r.categories}
        scored = []
        for challenge_id in candidates:
            item = stored.get(challenge_id)
            if item is None:
                continue
            categories = {c.casefold() for c in item.categories}
            score = float(item.vector @ student)
            if major and major in categories:
                score += self.settings.major_bonus
            if interests & categories:
                score += self.settings.category_bonus
            scored.append((score, challenge_id))
        scored.sort(key=lambda s: -s[0])
        ranked = [challenge_id for _, challenge_id in scored]
        # Challenges the service has no vector for yet keep the backend's order, after the ranked ones.
        ranked += [i for i in candidates if i not in stored]
        return {"challengeIds": ranked[:limit]}

    # ---------- re-sync ----------
    def index(self, challenges: Sequence[ChallengeText]) -> int:
        for c in challenges:
            self.classify(c)
        return len(challenges)


def filler_reasons(c: ChallengeText) -> list[str]:
    """Lexical signs of filler text, which the embedding checks can miss."""
    description = c.description or ""
    lowered = description.casefold()
    reasons = []
    if any(f in lowered for f in _FILLER):
        reasons.append("The description contains placeholder or filler text.")
    if _REPEATED_CHARS.search(description):
        reasons.append("The description contains long runs of a repeated character.")
    words = _WORD.findall(lowered)
    if len(words) >= 40 and len(set(words)) / len(words) < 0.35:
        reasons.append("The description repeats the same few words.")
    return reasons
