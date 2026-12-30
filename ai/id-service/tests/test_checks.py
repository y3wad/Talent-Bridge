from __future__ import annotations

import numpy as np
import pytest
from PIL import Image

from app.checks.barcode import Barcode, check_barcodes
from app.checks.identity import check_name, check_university, normalize
from app.checks.metadata import check_exif, check_source_type
from app.checks.mrz import check_digit, check_mrz
from app.checks.screen import check_screen, glare_fraction, moire_ratio
from app.ocr import TextBox
from tests.conftest import card_image


def box(text: str, confidence: float = 0.95, top: int = 0) -> TextBox:
    return TextBox(0, top, 100, top + 20, text, confidence)


# ---------- MRZ ----------
# The ICAO 9303 specimen passport (TD3).
TD3_LINE1 = "P<UTOERIKSSON<<ANNA<MARIA<<<<<<<<<<<<<<<<<<<"
TD3_LINE2 = "L898902C36UTO7408122F1204159ZE184226B<<<<<10"


def test_check_digit_matches_icao_specimen():
    assert check_digit("L898902C3") == 6
    assert check_digit("740812") == 2
    assert check_digit("120415") == 9


def test_valid_mrz_has_no_findings():
    assert check_mrz([box(TD3_LINE1, top=0), box(TD3_LINE2, top=30)]) == []


def test_edited_birth_date_is_a_hard_finding():
    edited = TD3_LINE2.replace("7408122", "7508122")
    findings = check_mrz([box(TD3_LINE1, top=0), box(edited, top=30)])
    assert len(findings) == 1 and findings[0].hard and "birth date" in findings[0].text


def test_unsure_mrz_reading_is_only_soft():
    edited = TD3_LINE2.replace("7408122", "7508122")
    findings = check_mrz([box(TD3_LINE1, 0.5, top=0), box(edited, 0.5, top=30)])
    assert len(findings) == 1 and not findings[0].hard


def test_ocr_letter_for_digit_is_corrected_in_numeric_fields():
    misread = TD3_LINE2.replace("7408122", "74O8122")  # letter O instead of zero in the birth date
    assert check_mrz([box(TD3_LINE1, top=0), box(misread, top=30)]) == []


def test_td1_card_check_digits():
    line1 = "I<UTOD231458907<<<<<<<<<<<<<<<"
    line2 = "7408122F1204159UTO<<<<<<<<<<<6"
    line3 = "ERIKSSON<<ANNA<MARIA<<<<<<<<<<"
    assert check_mrz([box(line1, top=0), box(line2, top=30), box(line3, top=60)]) == []


def test_no_mrz_no_findings():
    assert check_mrz([box("STUDENT CARD"), box("Layla Haddad")]) == []


# ---------- name and university ----------
def test_normalize_arabic_variants():
    assert normalize("أحمد") == normalize("احمد")
    assert normalize("فاطمة") == normalize("فاطمه")


def test_name_found_with_small_ocr_errors():
    boxes = [box("STUDENT CARD"), box("LAYLA HADAD"), box("Faculty of Science")]
    assert check_name("Layla Haddad", boxes) == []


def test_name_missing_from_a_well_read_card_is_hard():
    boxes = [box("STUDENT CARD"), box("OMAR KHALIL NASSER"), box("Faculty of Science Engineering")]
    findings = check_name("Layla Haddad", boxes)
    assert len(findings) == 1 and findings[0].hard


def test_name_in_another_script_is_not_compared():
    findings = check_name("Layla Haddad", [box("ليلى حداد"), box("جامعة العلوم")])
    assert len(findings) == 1 and not findings[0].hard and "different script" in findings[0].text


def test_arabic_name_matches_arabic_card():
    assert check_name("ليلى حداد", [box("بطاقة طالب"), box("ليلى حداد"), box("كلية العلوم")]) == []


def test_university_missing_is_only_soft():
    findings = check_university("Yarmouk University", [box("STUDENT CARD"), box("Hashemite University")])
    assert len(findings) == 1 and not findings[0].hard


def test_university_found():
    assert check_university("Yarmouk University", [box("YARMOUK UNIVERSITY"), box("STUDENT")]) == []


BOTH_LANGUAGES = "الجامعة الأردنية - University of Jordan"


@pytest.mark.parametrize("card", [
    ["الجامعة الأردنية", "بطاقة طالب"],                          # an Arabic card
    ["الجامعة الأردنية", "بطاقة طالب", "Student ID", "Valid"],   # with a little English on it
    ["THE UNIVERSITY OF JORDAN", "Student card"],
    ["الجامعة الاردنيه The University of Jordan"],               # both in one line
])
def test_university_with_its_name_in_both_languages_is_found_in_either(card):
    assert check_university(BOTH_LANGUAGES, [box(text) for text in card]) == []


@pytest.mark.parametrize("card", [
    ["جامعة اليرموك", "بطاقة طالب"],
    ["YARMOUK UNIVERSITY", "Student card"],
    ["جامعة اليرموك", "Yarmouk University"],
])
def test_another_university_is_noticed_in_either_language(card):
    findings = check_university(BOTH_LANGUAGES, [box(text) for text in card])
    assert len(findings) == 1 and not findings[0].hard


def test_the_word_university_with_the_article_does_not_count_as_a_match():
    findings = check_university("الجامعة الأردنية", [box("جامعة اليرموك"), box("بطاقة طالب")])
    assert len(findings) == 1 and not findings[0].hard
    assert check_university("الجامعة الهاشمية", [box("الجامعة الأردنية")]) != []
    assert check_university("الجامعة الأردنية", [box("الجامعه الاردنيه")]) == []


def test_university_in_another_script_than_the_card_is_not_compared():
    assert check_university("University of Jordan", [box("الجامعة الأردنية"), box("بطاقة طالب")]) == []


# ---------- barcodes ----------
def test_barcode_number_printed_on_card_is_fine():
    assert check_barcodes([Barcode("Code128", "20231234")], [box("ID: 20231234")], "Layla Haddad") == []


def test_barcode_number_differs_from_printed_number():
    findings = check_barcodes([Barcode("Code128", "20231234")], [box("ID: 20239999")], "Layla Haddad")
    assert len(findings) == 1 and findings[0].hard


def test_barcode_name_mismatch_is_hard():
    findings = check_barcodes([Barcode("PDF417", "OMAR KHALIL")], [], "Layla Haddad")
    assert len(findings) == 1 and findings[0].hard


def test_qr_link_is_reported_with_its_host():
    findings = check_barcodes([Barcode("QRCode", "https://verify.example.edu/s/123")], [], "Layla Haddad")
    assert len(findings) == 1 and not findings[0].hard and "verify.example.edu" in findings[0].text


def test_real_qr_code_is_decoded():
    import zxingcpp

    from app.checks.barcode import read_barcodes

    if hasattr(zxingcpp, "create_barcode"):
        matrix = zxingcpp.create_barcode("20231234", zxingcpp.BarcodeFormat.QRCode).to_image(scale=8)
        qr = Image.fromarray(np.asarray(matrix))
    else:
        qr = Image.fromarray(np.asarray(zxingcpp.write_barcode(zxingcpp.BarcodeFormat.QRCode, "20231234", 240, 240)))
    canvas = Image.new("RGB", (qr.width + 80, qr.height + 80), "white")
    canvas.paste(qr.convert("RGB"), (40, 40))
    assert [b.text for b in read_barcodes(canvas)] == ["20231234"]


# ---------- metadata ----------
def test_editing_software_in_exif_is_hard():
    image = card_image()
    exif = image.getexif()
    exif[0x0131] = "Adobe Photoshop 25.0 (Windows)"
    import io

    buffer = io.BytesIO()
    image.save(buffer, "JPEG", exif=exif.tobytes())
    reopened = Image.open(io.BytesIO(buffer.getvalue()))
    findings = check_exif(reopened, "JPEG")
    assert any(f.hard and "Photoshop" in f.text for f in findings)


def test_generator_settings_in_png_are_hard():
    import io

    from PIL.PngImagePlugin import PngInfo

    info = PngInfo()
    info.add_text("parameters", "a student id card, photorealistic, Steps: 30, Sampler: Euler a")
    buffer = io.BytesIO()
    card_image().save(buffer, "PNG", pnginfo=info)
    reopened = Image.open(io.BytesIO(buffer.getvalue()))
    assert any(f.hard for f in check_exif(reopened, "PNG"))


def test_jpeg_without_camera_data_is_only_context():
    import io

    buffer = io.BytesIO()
    card_image().save(buffer, "JPEG")
    findings = check_exif(Image.open(io.BytesIO(buffer.getvalue())), "JPEG")
    assert findings and not any(f.hard for f in findings)


def test_iptc_ai_source_type_is_hard():
    xmp = b'<Iptc4xmpExt:DigitalSourceType>http://cv.iptc.org/newscodes/digitalsourcetype/trainedAlgorithmicMedia</Iptc4xmpExt:DigitalSourceType>'
    assert check_source_type(b"\xff\xd8" + xmp + b"\xff\xd9")[0].hard


# ---------- screen replay ----------
def _grating(image: Image.Image, period: float = 6.0, amplitude: float = 40.0) -> Image.Image:
    array = np.asarray(image, dtype=np.float32)
    xx = np.arange(array.shape[1])[None, :, None]
    yy = np.arange(array.shape[0])[:, None, None]
    pattern = amplitude * np.sin(2 * np.pi * (xx * 0.8 + yy * 0.6) / period)
    return Image.fromarray(np.clip(array + pattern, 0, 255).astype(np.uint8))


def _glare(image: Image.Image) -> Image.Image:
    array = np.asarray(image).copy()
    array[100:220, 600:760] = 255
    return Image.fromarray(array)


def test_moire_pattern_scores_higher_than_a_plain_card():
    plain = moire_ratio(card_image())
    screen = moire_ratio(_grating(card_image()))
    assert screen > plain * 2


def test_plain_card_is_not_a_screen(settings):
    findings = check_screen(card_image(), settings.moire_soft_ratio, settings.moire_strong_ratio, settings.glare_min_fraction)
    assert not any(f.hard for f in findings)


def test_moire_with_glare_is_hard(settings):
    image = _glare(_grating(card_image()))
    assert glare_fraction(image) >= settings.glare_min_fraction
    findings = check_screen(image, settings.moire_soft_ratio, settings.moire_strong_ratio, settings.glare_min_fraction)
    assert any(f.hard for f in findings)


def test_glare_alone_is_not_reported(settings):
    image = _glare(card_image())
    assert glare_fraction(image) >= settings.glare_min_fraction
    assert check_screen(image, settings.moire_soft_ratio, settings.moire_strong_ratio, settings.glare_min_fraction) == []
