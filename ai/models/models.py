"""The AI services' models as files with checksums (D111). models.json lists them, each from one fixed version.

    python models.py fetch /cache           downloads what is missing into /cache/text-ai and /cache/id-ai (the step
                                            "ai-models" in docker-compose.yml, which mounts both services' caches there)
    python models.py check text-ai /cache   before a service starts: are all its files there and unchanged?

The folders in models.json are those in which huggingface_hub and EasyOCR keep their files, so what a service downloaded
itself before D111 is used as it is. Only the standard library: the step's image holds nothing else.
"""

from __future__ import annotations

import hashlib
import http.client
import json
import os
import shutil
import sys
import time
import urllib.error
import urllib.request
import zipfile
import zlib
from collections.abc import Iterator
from contextlib import contextmanager
from dataclasses import dataclass
from pathlib import Path

try:
    import fcntl
except ImportError:  # Windows, where only the tests run
    fcntl = None

LIST = Path(__file__).with_name("models.json")
TRIES = 10
PAUSE_SECONDS = 5
# Without progress for this long, a connection counts as lost.
TIMEOUT_SECONDS = 60
BLOCK = 1024 * 1024


@dataclass(frozen=True)
class ModelFile:
    path: str  # inside a service's cache
    size: int
    sha256: str
    url: str
    member: str | None  # the file's name in the ZIP archive at the address, or None when the address is the file itself

    def problem(self, path: Path) -> str | None:
        """What is wrong with this copy of the file, or None."""
        if not path.is_file():
            return "is missing"
        size = path.stat().st_size
        if size != self.size:
            return f"has {size} bytes instead of {self.size}"
        with path.open("rb") as file:
            if hashlib.file_digest(file, "sha256").hexdigest() != self.sha256:
                return "has another checksum"
        return None


class WrongContent(Exception):
    """The download is complete, but it is not the file in models.json."""


# What a damaged or wrong archive leads to, besides WrongContent.
BROKEN_ARCHIVE = (zipfile.BadZipFile, zlib.error, EOFError, KeyError)


def read_list(path: Path = LIST) -> dict[str, list[ModelFile]]:
    return {
        service: [
            ModelFile(
                f"{source['folder']}/{file['path']}",
                file["size"],
                file["sha256"],
                f"{source['source']}/{file.get('zip', file['path'])}",
                file["path"] if "zip" in file else None,
            )
            for source in sources
            for file in source["files"]
        ]
        for service, sources in json.loads(path.read_text("utf-8")).items()
    }


def megabytes(size: int) -> str:
    return f"{size / 1_000_000:,.1f} MB"


def download(url: str, part: Path) -> None:
    """Gets the address into this file, from where an earlier try stopped."""
    have = part.stat().st_size if part.exists() else 0
    request = urllib.request.Request(url, headers={"Range": f"bytes={have}-"} if have else {})
    try:
        response = urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS)
    except urllib.error.HTTPError as error:
        if error.code == 416 and have:
            return  # nothing after what is here: it was complete already
        raise
    with response:
        if response.status != 206:
            have = 0  # the server sends everything again
        length = response.headers.get("Content-Length")
        total = have + int(length) if length else None
        said = have * 10 // total if total else 0
        with part.open("ab" if have else "wb") as file:
            while block := response.read(BLOCK):
                file.write(block)
                have += len(block)
                if total and have * 10 // total > said:
                    said = have * 10 // total
                    print(f"  {said * 10} % of {megabytes(total)}", flush=True)
    if total and have < total:
        raise ConnectionError(f"the connection ended after {megabytes(have)} of {megabytes(total)}")


def get(file: ModelFile, target: Path) -> None:
    """Downloads one file. It appears under its own name only when it is complete and its checksum is right."""
    target.parent.mkdir(parents=True, exist_ok=True)
    part = target.with_name(target.name + ".part")
    archive = target.with_name(target.name + ".zip.part")
    try:
        if file.member is None:
            download(file.url, part)
        else:
            download(file.url, archive)
            with zipfile.ZipFile(archive) as contents, contents.open(file.member) as member, part.open("wb") as unpacked:
                shutil.copyfileobj(member, unpacked, BLOCK)
        problem = file.problem(part)
        if problem:
            raise WrongContent(f"the download {problem}")
    except (WrongContent, *BROKEN_ARCHIVE):
        # Going on from here would never help, so the next try starts again.
        part.unlink(missing_ok=True)
        archive.unlink(missing_ok=True)
        raise
    os.replace(part, target)
    archive.unlink(missing_ok=True)


def get_with_tries(file: ModelFile, target: Path) -> bool:
    for attempt in range(1, TRIES + 1):
        try:
            get(file, target)
            return True
        except (OSError, http.client.HTTPException, WrongContent, *BROKEN_ARCHIVE) as error:
            print(f"  try {attempt} of {TRIES} failed: {error}", file=sys.stderr, flush=True)
        if attempt < TRIES:
            time.sleep(PAUSE_SECONDS)
    return False


@contextmanager
def only_one(folder: Path) -> Iterator[None]:
    """Two runs at the same time would write into the same files, so the second one waits."""
    folder.mkdir(parents=True, exist_ok=True)
    with (folder / ".lock").open("w") as lock:
        if fcntl:
            fcntl.flock(lock, fcntl.LOCK_EX)
        yield


def fetch(cache: Path, models: dict[str, list[ModelFile]]) -> int:
    for service, files in models.items():
        with only_one(cache / service):
            for file in files:
                target = cache / service / file.path
                problem = file.problem(target)
                if problem is None:
                    print(f"{service}: {file.path} is there.", flush=True)
                    continue
                print(f"{service}: {file.path} {problem}. Downloading {megabytes(file.size)} from {file.url}", flush=True)
                if not get_with_tries(file, target):
                    print("The models are not complete. Run this step again: it goes on where it stopped.", file=sys.stderr)
                    return 1
    print("All models are there, and every file has the right checksum.", flush=True)
    return 0


def check(service: str, cache: Path, models: dict[str, list[ModelFile]]) -> int:
    problems = [f"{file.path} {problem}" for file in models[service] if (problem := file.problem(cache / file.path))]
    if not problems:
        print(f"{service}: all {len(models[service])} files of its models are there and unchanged.", flush=True)
        return 0
    print(f"{service} does not start, because its models are not the ones in ai/models/models.json:", file=sys.stderr)
    for problem in problems:
        print(f"  {problem}", file=sys.stderr)
    print("This step downloads them: docker compose --profile ai run --rm ai-models", file=sys.stderr, flush=True)
    return 1


def main(arguments: list[str]) -> int:
    models = read_list()
    match arguments:
        case ["fetch", cache]:
            return fetch(Path(cache), models)
        case ["check", service, cache] if service in models:
            return check(service, Path(cache), models)
    print(__doc__, file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
