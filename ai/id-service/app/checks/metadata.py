"""What the file says about itself: EXIF, AI generator settings, IPTC digital source type and C2PA content credentials.

Missing camera data is only context: screenshots and messaging apps strip it from real photos too.
"""

from __future__ import annotations

import io
import json
import logging

from PIL import Image

from . import Finding, hard, soft

logger = logging.getLogger(__name__)

_EDITORS = (
    "photoshop", "gimp", "affinity", "pixelmator", "paint.net", "canva", "photopea", "picsart", "snapseed",
    "illustrator", "corel", "fotor", "lightroom", "facetune", "remini",
)
_GENERATORS = (
    "dall-e", "dall·e", "midjourney", "stable diffusion", "stablediffusion", "comfyui", "automatic1111", "firefly",
    "imagen", "gemini", "openai", "leonardo", "ideogram", "flux", "novelai", "dreamstudio",
)
# PNG text chunks written by image generators (Stable Diffusion web UIs, ComfyUI, NovelAI).
_GENERATOR_PNG_KEYS = ("parameters", "prompt", "workflow", "sd-metadata", "invokeai_metadata", "dream")
# IPTC digital source types for generated media; they appear as text in XMP and in C2PA manifests.
_AI_SOURCE_TYPES = (b"trainedAlgorithmicMedia", b"compositeWithTrainedAlgorithmicMedia", b"algorithmicMedia")

_SOFTWARE, _MAKE, _MODEL = 0x0131, 0x010F, 0x0110


def _named(text: str, names: tuple[str, ...]) -> str | None:
    lowered = text.lower()
    return next((n for n in names if n in lowered), None)


def check_exif(image: Image.Image, image_format: str | None) -> list[Finding]:
    findings: list[Finding] = []
    exif = image.getexif()
    software = str(exif.get(_SOFTWARE, "") or "").strip()
    if software:
        if _named(software, _GENERATORS):
            findings.append(hard(f"The file says it was made by an AI image generator ({software})."))
        elif _named(software, _EDITORS):
            findings.append(hard(f"The file was saved by image-editing software ({software})."))
    for key in _GENERATOR_PNG_KEYS:
        if key in image.info:
            findings.append(hard("The file carries AI image generator settings."))
            break
    if image_format == "JPEG" and not exif.get(_MAKE) and not exif.get(_MODEL):
        findings.append(soft("No camera information in the file (screenshots and messaging apps also remove it)."))
    return findings


def check_source_type(data: bytes) -> list[Finding]:
    if any(marker in data for marker in _AI_SOURCE_TYPES):
        return [hard("The file's metadata declares it as AI-generated media.")]
    return []


def check_c2pa(data: bytes, mime_type: str) -> list[Finding]:
    """Reads C2PA content credentials when present. Any failure to read them is ignored."""
    if b"c2pa" not in data and b"jumb" not in data:
        return []
    try:
        from c2pa import Reader  # type: ignore[import-not-found]

        with Reader(mime_type, io.BytesIO(data)) as reader:
            manifest_store = json.loads(reader.json())
    except Exception as exc:  # the library raises its own error types; none of them should fail the request
        logger.info("C2PA manifest could not be read: %s", exc)
        return []
    text = json.dumps(manifest_store).lower()
    findings: list[Finding] = []
    if "trainedalgorithmicmedia" in text:
        findings.append(hard("Its content credentials (C2PA) say the image was made or changed with AI."))
    generators = []
    for manifest in (manifest_store.get("manifests") or {}).values():
        generator = manifest.get("claim_generator") or ""
        if not generator and manifest.get("claim_generator_info"):
            generator = " ".join(str(i.get("name", "")) for i in manifest["claim_generator_info"])
        if generator:
            generators.append(str(generator))
    if generators:
        names = ", ".join(sorted(set(generators)))
        if _named(names, _GENERATORS) or _named(names, _EDITORS):
            findings.append(hard(f"Its content credentials (C2PA) name editing or generating software ({names})."))
        else:
            findings.append(soft(f"The file has content credentials (C2PA) from {names}."))
    return findings


def check_metadata(data: bytes, image: Image.Image, image_format: str | None, mime_type: str) -> list[Finding]:
    findings = check_exif(image, image_format) + check_source_type(data) + check_c2pa(data, mime_type)
    # The source-type marker is also inside C2PA manifests; keep one finding about AI-generated media.
    if any("C2PA) say" in f.text for f in findings):
        findings = [f for f in findings if "declares it as AI-generated" not in f.text]
    return findings
