"""FastAPI app for the text AI (D38, D58). Run with:
    uvicorn app.main:app --port 8765
"""

from __future__ import annotations

import logging
from contextlib import asynccontextmanager

from fastapi import FastAPI, Request

from .config import Settings
from .embedder import E5Embedder
from .schemas import (
    ChallengeText,
    ClassifyResponse,
    IndexRequest,
    IndexResponse,
    MissingRequest,
    MissingResponse,
    QualityResponse,
    RecommendRequest,
    RecommendResponse,
)
from .store import VectorStore
from .tasks import TextAi

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger("text-service")


def build(settings: Settings) -> TextAi:
    logger.info("Loading %s, version %s.", settings.model_name, settings.model_revision or "latest")
    embedder = E5Embedder(settings.model_name, settings.device, settings.model_revision)
    ai = TextAi(embedder, VectorStore(settings.database), settings)
    ai.prepare()
    return ai


@asynccontextmanager
async def lifespan(app: FastAPI):
    if getattr(app.state, "ai", None) is None:  # tests install their own
        app.state.ai = build(Settings.from_env())
    yield


app = FastAPI(title="TalentBridge text AI", version="1.0.0", lifespan=lifespan)


def _ai(request: Request) -> TextAi:
    return request.app.state.ai


@app.get("/health")
def health(request: Request) -> dict:
    ai = _ai(request)
    return {"status": "ok", "model": ai.embedder.name, "challenges": ai.store.count()}


@app.post("/classify", response_model=ClassifyResponse)
def classify(body: ChallengeText, request: Request) -> dict:
    return _ai(request).classify(body)


@app.post("/quality", response_model=QualityResponse)
def quality(body: ChallengeText, request: Request) -> dict:
    return _ai(request).quality(body)


@app.post("/recommend", response_model=RecommendResponse)
def recommend(body: RecommendRequest, request: Request) -> dict:
    return _ai(request).recommend(body)


@app.post("/index/missing", response_model=MissingResponse)
def missing(body: MissingRequest, request: Request) -> dict:
    return {"missing": _ai(request).store.missing(str(i) for i in body.challengeIds)}


@app.post("/index", response_model=IndexResponse)
def index(body: IndexRequest, request: Request) -> dict:
    return {"indexed": _ai(request).index(body.challenges)}
