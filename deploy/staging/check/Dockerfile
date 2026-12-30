# The browser for the staging site's checks (D99). Playwright's own image has the browsers and the system libraries they
# need, and its tag never changes: after the first build, an update downloads nothing for it.
FROM mcr.microsoft.com/playwright/python:v1.66.1-noble

ENV PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    PIP_DISABLE_PIP_VERSION_CHECK=1 \
    PIP_ROOT_USER_ACTION=ignore \
    PIP_RETRIES=10 \
    PIP_DEFAULT_TIMEOUT=60

# The image leaves out the Python package. Its version must be the image's, or it doesn't find the browsers.
RUN pip install playwright==1.66.1

COPY check.py /srv/check.py
USER pwuser
CMD ["python3", "/srv/check.py"]
