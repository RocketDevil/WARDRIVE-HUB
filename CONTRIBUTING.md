# Contributing

Thanks for taking the time. Short version - the long one is in the
[README](README.md#contributing-issues-and-bug-reports).

## Issues

* **Bug:** use the *Bug report* template. Include the hub version (Settings ->
  Version & Updates), your OS, what you did, what you expected, what happened,
  and the relevant log excerpt.
* **Feature:** use the *Feature request* template. Describe the problem, not
  only the solution.
* **Never** paste API keys, tokens or credentials. Redact them in log
  excerpts.
* Security problems: no public issue - contact the maintainer directly.

## Pull requests

1. Fork, branch, keep the existing style (two-space indent, no external
   packages, no new NuGet dependencies).
2. Check your change:

```
dotnet build -c Release
GET /api/selftest/adsb     # must stay 7/7
```

3. One topic per pull request. Describe what changed and how you tested it.

### What belongs where

| Topic | Place |
|---|---|
| New upload service | `Services/TargetRegistry.cs` + `TargetUploader.cs` |
| New parser format | `Services/CsvParser.cs` / `AdsbParser.cs` + a fixture in `wardrive-hub/tests/fixtures/` |
| UI | `wardrive-hub/wwwroot/` |
| Translations | `wardrive-hub/wwwroot/js/i18n.js`, `wardrive-flasher/i18n.js` |
| Flasher | `wardrive-flasher/` (self-contained page, no build step) |

## Adding an upload service

Open an issue first with the target name, API documentation, the payload format
and the limits. Then implement it as a `TargetSpec` in `TargetRegistry.cs` - the
upload, the credential handling and the "Test" button come for free.
