"""Runs in the ID AI's container: large pictures of the invented card, one after the other and two at once, for its peak memory."""
import io
import sys
import time
import urllib.request
import uuid
from concurrent.futures import ThreadPoolExecutor

from PIL import Image

card = Image.open(io.BytesIO(sys.stdin.buffer.read())).convert("RGB")


def check(size):
    picture = io.BytesIO()
    card.resize(size).save(picture, "JPEG", quality=92)
    line = uuid.uuid4().hex
    body = (f'--{line}\r\nContent-Disposition: form-data; name="fullName"\r\n\r\nHana Saleh\r\n'
            f'--{line}\r\nContent-Disposition: form-data; name="image"; filename="card.jpg"\r\nContent-Type: image/jpeg\r\n\r\n').encode() \
        + picture.getvalue() + f"\r\n--{line}--\r\n".encode()
    start = time.time()
    urllib.request.urlopen(urllib.request.Request(
        "http://127.0.0.1:8766/verify-id", body, {"Content-Type": f"multipart/form-data; boundary={line}"}), timeout=280).read()
    return f"{size[0]}x{size[1]} in {time.time() - start:.1f} s"


for size in ((1600, 1000), (4000, 3000)):
    print(check(size), flush=True)
with ThreadPoolExecutor(2) as both:
    print("two at once:", *both.map(check, [(4000, 3000)] * 2), sep=" | ", flush=True)
