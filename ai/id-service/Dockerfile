# TalentBridge ID verification AI (D53, D59, D78): POST /verify-id. CPU-only PyTorch, non-root user.
# The detector weights (Hugging Face) and the EasyOCR models download on the first start into /cache, a volume in
# Compose, so a restart does not download them again. Images are read in memory and never written to disk.
FROM python:3.12-slim

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    PIP_DISABLE_PIP_VERSION_CHECK=1 \
    PIP_RETRIES=10 \
    PIP_DEFAULT_TIMEOUT=60 \
    HF_HOME=/cache/huggingface \
    EASYOCR_MODULE_PATH=/cache/easyocr

RUN useradd --uid 10001 --create-home --shell /usr/sbin/nologin app \
    && mkdir -p /cache \
    && chown app:app /cache

WORKDIR /srv
COPY requirements.txt ./
RUN pip install -r requirements.txt
COPY app ./app

USER app
EXPOSE 8766
HEALTHCHECK --interval=30s --timeout=5s --start-period=10m --retries=3 \
    CMD ["python", "-c", "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8766/health', timeout=4)"]
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8766"]
