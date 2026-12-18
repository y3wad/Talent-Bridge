# TalentBridge text AI (D58, D78): classify, quality, recommend. CPU-only PyTorch, non-root user.
# The model (about 1.1 GB) downloads on the first start into /cache, and the challenge vectors live in /data:
# both are volumes in Compose, so a restart neither downloads the model again nor loses the index.
FROM python:3.12-slim

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    PIP_DISABLE_PIP_VERSION_CHECK=1 \
    PIP_RETRIES=10 \
    PIP_DEFAULT_TIMEOUT=60 \
    HF_HOME=/cache/huggingface \
    TEXT_AI_DB=/data/vectors.db

RUN useradd --uid 10001 --create-home --shell /usr/sbin/nologin app \
    && mkdir -p /cache /data \
    && chown app:app /cache /data

WORKDIR /srv
COPY requirements.txt ./
RUN pip install -r requirements.txt
COPY app ./app

USER app
EXPOSE 8765
# Loading the model takes a while, longer on the first start while it downloads.
HEALTHCHECK --interval=30s --timeout=5s --start-period=10m --retries=3 \
    CMD ["python", "-c", "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8765/health', timeout=4)"]
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8765"]
