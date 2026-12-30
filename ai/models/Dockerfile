# The step "ai-models" (D111): downloads the AI services' models into their volumes, compares every file with models.json
# and exits. It has the same user as both services, because the files belong to it.
FROM python:3.12-slim

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

RUN useradd --uid 10001 --create-home --shell /usr/sbin/nologin app \
    && mkdir -p /cache/text-ai /cache/id-ai \
    && chown -R app:app /cache

WORKDIR /srv
COPY models.py models.json ./

USER app
CMD ["python", "models.py", "fetch", "/cache"]
