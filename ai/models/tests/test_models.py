"""The download step and the check before a service starts (D111), against a small server on this computer.

    python -m unittest discover ai/models/tests          (from the repository's root; nothing to install)
"""

import contextlib
import hashlib
import io
import json
import re
import sys
import tempfile
import threading
import unittest
import zipfile
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import models  # noqa: E402

WEIGHTS = bytes(range(256)) * 40
LETTERS = b"letters" * 500


class Server(BaseHTTPRequestHandler):
    """Serves `contents`. Each number in `cuts` ends one answer after that many bytes, as a lost connection does."""

    contents: dict[str, bytes] = {}
    cuts: list[int] = []
    asked: list[tuple[str, str | None]] = []
    ranges = True

    def do_GET(self):
        wanted = self.headers.get("Range")
        type(self).asked.append((self.path, wanted))
        body = self.contents.get(self.path)
        if body is None:
            return self.send_error(404)
        start = int(re.fullmatch(r"bytes=(\d+)-", wanted)[1]) if wanted and self.ranges else 0
        if wanted and self.ranges and start >= len(body):
            return self.send_error(416)
        self.send_response(206 if wanted and self.ranges else 200)
        self.send_header("Content-Length", str(len(body) - start))
        self.end_headers()
        self.wfile.write(body[start : start + self.cuts.pop(0)] if self.cuts else body[start:])
        self.close_connection = True

    def log_message(self, *_):
        pass


class Case(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.cache = Path(folder.name)

        archive = io.BytesIO()
        with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as contents:
            contents.writestr("letters.pth", LETTERS)
        Server.contents = {"/model/weights.bin": WEIGHTS, "/release/letters.zip": archive.getvalue()}
        Server.cuts, Server.asked, Server.ranges = [], [], True
        server = ThreadingHTTPServer(("127.0.0.1", 0), Server)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        self.addCleanup(server.server_close)
        self.addCleanup(server.shutdown)
        self.address = f"http://127.0.0.1:{server.server_port}"

        self.list = {
            "text-ai": [self.file("hub/weights.bin", WEIGHTS, "/model/weights.bin")],
            "id-ai": [self.file("letters/letters.pth", LETTERS, "/release/letters.zip", "letters.pth")],
        }
        self.weights = self.cache / "text-ai/hub/weights.bin"
        self.letters = self.cache / "id-ai/letters/letters.pth"
        for name, value in {"PAUSE_SECONDS": 0, "TRIES": 3, "BLOCK": 1000}.items():
            patch = mock.patch.object(models, name, value)
            patch.start()
            self.addCleanup(patch.stop)

    def file(self, path, content, url, member=None):
        return models.ModelFile(path, len(content), hashlib.sha256(content).hexdigest(), self.address + url, member)

    def run_quietly(self, work):
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = work()
        return code, out.getvalue(), err.getvalue()

    def fetch(self):
        return self.run_quietly(lambda: models.fetch(self.cache, self.list))

    def check(self, service):
        return self.run_quietly(lambda: models.check(service, self.cache / service, self.list))

    def left_over(self):
        return [path.name for path in self.cache.rglob("*.part")]


class FetchTests(Case):
    def test_an_empty_cache_gets_every_file(self):
        code, _, errors = self.fetch()

        self.assertEqual((0, ""), (code, errors))
        self.assertEqual(WEIGHTS, self.weights.read_bytes())
        self.assertEqual(LETTERS, self.letters.read_bytes())
        self.assertEqual([], self.left_over())

    def test_what_is_there_is_not_downloaded_again(self):
        self.fetch()
        Server.asked = []

        code, said, _ = self.fetch()

        self.assertEqual((0, []), (code, Server.asked))
        self.assertIn("text-ai: hub/weights.bin is there.", said)

    def test_only_the_file_that_was_changed_is_replaced(self):
        self.fetch()
        Server.asked = []
        self.weights.write_bytes(b"x" + WEIGHTS[1:])

        code, said, _ = self.fetch()

        self.assertEqual((0, [("/model/weights.bin", None)]), (code, Server.asked))
        self.assertIn("text-ai: hub/weights.bin has another checksum.", said)
        self.assertEqual(WEIGHTS, self.weights.read_bytes())

    def test_a_lost_connection_goes_on_where_it_stopped(self):
        Server.cuts = [3000, 4000]

        code, _, errors = self.fetch()

        self.assertEqual(0, code)
        self.assertEqual([None, "bytes=3000-", "bytes=7000-"], [wanted for path, wanted in Server.asked if "weights" in path])
        self.assertEqual(2, errors.count("the connection ended after"))
        self.assertEqual(WEIGHTS, self.weights.read_bytes())

    def test_an_interrupted_run_is_continued_by_the_next_one(self):
        self.weights.parent.mkdir(parents=True)
        self.weights.with_name("weights.bin.part").write_bytes(WEIGHTS[:5000])

        self.fetch()

        self.assertEqual(("/model/weights.bin", "bytes=5000-"), Server.asked[0])
        self.assertEqual(WEIGHTS, self.weights.read_bytes())

    def test_a_download_that_was_complete_already_is_used(self):
        self.weights.parent.mkdir(parents=True)
        self.weights.with_name("weights.bin.part").write_bytes(WEIGHTS)

        self.assertEqual(0, self.fetch()[0])
        self.assertEqual(WEIGHTS, self.weights.read_bytes())

    def test_a_server_that_cannot_continue_sends_everything_again(self):
        Server.ranges, Server.cuts = False, [3000]

        self.assertEqual(0, self.fetch()[0])
        self.assertEqual(WEIGHTS, self.weights.read_bytes())

    def test_a_file_with_another_checksum_is_never_kept(self):
        Server.contents["/model/weights.bin"] = b"x" + WEIGHTS[1:]

        code, said, errors = self.fetch()

        self.assertEqual(1, code)
        self.assertEqual(3, errors.count("the download has another checksum"))
        self.assertEqual(3, len(Server.asked))
        self.assertFalse(self.weights.exists())
        self.assertEqual([], self.left_over())
        self.assertNotIn("All models are there", said)

    def test_an_archive_that_is_broken_or_holds_something_else_is_refused(self):
        other = io.BytesIO()
        with zipfile.ZipFile(other, "w") as contents:
            contents.writestr("other.pth", LETTERS)
        good = Server.contents["/release/letters.zip"]
        damaged = good[:45] + bytes(byte ^ 0xFF for byte in good[45:60]) + good[60:]
        for content in (b"no archive", other.getvalue(), damaged):
            Server.contents["/release/letters.zip"] = content
            with self.subTest(content=content[:10]):
                self.assertEqual(1, self.fetch()[0])
                self.assertFalse(self.letters.exists())
                self.assertEqual([], self.left_over())

    def test_it_gives_up_after_its_tries_and_says_what_to_do(self):
        del Server.contents["/model/weights.bin"]

        code, _, errors = self.fetch()

        self.assertEqual(1, code)
        self.assertIn("try 3 of 3 failed: HTTP Error 404", errors)
        self.assertIn("Run this step again", errors)


class CheckTests(Case):
    def test_a_complete_cache_is_accepted(self):
        self.fetch()

        code, said, errors = self.check("text-ai")

        self.assertEqual((0, ""), (code, errors))
        self.assertIn("text-ai: all 1 files of its models are there and unchanged.", said)

    def test_a_missing_or_changed_file_stops_the_service_with_the_reason(self):
        self.fetch()
        cases = {
            "is missing": self.weights.unlink,
            "has 3 bytes instead of 10240": lambda: self.weights.write_bytes(b"abc"),
            "has another checksum": lambda: self.weights.write_bytes(b"x" + WEIGHTS[1:]),
        }
        for reason, change in cases.items():
            with self.subTest(reason):
                change()

                code, _, errors = self.check("text-ai")

                self.assertEqual(1, code)
                self.assertIn(f"hub/weights.bin {reason}\n", errors)
                self.assertIn("docker compose --profile ai run --rm ai-models", errors)
                self.assertEqual(0, self.check("id-ai")[0])


class ListTests(unittest.TestCase):
    """models.json itself, and what the services ask for."""

    def test_every_file_has_a_fixed_version_and_a_checksum(self):
        for service, files in models.read_list().items():
            for file in files:
                with self.subTest(service=service, file=file.path):
                    self.assertRegex(file.sha256, r"\A[0-9a-f]{64}\Z")
                    self.assertGreater(file.size, 0)
                    self.assertRegex(file.url, r"\Ahttps://(huggingface\.co/.+/resolve/[0-9a-f]{40}/|github\.com/.+/releases/download/)")
                    self.assertNotIn("..", file.path)
                    if "/snapshots/" in file.path:
                        self.assertEqual(re.search(r"/snapshots/(\w+)/", file.path)[1], re.search(r"/resolve/(\w+)/", file.url)[1])

    def test_the_services_load_the_versions_in_the_list(self):
        for service, folder, setting in (("text-ai", "text-service", "MODEL_REVISION"), ("id-ai", "id-service", "MODEL_REVISION")):
            with self.subTest(service):
                config = (models.LIST.parents[1] / folder / "app/config.py").read_text("utf-8")
                revision = re.search(rf'^{setting} = "([0-9a-f]{{40}})"$', config, re.M)[1]
                self.assertTrue(any(f"/snapshots/{revision}/" in file.path for file in models.read_list()[service]))

    def test_the_list_names_both_services(self):
        self.assertEqual({"text-ai", "id-ai"}, set(json.loads(models.LIST.read_text("utf-8"))))


if __name__ == "__main__":
    unittest.main()
