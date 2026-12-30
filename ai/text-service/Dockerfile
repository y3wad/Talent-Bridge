# TalentBridge text AI (D58, D78): classify, quality, recommend. CPU-only PyTorch, non-root user.
# The step "ai-models" puts the model (about 1.1 GB) into /cache (D111), and the challenge vectors live in /data: both are
# volumes in Compose. The service downloads nothing: before it starts it compares its files with ai/models/models.json,
# and stops with the reason when one is missing or was changed.
# To build it alone: docker compose --profile ai build text-ai (it needs ai/models as a second folder).
FROM python:3.12-slim

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    PIP_DISABLE_PIP_VERSION_CHECK=1 \
    PIP_RETRIES=10 \
    PIP_DEFAULT_TIMEOUT=60 \
    HF_HOME=/cache/huggingface \
    HF_HUB_OFFLINE=1 \
    TEXT_AI_DB=/data/vectors.db

RUN useradd --uid 10001 --create-home --shell /usr/sbin/nologin app \
    && mkdir -p /cache /data \
    && chown app:app /cache /data

WORKDIR /srv
COPY requirements.txt ./
RUN pip install -r requirements.txt
COPY --from=models models.py models.json ./models/
COPY app ./app

USER app
EXPOSE 8765
# Comparing and loading the model take a while, minutes on an old processor.
HEALTHCHECK --interval=30s --timeout=5s --start-period=10m --retries=3 \
    CMD ["python", "-c", "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8765/health', timeout=4)"]
CMD ["sh", "-c", "python models/models.py check text-ai /cache && exec uvicorn app.main:app --host 0.0.0.0 --port 8765"]
