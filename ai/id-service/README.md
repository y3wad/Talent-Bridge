# TalentBridge ID verification AI service

This service checks the student ID photo that a student from a non-partner university uploads when applying to TalentBridge (decisions D53, D59). It returns a **suspicious** flag with reasons. A TalentBridge Admin always makes the final decision. The service never approves or rejects an application by itself.

## How it works

1. **Three crops, one detector.** The image is cut into three 384×384 crops:
   - the face (found with OpenCV's YuNet detector, whose small model ships in `app/models/`), at native resolution;
   - the text area (the window with the most OCR text, kept away from the face), at native resolution;
   - the whole card, resized.

   Each crop goes through [Community Forensics `commfor-model-384`](https://huggingface.co/OwensLab/commfor-model-384) (ViT-S/16, MIT licence, see `THIRD_PARTY_NOTICES.md`), which gives the probability that the image is generated or edited. The **score is the highest crop probability**.
2. **Deterministic checks**:
   - **MRZ**: ICAO 9303 TD1/TD2/TD3 check digits.
   - **Name and university**: compared with the applicant's data from the form (English and Arabic). A university's name may be in both languages ("الجامعة الأردنية - University of Jordan"): the words in a script that the card also has are compared, and one that is found is enough.
   - **PDF417 and QR barcodes**: cross-checked with the printed number and name (zxing-cpp).
   - **Metadata**: EXIF and PNG editor or generator tags, the IPTC "trained algorithmic media" marker, and C2PA manifests.
   - **Screen replay**: moiré in the frequency spectrum plus screen glare.
3. **Decision.** The image is suspicious when the score reaches `ID_AI_THRESHOLD`, or when any check raises a **hard** finding. Hard findings include a failed MRZ check digit, a clear name mismatch, a C2PA "AI generated" claim, and strong moiré together with glare. **Soft** findings are only listed as reasons for the Admin.

The applicant's name is used for the comparison and is never logged.

## API

| Method | Path | Body | Answer |
|---|---|---|---|
| GET | `/health` | | `{ status, detector, ocr }` |
| POST | `/verify-id` | multipart: `image` (required), `fullName`, `universityName` | `{ suspicious, score, reasons[], cropScores{} }` |

If the image cannot be read, the service answers 400. If it is too large, it answers 413.

## Run

The service needs Python 3.12 and runs on CPU. Once loaded it uses about 2.0 GB of memory.

**Use a processor with AVX2** (most since 2013 to 2015). Without it the text recognition cannot use its compressed model: one card took over 3 minutes on an old laptop processor instead of about 16 seconds. The service logs a warning then, and `ID_AI_OCR=false` turns the text recognition off.

```bash
python -m venv .venv
.venv/Scripts/python -m pip install -r requirements-dev.txt     # Linux/macOS: .venv/bin/python
.venv/Scripts/python -m uvicorn app.main:app --port 8766
```

On its first start outside Docker the service downloads the detector weights (about 90 MB, from Hugging Face, in the fixed version that `app/config.py` names) and the EasyOCR English and Arabic models.

To point the backend at the service, set `IdVerificationAi:BaseUrl` to `http://localhost:8766`. The backend waits up to 30 s for an answer. If the service is unavailable, the application is still accepted and the Admin reviews it without an AI result.

## Settings (environment variables)

| Variable | Default | Meaning |
|---|---|---|
| `ID_AI_THRESHOLD` | 0.5 | Crop score that marks the image suspicious |
| `ID_AI_DEVICE` | cpu | Torch device |
| `ID_AI_MODEL_REVISION` | the fixed version | Hugging Face version of the detector (outside Docker; in Docker it is the one in `ai/models/models.json`) |
| `ID_AI_OCR` | true | Turn OCR (and the checks that need it) on or off |
| `ID_AI_OCR_MAX_SIDE` | 1024 | OCR runs on a copy no larger than this |
| `ID_AI_MAX_IMAGE_BYTES` | 25 MB | Largest upload accepted |
| `ID_AI_MOIRE_SOFT` / `ID_AI_MOIRE_STRONG` | 12 / 20 | Moiré peak ratios for soft and strong findings |
| `ID_AI_GLARE_MIN` | 0.004 | Fraction of glare pixels that counts as screen glare |

The thresholds are **starting values**. Calibrate them with real, consented ID images before release.

## Tests

```bash
.venv/Scripts/python -m pytest                         # fast: fake detector and fake OCR
ID_AI_MODEL_TESTS=1 .venv/Scripts/python -m pytest     # also loads the real model and OCR
```

After an update of the packages, `ai/compare_results.py` says whether the results are still the same (D131): record them with the old packages and with the new ones, then compare the two files. How to do it is at the top of the file.

## Docker

The `Dockerfile` here builds a CPU-only image (Python 3.12 slim, non-root user) that serves on port 8766. The detector and EasyOCR model cache (`/cache`) is a volume; images are read in memory and never written to disk. The step `ai-models` puts the model files into that volume beforehand (`ai/models`, D111). The container downloads nothing and has no internet access: before it starts it compares the files with their checksums, and stops with the reason when one is missing or was changed. Comparing and loading them takes minutes on an old processor, so the health check allows up to 10 minutes before it counts. From the repository root it runs as the `id-ai` service of `docker-compose.yml`, only with the `ai` or `id-ai` profile (`docker compose --profile id-ai up -d id-ai`); the backend reaches it at `http://id-ai:8766` (see `backend/Readme.md`, "Docker"). It has no published port.
