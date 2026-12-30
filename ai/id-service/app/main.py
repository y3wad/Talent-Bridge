"""FastAPI app: POST /verify-id (multipart: image, optional fullName and universityName) and GET /health.

The answer is { suspicious, score, reasons } as the backend expects (D53, D59). Run with:
    uvicorn app.main:app --port 8766
"""

from __future__ import annotations

import logging
from contextlib import asynccontextmanager
from typing import Annotated

from fastapi import FastAPI, File, Form, HTTPException, Request, UploadFile
from pydantic import BaseModel

from .config import Settings
from .detector import CommForDetector
from .ocr import EasyOcrReader
from .pipeline import Analyzer, UnreadableImage

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger("id-service")


class VerifyIdResponse(BaseModel):
    suspicious: bool
    score: float
    reasons: list[str]
    cropScores: dict[str, float]


def build_analyzer(settings: Settings) -> Analyzer:
    logger.info("Loading the detector, version %s, and the text recognition (on: %s).", settings.model_revision, settings.ocr_enabled)
    detector = CommForDetector(settings.device, settings.model_revision)
    reader = EasyOcrReader(settings.ocr_max_side) if settings.ocr_enabled else None
    return Analyzer(detector, reader, settings)


@asynccontextmanager
async def lifespan(app: FastAPI):
    if getattr(app.state, "analyzer", None) is None:  # tests install their own
        app.state.settings = Settings.from_env()
        app.state.analyzer = build_analyzer(app.state.settings)
    yield


app = FastAPI(title="TalentBridge ID verification AI", version="1.0.0", lifespan=lifespan)


@app.get("/health")
def health(request: Request) -> dict:
    analyzer: Analyzer = request.app.state.analyzer
    return {"status": "ok", "detector": analyzer.detector.name, "ocr": analyzer.reader is not None}


@app.post("/verify-id", response_model=VerifyIdResponse)
def verify_id(
    request: Request,
    image: Annotated[UploadFile, File()],
    fullName: Annotated[str | None, Form()] = None,
    universityName: Annotated[str | None, Form()] = None,
) -> VerifyIdResponse:
    analyzer: Analyzer = request.app.state.analyzer
    limit = analyzer.settings.max_image_bytes
    data = image.file.read(limit + 1)
    if not data:
        raise HTTPException(status_code=400, detail="No image was sent.")
    if len(data) > limit:
        raise HTTPException(status_code=413, detail="The image is too large.")
    try:
        result = analyzer.analyze(data, fullName, universityName)
    except UnreadableImage as exc:
        raise HTTPException(status_code=400, detail=str(exc)) from exc
    logger.info("Checked an ID image: suspicious=%s score=%.3f crops=%s", result.suspicious, result.score, result.crop_scores)
    return VerifyIdResponse(
        suspicious=result.suspicious, score=result.score, reasons=result.reasons, cropScores=result.crop_scores
    )
