from __future__ import annotations

import os
import uuid

import pytest
from fastapi.testclient import TestClient

from app import main
from app.config import MODEL_REVISION, Settings
from app.schemas import RecommendRequest
from app.tasks import DEFAULT_DESCRIPTIONS, TextAi, filler_reasons
from tests.conftest import challenge


# ---------- classify ----------
def test_classify_returns_at_most_three_categories_best_first(ai):
    result = ai.classify(challenge(categories=["Computer Science", "Software Engineering", "Pharmacy", "Law", "Marketing", "Nursing"]))
    assert 1 <= len(result["categories"]) <= 3
    scores = [c["score"] for c in result["categories"]]
    assert scores == sorted(scores, reverse=True)


def test_classify_uses_new_categories_by_name(ai):
    result = ai.classify(challenge(title="Inventory web app", categories=["Inventory Systems", "Poetry"]))
    assert result["categories"][0]["name"] == "Inventory Systems"


def test_after_the_start_a_challenge_does_not_wait_for_the_categories(ai, monkeypatch):
    ai.prepare()
    embedded = []
    embed = ai.embedder.embed
    monkeypatch.setattr(ai.embedder, "embed", lambda texts, kind: embedded.extend(texts) or embed(texts, kind))

    ai.classify(challenge(categories=list(DEFAULT_DESCRIPTIONS)))

    assert len(embedded) == 3  # only the challenge's own texts


def test_the_service_prepares_the_categories_before_it_answers(settings, monkeypatch):
    prepared = []
    monkeypatch.setattr(main, "E5Embedder", lambda name, device, revision: None)
    monkeypatch.setattr(TextAi, "prepare", lambda self: prepared.append(self))

    assert prepared == [main.build(settings)]


def test_the_model_has_a_fixed_version_unless_another_one_is_set(monkeypatch):
    for name in ("TEXT_AI_MODEL", "TEXT_AI_MODEL_REVISION"):
        monkeypatch.delenv(name, raising=False)
    assert Settings.from_env().model_revision == MODEL_REVISION

    monkeypatch.setenv("TEXT_AI_MODEL", "example/another-model")
    assert Settings.from_env().model_revision is None

    monkeypatch.setenv("TEXT_AI_MODEL_REVISION", "v2")
    assert Settings.from_env().model_revision == "v2"


def test_classify_stores_the_vector_and_categories(ai):
    c = challenge()
    ai.classify(c)
    stored = ai.store.get_many([str(c.challengeId)])[str(c.challengeId)]
    assert stored.vector.shape == (256,) and stored.categories


def test_unclear_when_nothing_matches(ai, settings):
    result = ai.classify(challenge(title="Zzz", description="Qqq www", deliverables=["Yyy"], skills=[], categories=["Pharmacy"]))
    assert result["unclear"] is True


# ---------- quality ----------
def test_good_challenge_is_ok(ai):
    result = ai.quality(challenge())
    assert result["level"] == "ok" and result["score"] == 1.0 and result["reasons"] == []


def _copy_of(original, **kwargs):
    return challenge(title=original.title, description=original.description, deliverables=original.deliverables, **kwargs)


def test_copy_of_an_open_challenge_of_the_same_organization_is_low_effort(ai):
    original = challenge(organizationId=7)
    ai.classify(original)
    result = ai.quality(_copy_of(original, organizationId=7, openChallengeIds=[original.challengeId]))
    assert result["level"] == "low_effort" and any("open challenge of your organization" in r for r in result["reasons"])
    assert result["adminNotes"] == []


def test_copy_of_a_closed_draft_or_blocked_challenge_is_allowed(ai):
    # The backend lists only the organization's challenges that are Open now; the original is not among them.
    original = challenge(organizationId=7)
    ai.classify(original)
    result = ai.quality(_copy_of(original, organizationId=7, openChallengeIds=[]))
    assert result["level"] == "ok" and result["adminNotes"] == []


def test_copy_of_another_organizations_challenge_only_notes_it_for_admins(ai):
    original = challenge(organizationId=7)
    ai.classify(original)
    result = ai.quality(_copy_of(original, organizationId=8, openChallengeIds=[]))
    assert result["level"] == "ok" and result["reasons"] == []
    assert result["adminNotes"] == [f"Nearly identical to challenge {original.challengeId} of another organization."]


def test_editing_the_same_challenge_is_not_a_copy(ai):
    c = challenge(organizationId=7)
    ai.classify(c)
    result = ai.quality(challenge(challengeId=c.challengeId, organizationId=7, openChallengeIds=[c.challengeId]))
    assert result["level"] == "ok" and result["adminNotes"] == []


def test_store_keeps_the_organization_and_upgrades_old_files(tmp_path):
    import sqlite3

    import numpy as np

    from app.store import VectorStore

    path = tmp_path / "old.db"
    with sqlite3.connect(path) as db:  # a file from before D60, without organization_id
        db.execute("create table challenges (id text primary key, vector blob not null, categories text not null default '[]', updated_at text not null)")
    store = VectorStore(path)
    store.upsert("a", np.ones(4, dtype=np.float32), ["Law"], 3)
    store.upsert("a", np.ones(4, dtype=np.float32))  # a later quality check keeps categories and organization
    stored = store.get_many(["a"])["a"]
    assert stored.categories == ["Law"] and stored.organization_id == 3


def test_filler_text_is_low_effort(ai):
    description = "Lorem ipsum dolor sit amet, consectetur adipiscing elit, inventory web app with a database."
    result = ai.quality(challenge(description=description))
    assert result["level"] == "low_effort"


def test_repeated_words_are_filler():
    description = " ".join(["project"] * 30 + ["app"] * 20)
    assert filler_reasons(challenge(description=description))


def test_off_topic_description_is_a_warning(ai):
    result = ai.quality(challenge(title="Inventory web app", description="Write a poem about the sea and the moon at night for a poetry evening."))
    assert result["level"] == "warning" and any("title" in r for r in result["reasons"])


# ---------- recommend ----------
def test_recommend_ranks_by_profile_with_major_bonus(ai):
    web = challenge(title="Inventory web app", categories=["Software Engineering", "Pharmacy"])
    pharma = challenge(
        title="Drug interaction checker",
        description="Study drug interactions and dosage rules for clinical pharmacy and build a reference table for pharmacists.",
        deliverables=["Interaction table", "Dosage guide"],
        skills=["Pharmacology"],
        categories=["Software Engineering", "Pharmacy"],
    )
    ai.classify(web)
    ai.classify(pharma)
    unknown = uuid.uuid4()
    request = RecommendRequest(
        major="Pharmacy", skills=["Pharmacology"], categories=[], candidateChallengeIds=[unknown, web.challengeId, pharma.challengeId], limit=10
    )
    ranked = ai.recommend(request)["challengeIds"]
    assert ranked[0] == str(pharma.challengeId)
    assert ranked[-1] == str(unknown)  # no vector yet: after the ranked ones


def test_a_skill_of_the_student_moves_a_challenge_up(ai):
    # The same work twice, and only the skills differ (D102).
    translation, statistics = (
        challenge(title="Campus survey", categories=["Economics"], skills=[skill]) for skill in ("Arabic translation", "Statistics")
    )
    ai.classify(translation)
    ai.classify(statistics)
    ids = [translation.challengeId, statistics.challengeId]
    for skills, first in ((["Statistics"], statistics), (["Arabic translation"], translation)):
        request = RecommendRequest(major="Economics", skills=skills, categories=[], candidateChallengeIds=ids, limit=2)
        assert ai.recommend(request)["challengeIds"][0] == str(first.challengeId)


def test_recommend_without_a_profile_keeps_the_backend_order(ai):
    ids = [uuid.uuid4(), uuid.uuid4()]
    assert ai.recommend(RecommendRequest(candidateChallengeIds=ids, limit=1))["challengeIds"] == [str(ids[0])]


# ---------- API ----------
@pytest.fixture
def client(ai):
    from app.main import app

    app.state.ai = ai
    with TestClient(app) as test_client:
        yield test_client
    app.state.ai = None


def _body(c):
    return c.model_dump(mode="json")


def test_api_contract(client):
    c = challenge(categories=["Computer Science", "Software Engineering"])
    classify = client.post("/classify", json=_body(c)).json()
    assert set(classify) == {"categories", "unclear"} and {"name", "score"} <= set(classify["categories"][0])
    quality = client.post("/quality", json=_body(c)).json()
    assert quality["level"] in {"ok", "warning", "low_effort"} and 0 <= quality["score"] <= 1
    recommend = client.post(
        "/recommend", json={"major": "Software Engineering", "skills": [], "categories": [], "candidateChallengeIds": [str(c.challengeId)], "limit": 5}
    ).json()
    assert recommend == {"challengeIds": [str(c.challengeId)]}


def test_api_index_and_missing(client):
    known, unknown = challenge(), challenge()
    assert client.post("/index", json={"challenges": [_body(known)]}).json() == {"indexed": 1}
    missing = client.post("/index/missing", json={"challengeIds": [str(known.challengeId), str(unknown.challengeId)]}).json()
    assert missing == {"missing": [str(unknown.challengeId)]}
    assert client.get("/health").json()["challenges"] == 1


def test_api_accepts_the_backend_body_without_categories(client):
    body = _body(challenge())
    body.pop("categories")
    body["difficulty"] = None
    body["estimatedHours"] = None
    assert client.post("/quality", json=body).status_code == 200


# ---------- the real model (downloads about 1.1 GB on first run) ----------
pytestmark_model = pytest.mark.skipif(os.environ.get("TEXT_AI_MODEL_TESTS") != "1", reason="set TEXT_AI_MODEL_TESTS=1")


@pytest.mark.model
@pytestmark_model
def test_real_model_classifies_english_and_arabic():
    from pathlib import Path

    from app.config import Settings
    from app.embedder import E5Embedder
    from app.store import VectorStore
    from app.tasks import TextAi

    settings = Settings(database=Path(":memory:"))
    real = TextAi(E5Embedder(settings.model_name, revision=settings.model_revision), VectorStore(":memory:"), settings)
    english = real.classify(challenge(
        title="Medication reminder and drug interaction checker",
        description="Design a tool that warns pharmacists about dangerous drug interactions and dosage errors, using a "
        "database of medicines and clinical pharmacy guidelines.",
        deliverables=["Interaction rules", "Prototype"], skills=["Pharmacology"],
    ))
    arabic = real.classify(challenge(
        title="تصميم جسر مشاة",
        description="تصميم إنشائي لجسر مشاة فوق طريق رئيسي مع حساب الأحمال واختيار مواد البناء وإعداد المخططات.",
        deliverables=["مخططات إنشائية", "تقرير الأحمال"], skills=["تحليل إنشائي"],
    ))
    assert english["categories"][0]["name"] == "Pharmacy" and english["unclear"] is False
    assert arabic["categories"][0]["name"] == "Civil Engineering" and arabic["unclear"] is False
    marketing = real.classify(challenge(
        title="Instagram campaign for a coffee shop",
        description="Plan a three-month social media campaign to bring university students to our new coffee shop, with a "
        "content calendar, budget split and the numbers we should track.",
        deliverables=["Campaign plan", "Content calendar", "Sample posts"], skills=["Social media", "Copywriting"],
    ))
    assert [c["name"] for c in marketing["categories"]] == ["Marketing", "Media and Communication"]
    generic = real.classify(challenge(
        title="Help needed", description="We need help with a project for our company.", deliverables=["Results"], skills=[],
    ))
    assert generic["unclear"] is True
    vague = real.quality(challenge(
        title="Website", description="We need something good for our business. Make it nice and modern please.",
        deliverables=["Something we can use"], skills=[],
    ))
    assert vague["level"] == "warning"
