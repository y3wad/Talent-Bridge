"""EasyOCR's first-start download runs under a socket timeout (D78): a stalled connection must fail, not hang."""

import socket
import sys
import types

from app import ocr


def test_the_model_load_runs_under_a_socket_timeout_and_restores_the_default(monkeypatch):
    seen = {}

    class FakeReader:
        def __init__(self, languages, gpu, verbose):
            seen["timeout"] = socket.getdefaulttimeout()
            seen["languages"] = languages

    monkeypatch.setitem(sys.modules, "easyocr", types.SimpleNamespace(Reader=FakeReader))
    before = socket.getdefaulttimeout()

    ocr.EasyOcrReader()

    assert seen["timeout"] == ocr.MODEL_DOWNLOAD_TIMEOUT_SECONDS
    assert seen["languages"] == ["en", "ar"]
    assert socket.getdefaulttimeout() == before


def test_a_failed_model_load_still_restores_the_default(monkeypatch):
    class StalledReader:
        def __init__(self, *args, **kwargs):
            raise TimeoutError("the download stalled")

    monkeypatch.setitem(sys.modules, "easyocr", types.SimpleNamespace(Reader=StalledReader))
    before = socket.getdefaulttimeout()

    try:
        ocr.EasyOcrReader()
        raise AssertionError("expected the load to fail")
    except TimeoutError:
        pass

    assert socket.getdefaulttimeout() == before
