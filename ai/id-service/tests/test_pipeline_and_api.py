from __future__ import annotations

import os

import pytest
from fastapi.testclient import TestClient
from PIL import Image

from app.crops import make_crops
from app.detector import INPUT_SIZE
from app.ocr import TextBox
from app.pipeline import UnreadableImage
from tests.conftest import card_image, to_bytes


def test_three_crops_of_384(make_analyzer):
    boxes = [TextBox(360, 140, 600, 160, "NAME: LAYLA HADDAD", 0.9), TextBox(360, 200, 520, 220, "ID: 20231234", 0.9)]
    crop_set = make_crops(card_image(), boxes)
    assert [c.name for c in crop_set.crops][-2:] == ["text", "full card"]
    assert all(c.image.size == (INPUT_SIZE, INPUT_SIZE) for c in crop_set.crops)
    text = next(c for c in crop_set.crops if c.name == "text")
    left, top, right, bottom = text.box
    assert left <= 360 and right >= 520 and top <= 140 and bottom >= 220  # covers the text at native scale


def test_small_image_is_enlarged_with_a_note():
    crop_set = make_crops(card_image(300, 200), [])
    assert any("small" in note for note in crop_set.notes)
    assert all(c.image.size == (INPUT_SIZE, INPUT_SIZE) for c in crop_set.crops)


def test_score_is_the_highest_crop(make_analyzer):
    analyzer = make_analyzer(probabilities=(0.2, 0.7, 0.1))
    result = analyzer.analyze(to_bytes(card_image()))
    assert result.score == 0.7 and result.suspicious
    assert any("detector score 0.70" in r for r in result.reasons)


def test_clean_image_is_not_suspicious(make_analyzer):
    result = make_analyzer(probabilities=(0.1, 0.2, 0.05)).analyze(to_bytes(card_image()), "Layla Haddad")
    assert not result.suspicious and result.score == 0.2


def test_hard_finding_flags_even_with_a_low_score(make_analyzer):
    boxes = [TextBox(360, 140, 600, 160, "OMAR KHALIL NASSER", 0.9), TextBox(360, 200, 600, 220, "STUDENT CARD SCIENCE", 0.9)]
    result = make_analyzer(probabilities=(0.05,), boxes=boxes).analyze(to_bytes(card_image()), "Layla Haddad")
    assert result.suspicious and result.score == 0.05
    assert result.reasons[0] == "The applicant's name does not appear on the card."


def test_unreadable_image(make_analyzer):
    with pytest.raises(UnreadableImage):
        make_analyzer().analyze(b"not an image")


def test_ocr_off_skips_text_checks(make_analyzer):
    result = make_analyzer(ocr=False).analyze(to_bytes(card_image()), "Layla Haddad")
    assert not any("name" in r for r in result.reasons)


@pytest.fixture
def client(make_analyzer):
    from app.main import app

    app.state.analyzer = make_analyzer(probabilities=(0.1, 0.9, 0.1))
    with TestClient(app) as test_client:
        yield test_client
    app.state.analyzer = None


def test_api_answers_the_backend_contract(client):
    response = client.post(
        "/verify-id",
        files={"image": ("id.jpg", to_bytes(card_image()), "image/jpeg")},
        data={"fullName": "Layla Haddad", "universityName": "Yarmouk University"},
    )
    assert response.status_code == 200
    body = response.json()
    assert body["suspicious"] is True and body["score"] == 0.9 and isinstance(body["reasons"], list)
    assert set(body["cropScores"]) >= {"text", "full card"}


def test_api_image_only_still_works(client):
    response = client.post("/verify-id", files={"image": ("id.png", to_bytes(card_image(), "PNG"), "image/png")})
    assert response.status_code == 200


def test_api_refuses_a_non_image(client):
    response = client.post("/verify-id", files={"image": ("id.jpg", b"hello", "image/jpeg")})
    assert response.status_code == 400


def test_health(client):
    assert client.get("/health").json()["status"] == "ok"


# ---------- the real detector (downloads about 90 MB on first run) ----------
@pytest.mark.model
@pytest.mark.skipif(os.environ.get("ID_AI_MODEL_TESTS") != "1", reason="set ID_AI_MODEL_TESTS=1 to load the real model")
def test_real_detector_loads_and_scores():
    from app.config import MODEL_REVISION
    from app.detector import CommForDetector

    detector = CommForDetector("cpu", MODEL_REVISION)
    crops = make_crops(card_image(), []).crops
    probabilities = detector.predict([c.image for c in crops])
    assert len(probabilities) == len(crops) and all(0.0 <= p <= 1.0 for p in probabilities)


@pytest.mark.model
@pytest.mark.skipif(os.environ.get("ID_AI_MODEL_TESTS") != "1", reason="set ID_AI_MODEL_TESTS=1 to load the real model")
def test_real_ocr_reads_printed_text():
    from PIL import ImageDraw, ImageFont

    from app.ocr import EasyOcrReader

    image = Image.new("RGB", (900, 300), "white")
    try:
        font = ImageFont.truetype("arial.ttf", 48)
    except OSError:
        font = ImageFont.load_default(size=48)
    ImageDraw.Draw(image).text((40, 100), "LAYLA HADDAD 20231234", fill="black", font=font)
    text = " ".join(b.text for b in EasyOcrReader().read(image)).upper()
    assert "HADDAD" in text and "20231234" in text
