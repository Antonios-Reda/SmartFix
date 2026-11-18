# ml-model — service classifier placeholder

This folder is **intentionally empty**: the SmartFix platform does not ship a trained
machine-learning model, training code or datasets. It documents the HTTP contract the
backend already implements so that a model can be plugged in later **without changing
the backend**.

## How the backend uses a classifier

`SmartFix.Application.Common.Interfaces.IServiceClassifier` turns a customer's problem
description into a *service category slug* (for example `plumbing`). The result is stored
in `AI_ANALYSES` and shown on the request page as a hint; it never selects a service on the
customer's behalf and it is **validated against the categories in the database** — a
prediction that does not match an active category is stored as "no match" with confidence 0.

The provider is selected with `Classifier:Provider` (env `CLASSIFIER_PROVIDER`):

| Value  | Implementation                               | Notes                                                        |
|--------|----------------------------------------------|--------------------------------------------------------------|
| `None` | `NullServiceClassifier`                      | Always "unavailable"; analysis is skipped, requests still work. |
| `Llm`  | `LlmServiceClassifier` (default)          | Uses Google Gemini through `GeminiClient`; needs `GEMINI_API_KEY`. Falls back to "unavailable" without a key or on errors. |
| `Ml`   | `MlServiceClassifier` → `HttpMlPredictionApi` | Calls the HTTP service described below at `Classifier:Ml:BaseUrl` (env `ML_SERVICE_URL`). |

Code: `backend/src/SmartFix.Infrastructure/Ai/Classifiers.cs`.

## HTTP contract the backend expects (`Ml` provider)

`POST {ML_SERVICE_URL}/predict`

Request body (JSON, UTF-8):

```json
{ "text": "الحنفية بتنقط من إمبارح والمياه بتتجمع تحت الحوض", "language": "ar" }
```

* `text` — the customer's description, already trimmed to the platform limit (≤ 2000 chars).
* `language` — `ar` or `en` (the customer's preferred language).

Successful response (`200 OK`, JSON):

```json
{ "category": "plumbing", "confidence": 0.91, "model_version": "2026-03-01" }
```

* `category` — **must be a category slug that exists in `SERVICE_CATEGORIES`** (`plumbing`, `electricity`, `ac-refrigeration`, `carpentry`, `painting`, `cleaning`, `appliances`, `other` in the seed data; the live list is `GET /api/catalog/services`).
  Unknown slugs are recorded as "no match".
* `confidence` — number in `[0, 1]`; values outside the range are clamped.
* `model_version` — free-form string stored with the analysis for traceability (optional).

Failure handling on the backend side:

* Non-2xx status, timeout (`Classifier:Ml:TimeoutSeconds`, default 10 s), network error or
  invalid JSON → the analysis is stored with status `Unavailable`; the request flow continues.
* The backend never sends personal data: only the description text and the language.

## Suggested shape of a future implementation (not included)

* Any stack that can serve the endpoint above (FastAPI/Flask + scikit-learn, a fine-tuned
  Arabic/English transformer, etc.).
* Train on *de-identified* request descriptions labelled with the category slug; evaluate with
  a held-out set and report per-category precision/recall before enabling `CLASSIFIER_PROVIDER=Ml`.
* Keep the service private to the backend network (it is called server-to-server only).

Until such a service exists, run with `CLASSIFIER_PROVIDER=Llm` (Gemini) or `None`.
