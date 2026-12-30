# TalentBridge text AI service

The service reads the text of a challenge and does three things (decisions D34, D38, D58, D60):

- It suggests categories for the challenge.
- It flags low-quality challenges, such as copies or vague ones.
- It recommends challenges to students.

It only advises. The backend's own rules decide, and people can override the service.

## How it works

The service uses [`intfloat/multilingual-e5-base`](https://huggingface.co/intfloat/multilingual-e5-base) through sentence-transformers. The model reads English and Arabic. Texts are embedded with E5's `query:` and `passage:` prefixes.

### Classify

- **What is compared:** the challenge is compared with a description of each category. The category names come from the backend; the English and Arabic descriptions come from `app/categories.json`.
- **Two texts:** the full challenge text, and the "work" text (title, deliverables and skills, weighted 0.4). The work text pulls a software project for a clinic towards Software Engineering rather than Medicine.
- **Relative scores:** E5 similarities sit in a narrow band (about 0.78–0.86), so each category is judged by how far it stands above the others (a z-score).
- **Unclear:** if the best category does not stand out (z below 2.0), the challenge is unclear and the poster chooses. The service still returns its top three suggestions.
- **Answer:** otherwise the service returns the best category plus up to two runners-up that also stand out (z of 1.8 or more).
- **Stored:** the challenge's vector is kept with the returned categories and the posting organization.

### Quality

- **Copies (D60):** a challenge is `low_effort` when it is at least `TEXT_AI_DUPLICATE_AT` similar to one of the challenges in `openChallengeIds`. The backend sends there the same organization's other challenges that are open now. So re-running a closed challenge, or fixing a blocked one, is allowed, and a challenge is never compared with itself.
- **Other organizations:** a near match with another organization's stored challenge never blocks. It is answered in `adminNotes`, which the backend shows to Admins only.
- **Filler:** placeholder text, keyboard mashing, long runs of one character, or a description of 40+ words with under 35% distinct words make the challenge `low_effort`.
- **Vagueness:** a description far from its title (`TEXT_AI_VAGUE_BELOW`), or deliverables far from the description (`TEXT_AI_DELIVERABLES_BELOW`), give a `warning` that does not block.

### Recommend

- The student's major, skills and past categories are compared with the backend's candidate challenges.
- A challenge gets a bonus when its categories include the student's major or past categories.
- Candidates the service has not seen yet are added at the end, in the backend's order.

### Vector store

- **Where:** vectors are kept in SQLite (`data/vectors.db`, not committed), with each challenge's categories and organization. An older file gets the organization column on first start.
- **Re-sync:** the backend's `AiIndexSync` asks the service which published challenges are missing (`/index/missing`) and sends their text (`/index`). It runs 30 s after startup, every 6 hours, and when an Admin calls `POST /api/ai/index-sync`. So a lost store fills itself again.

## API

| Method | Path | Body | Answer |
|---|---|---|---|
| GET | `/health` | | `{ status, model, challenges }` (number of stored vectors) |
| POST | `/classify` | challenge text, `organizationId`, optional `categories` | `{ categories: [{name, score}], unclear }` |
| POST | `/quality` | challenge text, `organizationId`, `openChallengeIds` | `{ score, level, reasons[], adminNotes[] }` |
| POST | `/recommend` | `{ major, skills[], categories[], candidateChallengeIds[], limit }` | `{ challengeIds[] }` |
| POST | `/index/missing` | `{ challengeIds[] }` (at most 5000) | `{ missing[] }` |
| POST | `/index` | `{ challenges[] }` (at most 200) | `{ indexed }` |

`level` is `ok`, `warning` or `low_effort`. Only `low_effort` blocks a challenge.

## Run

The service needs Python 3.12 and runs on CPU. Once loaded it uses about 2.2 GB of memory.

```bash
python -m venv .venv
.venv/Scripts/python -m pip install -r requirements-dev.txt     # Linux/macOS: .venv/bin/python
.venv/Scripts/python -m uvicorn app.main:app --port 8765
```

On its first start outside Docker the service downloads the model, about 1.1 GB, in the fixed version that `app/config.py` names. At every start it computes the vectors of the usual categories before it answers `/health`, so that the first challenge does not wait for them (22 s on the staging VM's old processor).

To point the backend at the service, set `Ai:BaseUrl` to `http://localhost:8765`. If the service is unavailable, the backend goes on with its deterministic rules only (D38).

## Settings (environment variables)

| Variable | Default | Meaning |
|---|---|---|
| `TEXT_AI_MODEL` | intfloat/multilingual-e5-base | Embedding model (outside Docker; in Docker it is the one in `ai/models/models.json`) |
| `TEXT_AI_MODEL_REVISION` | the fixed version; for another model its latest | Hugging Face version of the model |
| `TEXT_AI_DEVICE` | cpu | Torch device |
| `TEXT_AI_DB` | data/vectors.db | SQLite vector store |
| `TEXT_AI_UNCLEAR_Z` | 2.0 | Best category's z-score below this is unclear |
| `TEXT_AI_RELATED_Z` | 1.8 | A runner-up category is kept from this z-score |
| `TEXT_AI_MAX_CATEGORIES` | 3 | Most categories returned |
| `TEXT_AI_WORK_WEIGHT` | 0.4 | Weight of the title, deliverables and skills text |
| `TEXT_AI_UNCLEAR_BELOW` | 0.80 | With fewer than 5 categories: best similarity below this is unclear |
| `TEXT_AI_DUPLICATE_AT` | 0.95 | Similarity that counts as a copy |
| `TEXT_AI_VAGUE_BELOW` | 0.83 | Title-to-description similarity below this is vague |
| `TEXT_AI_DELIVERABLES_BELOW` | 0.75 | Description-to-deliverables similarity below this warns |
| `TEXT_AI_MAJOR_BONUS` / `TEXT_AI_CATEGORY_BONUS` | 0.15 / 0.05 | Recommendation bonuses |

## Calibration (17 Dec 2026)

The values were set with 17 realistic challenges in English and Arabic across 14 fields, plus unclear, vague, mismatched, filler, copied and related-but-different challenges.

| Measure | Result |
|---|---|
| Right field first | 14 of 17 |
| Right field in the top three | 15 of 17 |
| Unclear vs clear | Clear z ≥ 2.14, unclear z ≤ 1.89 |
| Copies | Near copy 0.997; related or good challenges 0.80–0.92 |
| Vague or off-topic title | Vague 0.817 and off-topic 0.757; good challenges 0.850 and up |
| Description vs deliverables | Does not separate (a mismatch 0.771; good challenges down to 0.771), so it only warns on extreme cases |

**Known weakness:** software built for one sector (a clinic booking app, a school attendance system) can be classified under that sector rather than Software Engineering. The posting organization or an Admin can correct a challenge's categories (`PUT /api/challenges/{id}/categories`).

The planned trained classifier (*TalentBridge AI Model*, section 5) needs labelled challenges, which real use will provide. Re-check these values once real challenges exist.

## Tests

```bash
.venv/Scripts/python -m pytest                           # fast: bag-of-words stand-in model
TEXT_AI_MODEL_TESTS=1 .venv/Scripts/python -m pytest     # also loads the real model
```

After an update of the packages, `ai/compare_results.py` says whether the results are still the same (D131): record them with the old packages and with the new ones, then compare the two files. How to do it is at the top of the file.

## Docker

The `Dockerfile` here builds a CPU-only image (Python 3.12 slim, non-root user) that serves on port 8765. The model cache (`/cache`) and the challenge vectors (`/data`, `TEXT_AI_DB`) are volumes. The step `ai-models` puts the model files into that volume beforehand (`ai/models`, D111). The container downloads nothing and has no internet access: before it starts it compares the files with their checksums, and stops with the reason when one is missing or was changed. Comparing and loading them takes minutes on an old processor, so the health check allows up to 10 minutes before it counts. From the repository root it runs as the `text-ai` service of `docker-compose.yml`, only with the `ai` or `text-ai` profile (`docker compose --profile text-ai up -d text-ai`); the backend reaches it at `http://text-ai:8765` (see `backend/Readme.md`, "Docker"). It has no published port.
