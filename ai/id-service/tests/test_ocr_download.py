"""How EasyOCR is loaded: under a socket timeout (D78), and compressed only where the processor can run that (D99)."""

import socket
import sys
import types

import pytest
import torch

from app import ocr


def test_the_model_load_runs_under_a_socket_timeout_and_restores_the_default(monkeypatch):
    seen = {}

    class FakeReader:
        def __init__(self, languages, gpu, verbose, quantize):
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


@pytest.mark.parametrize(("capability", "compressed"), [("AVX512", True), ("AVX2", True), ("NO AVX", False), ("DEFAULT", False)])
def test_the_compressed_model_is_used_only_with_avx2(monkeypatch, capability, compressed):
    seen = {}
    monkeypatch.setitem(sys.modules, "easyocr", types.SimpleNamespace(Reader=lambda *args, **kwargs: seen.update(kwargs)))
    monkeypatch.setattr(torch.backends.cpu, "get_cpu_capability", lambda: capability)

    ocr.EasyOcrReader()

    assert seen["quantize"] is compressed
