# LLM Eval Go

[![CI](https://github.com/oguzpaksoy/oguzpaksoy/actions/workflows/projects.yml/badge.svg)](https://github.com/oguzpaksoy/oguzpaksoy/actions/workflows/projects.yml)

A dependency-free Go CLI for comparing LLM predictions with expected outputs from JSONL datasets. It reports exact match, JSON-normalized match, missing predictions, and invalid JSON outputs. The report is deterministic and suitable for CI gates.

## Run

```sh
go run ./cmd/llm-eval \
  -expected examples/expected.jsonl \
  -predictions examples/predictions.jsonl
```

Write a report and fail CI below a normalized match threshold:

```sh
go run ./cmd/llm-eval \
  -expected examples/expected.jsonl \
  -predictions examples/predictions.jsonl \
  -out report.json \
  -fail-below 0.65
```

Expected and prediction files are JSON Lines. Each line has a stable `id` and a JSON value under `expected` or `actual` respectively. Blank lines and lines beginning with `#` are ignored. Duplicate IDs and malformed records fail fast with file and line context.

## Metrics

- **Exact match:** byte-for-byte comparison of the JSON values
- **Normalized match:** compares JSON values after decoding and canonical re-encoding, so object key order and insignificant whitespace do not matter
- **Missing predictions:** expected IDs with no corresponding prediction
- **Invalid JSON outputs:** prediction values that are not valid JSON

The normalized metric is a structural baseline, not semantic similarity. It does not call an LLM or claim that two different natural-language answers mean the same thing.

## Design

- Standard library only; no API keys, network calls, or model-provider dependency
- Stable IDs keep results correctly paired when files have different order
- Machine-readable JSON output supports experiment tracking and CI
- Optional threshold returns a non-zero status when quality drops

## Roadmap

- Add precision/recall/F1 for labeled classification tasks
- Add per-category metrics and confidence intervals
- Add a versioned evaluator config and reproducibility metadata
- Add tests for malformed lines, duplicates, missing IDs, and normalization

## License

MIT
