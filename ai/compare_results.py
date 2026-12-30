"""Do the AI services still give the same results after an update of their packages (D131)?

Record the results with the old packages and with the new ones, then compare the two files:

    python compare_results.py record text ai/text-service before.json
    python compare_results.py record id ai/id-service before.json [folder with pictures of invented cards]
    python compare_results.py compare before.json after.json

"record" needs the packages of that service. It loads the models once more (about 2 GB of memory) and changes nothing: the
challenges are only in memory. In a running container of the staging site it goes in through standard input:

    docker exec -i talentbridge-staging-text-ai-1 python - record text /srv - < ai/compare_results.py > before.json

"compare" ends with 1 when an answer is different. The people, companies and cards are invented.
"""

from __future__ import annotations

import io
import json
import os
import sys
import time
import uuid
from pathlib import Path

WATER = 'نريد حلاً عملياً لمشكلة حقيقية في شبكة المياه: تتعطل المضخات فجأة وينقطع الماء عن أحياء كاملة، ولا يعرف الفنيون بالعطل إلا بعد اتصال السكان. لدينا قراءات من المضخات كل دقيقة خلال السنتين الماضيتين، ومعها سجل الأعطال.'
QUEUE = 'Our branches lose customers because the waiting time at the counters is long and nobody can say when it will be shorter. We have the ticket numbers and the times of two years from eight branches. The team builds a small tool that predicts the waiting time for the next hours and shows it on a simple page.'
CHALLENGES = [
    ('أداة تتوقع أعطال مضخات المياه قبل حدوثها', WATER, ['نموذج يعمل مع تعليمات تشغيله', 'تقرير قصير'], ['Python', 'Machine Learning'], 1),
    ('Shorter queues in our branches', QUEUE, ['A working prototype', 'A short report'], ['JavaScript', 'Data Analysis'], 2),
    ('Shorter queues in our branches', QUEUE + ' It also helps the manager plan the staff.', ['A working prototype', 'A short report'], ['JavaScript', 'Data Analysis'], 2),
    ('Predict waiting time at bank counters', QUEUE, ['A working prototype'], ['Python'], 3),
    ('حملة توعية بترشيد المياه في المدارس', 'نريد حملة لطلاب المدارس تشرح كيف يوفرون الماء في البيت والمدرسة، مع ملصقات ومقاطع قصيرة وخطة لنشرها خلال شهر، وطريقة بسيطة لقياس أثرها على استهلاك المدرسة قبل الحملة وبعدها.', ['خطة الحملة', 'ثلاثة ملصقات'], ['Marketing', 'Graphic Design'], 1),
    ('تخزين آمن للأدوية الحساسة للحرارة', 'تفقد الصيدليات الصغيرة أدوية ثمينة عندما تنقطع الكهرباء ليلاً. نريد طريقة رخيصة لمعرفة أن حرارة الثلاجة ارتفعت، وتنبيه الصيدلي في الوقت المناسب، مع تعليمات لما يجب فعله بكل دواء بعد الانقطاع.', ['نموذج أولي', 'دليل للصيدلي'], ['Pharmacology', 'Electronics'], 4),
    ('A contract checker for small companies', 'Small companies sign contracts that they do not fully understand. We want a checklist and a simple tool that marks unusual clauses about payment, liability and ending the contract, and explains in plain words what each of them means for the company.', ['A checklist', 'A demo with five contracts'], ['Contract law', 'Writing'], 5),
    ('Safer pipes for old buildings', 'Pipes in old buildings break because nobody knows how thin their walls have become. Design a small device that measures the wall from outside, and a plan for how a technician checks one building in a day.', ['A design', 'A test plan'], ['CAD', 'Materials'], 6),
    ('مدرسة تتنفس: تهوية طبيعية للصفوف', 'ترتفع الحرارة في صفوف المدارس من أيار إلى أيلول، ولا تكفي المراوح. نريد تصميماً للتهوية الطبيعية يناسب مبنى قائماً من طابقين، بكلفة قليلة ودون أعمال تعطل الدراسة، مع حساب الأثر المتوقع.', ['مخططات', 'حساب الكلفة'], ['AutoCAD', 'Architecture'], 7),
    ('Test', 'lorem ipsum dolor sit amet', ['Thing'], [], 8),
    ('A better website for our bakery', 'We bake bread and would like the moon to be green. Horses run quickly in the summer while the committee votes on the colour of the lake and the price of stamps in distant villages.', ['Source code of a web shop'], ['HTML'], 9)]
PROFILES = [("Computer Science", ["Python", "Data Analysis"], []), ("Civil Engineering", [], ["Architecture"]), ("Marketing", ["Graphic Design"], []), (None, ["Contract law"], [])]


def timed(result: dict, name: str, work):
    start = time.perf_counter()
    answer = work()
    result["seconds"][name] = round(time.perf_counter() - start, 2)
    return answer


def record_text(result: dict) -> None:
    from app.main import E5Embedder, Settings, TextAi, VectorStore
    from app.schemas import ChallengeText, RecommendRequest

    settings = Settings.from_env()
    ai = timed(result, "load", lambda: TextAi(E5Embedder(settings.model_name, settings.device, settings.model_revision), VectorStore(":memory:"), settings))
    timed(result, "prepare", ai.prepare)
    ids = [uuid.UUID(int=i + 1) for i in range(len(CHALLENGES))]
    items = [
        ChallengeText(challengeId=i, title=title, description=description, deliverables=deliverables, skills=skills, organizationId=owner, openChallengeIds=ids)
        for i, (title, description, deliverables, skills, owner) in zip(ids, CHALLENGES)
    ]
    for name, work in (("classify", ai.classify), ("quality", ai.quality)):
        for i, item in enumerate(items):
            result["answers"][f"{name} {i}"] = timed(result, f"{name} {i}", lambda: work(item))
    for major, skills, interests in PROFILES:
        request = RecommendRequest(major=major, skills=skills, categories=interests, candidateChallengeIds=ids)
        result["answers"][f"recommend {major}"] = [str(i) for i in timed(result, f"recommend {major}", lambda: ai.recommend(request))["challengeIds"]]
    result["numbers"]["vectors"] = ai.embedder.embed([f"{title}. {description}" for title, description, *_ in CHALLENGES], "passage").round(7).tolist()


def drawn_cards() -> dict[str, bytes]:
    from PIL import Image, ImageDraw, ImageFont

    cards = {}
    for name, lines in {"drawn 1": ("VALLEY UNIVERSITY", "STUDENT CARD", "Layla Haddad", "ID 20231234"), "drawn 2": ("HILL COLLEGE", "Omar Zaid", "Faculty of Science")}.items():
        image = Image.new("RGB", (1000, 640), (236, 241, 248))
        draw = ImageDraw.Draw(image)
        draw.rectangle((60, 160, 320, 480), fill=(150, 120, 100))
        for i, line in enumerate(lines):
            draw.text((370, 150 + i * 80), line, fill=(20, 30, 60), font=ImageFont.load_default(44))
        stream = io.BytesIO()
        image.save(stream, "PNG")
        cards[name] = stream.getvalue()
    return cards


def record_id(result: dict, folder: str | None) -> None:
    from app.main import Settings, build_analyzer

    analyzer = timed(result, "load", lambda: build_analyzer(Settings.from_env()))
    cards = {p.name: p.read_bytes() for p in sorted(Path(folder).iterdir())} if folder else drawn_cards()
    seen, predict = {}, analyzer.detector.predict
    if analyzer.reader is not None:  # ID_AI_OCR=false turns it off
        read = analyzer.reader.read
        analyzer.reader.read = lambda image: seen.setdefault("texts", read(image))
    analyzer.detector.predict = lambda crops: seen.setdefault("probabilities", predict(crops))
    for name, card in cards.items():
        seen.clear()
        answer = timed(result, name, lambda: analyzer.analyze(card, "Layla Haddad", "Valley University"))
        result["answers"][name] = {
            "suspicious": answer.suspicious, "score": round(answer.score, 4), "reasons": answer.reasons, "crops": answer.crop_scores,
            "read": [[t.text, t.left, t.top, t.right, t.bottom] for t in seen.get("texts", [])],
        }
        result["numbers"][name] = seen["probabilities"]
        result["numbers"][f"{name}, how sure of the texts"] = [t.confidence for t in seen.get("texts", [])]


def record(kind: str, service: str, out: str, folder: str | None = None) -> int:
    sys.path.insert(0, service)
    os.environ.setdefault("HF_HUB_OFFLINE", "1")
    import torch

    result = {"torch": torch.__version__, "processor": torch.backends.cpu.get_cpu_capability(), "seconds": {}, "answers": {}, "numbers": {}}
    if kind == "text":
        record_text(result)
    else:
        record_id(result, folder)
    text = json.dumps(result, ensure_ascii=False, indent=1)
    if out == "-":
        sys.stdout.reconfigure(encoding="utf-8")
        print(text)
    else:
        Path(out).write_text(text, encoding="utf-8")
    return 0


def differences(before, after, at: str = "") -> list[str]:
    if isinstance(before, dict) and isinstance(after, dict):
        return [d for key in sorted(before.keys() | after.keys()) for d in differences(before.get(key), after.get(key), f"{at}/{key}")]
    if isinstance(before, list) and isinstance(after, list) and len(before) == len(after):
        return [d for i, (x, y) in enumerate(zip(before, after)) for d in differences(x, y, f"{at}/{i}")]
    return [] if before == after else [f"{at}: {before} -> {after}"]


def flat(numbers) -> list[float]:
    return [x for n in numbers for x in flat(n)] if isinstance(numbers, list) else [numbers]


def compare(first: str, second: str) -> int:
    before, after = (json.loads(Path(p).read_text(encoding="utf-8")) for p in (first, second))
    for name, result in (("before", before), ("after", after)):
        work = {k: s for k, s in result["seconds"].items() if k not in ("load", "prepare")}
        print(f"{name}: PyTorch {result['torch']}, processor {result['processor']}, slowest answer {max(work.values())} s, average {sum(work.values()) / len(work):.2f} s")
    found = differences(before["answers"], after["answers"])
    print(f"{len(before['answers'])} answers, {len(found)} differences", *found[:40], sep="\n   " if found else "")
    for name, numbers in before["numbers"].items():
        x, y = flat(numbers), flat(after["numbers"].get(name, []))
        print(f"   {name}: largest difference {max((abs(a - b) for a, b in zip(x, y)), default=0):.1e}" if len(x) == len(y) else f"   {name}: {len(x)} numbers before, {len(y)} after")
    return 1 if found else 0


if __name__ == "__main__":
    command, *rest = sys.argv[1:]
    sys.exit({"record": record, "compare": compare}[command](*rest))
