# Contributing

Small changes with one purpose are the easiest to review.

## What you need

- The .NET 11 SDK
- Node.js 22 or newer, for the page in `web`

## Check your change

GitHub runs these on every push and pull request, see `.github/workflows/test.yml`. Run them from the main folder before you send a change.

```bash
dotnet format whitespace --verify-no-changes --folder .
dotnet test tests/Agent.Tests -c Release
dotnet run --project src/Agent.Server -- measure ../../results/attacks.json
git diff --exit-code results
cd web
npm ci --ignore-scripts
npm run site -- --check
npm test
npm run build
```

- `dotnet format whitespace --verify-no-changes --folder .` fails when a file is not formatted. Without `--verify-no-changes` it formats the files.
- The `measure` command writes `results/attacks.json` again, and `git diff --exit-code results` fails when the file changed. The tests check the same file.
- `npm run site -- --check` fails when the documentation pages are out of date. They are built from `README.md` and `docs/DOCUMENTATION.md`.

## Tests

- The tests need no key, no secret and no network. Keep it that way.
- Name a test as a sentence that says what must hold, such as `The_daily_total_can_be_reached_exactly_but_not_passed`.

## What a change starts on `main`

A change under `src`, `web`, `results`, `site` or `docs`, or to `README.md`, publishes the site again.

## Style

- Plain, short sentences in text, comments and commit messages
- British spelling, as in "licence"
- C# lines of at most 120 characters. See `.editorconfig`

## Security problems

Do not open a public issue. See [SECURITY.md](SECURITY.md).
