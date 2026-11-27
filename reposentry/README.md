# RepoSentry

[![CI](https://github.com/oguzpaksoy/oguzpaksoy/actions/workflows/projects.yml/badge.svg)](https://github.com/oguzpaksoy/oguzpaksoy/actions/workflows/projects.yml)

**RepoSentry** is a small .NET CLI that gives reviewers a repeatable first-pass report for a repository. It checks for project signals that are easy to miss in LLM-generated changes: documentation, license, tests, CI, and a recognizable project manifest. Optional native checks can run supported test commands without invoking a shell.

## Quick start

```sh
dotnet run --project RepoSentry -- inspect .
dotnet run --project RepoSentry -- validate . --strict --json
```

Add `--run-checks` to run supported native commands (`dotnet test`, `go test ./...`, or `npm test`). Commands run with a three-minute timeout. The tool never installs packages and never modifies the inspected repository.

## Exit codes

- `0`: inspection completed; validation passed under the selected mode
- `1`: validation found a failed check, or a warning with `--strict`
- `2`: invalid command, arguments, or repository path

## Design notes

- Uses only the .NET 8 base class library; no NuGet dependencies
- Emits readable terminal output or machine-readable JSON
- Skips common generated directories and caps traversal at 10,000 files
- Treats missing project hygiene as warnings; `--strict` makes warnings actionable in CI

## Scope and limitations

This is a first-pass repository hygiene validator, not a code-quality oracle or security scanner. It does not evaluate model reasoning, inspect secrets, or prove that code is correct. Native checks are opt-in because they execute repository-defined build/test behavior.

## Roadmap

- Add policy files for project-specific required checks
- Produce GitHub Actions annotations and SARIF output
- Add deterministic checks for changed-file scope and patch size
- Add integration tests for traversal limits, JSON output, and process timeouts

## License

MIT
