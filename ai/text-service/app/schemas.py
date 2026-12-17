"""Request and response bodies, camelCase as the backend sends them (D38, D58)."""

from __future__ import annotations

from datetime import datetime
from uuid import UUID

from pydantic import BaseModel, Field


class ChallengeText(BaseModel):
    challengeId: UUID
    title: str
    description: str
    goals: str = ""
    objectives: list[str] = Field(default_factory=list)
    deliverables: list[str] = Field(default_factory=list)
    evaluationCriteria: list[str] = Field(default_factory=list)
    skills: list[str] = Field(default_factory=list)
    deadline: datetime | None = None
    difficulty: str | None = None
    estimatedHours: int | None = None
    # Sent with /classify: the backend's current category names (D58). Empty means the service's own list.
    categories: list[str] | None = None
    # The posting organization, kept with the vector (D60).
    organizationId: int | None = None
    # Sent with /quality: the same organization's other challenges that are currently Open. Only these can make the
    # challenge a blocked copy (D60).
    openChallengeIds: list[UUID] | None = Field(default=None, max_length=5000)


class CategoryScore(BaseModel):
    name: str
    score: float


class ClassifyResponse(BaseModel):
    categories: list[CategoryScore]
    unclear: bool


class QualityResponse(BaseModel):
    score: float
    level: str
    reasons: list[str]
    # For Admins only, such as a near match with another organization's challenge (D60).
    adminNotes: list[str] = Field(default_factory=list)


class RecommendRequest(BaseModel):
    major: str | None = None
    skills: list[str] = Field(default_factory=list)
    categories: list[str] = Field(default_factory=list)
    candidateChallengeIds: list[UUID] = Field(default_factory=list)
    limit: int = 20


class RecommendResponse(BaseModel):
    challengeIds: list[UUID]


class IndexRequest(BaseModel):
    challenges: list[ChallengeText] = Field(default_factory=list, max_length=200)


class IndexResponse(BaseModel):
    indexed: int


class MissingRequest(BaseModel):
    challengeIds: list[UUID] = Field(default_factory=list, max_length=5000)


class MissingResponse(BaseModel):
    missing: list[UUID]
