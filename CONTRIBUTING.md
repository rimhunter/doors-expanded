# Contributing

The mod builds from this repository with the .NET SDK: `dotnet build Source/ProjectHeron.csproj -p:GameVersion=1.7` produces the 1.7 load folder, and `-p:GameVersion=1.6` the 1.6 one. `Build.proj` builds both and also needs the shared test runner. `dotnet test --project Tests/DoorsExpanded.Tests` runs the unit tests. The in-game scenarios in `TestRunner/` need the shared test runner, a private dependency; the maintainers run them on every change.

Each change is listed with its date in `CHANGELOG.md`. A pull request adds its own line there. The def names, namespaces, classes, def classes, translation keys, save keys and Harmony id of the original are kept so that other mods and saved games that name them still work: `scripts/test-identity` fails when one of the names in `Tests/original-names.txt` is missing.

By contributing you agree that your change is licensed under the same terms as the rest of the mod: the MIT license (see `LICENSE`).

## Tools the scripts call

A CI job that runs a script must install what the script calls, and `scripts/test-ci-tools` fails the run, naming the job, the script and the tool, when a job runs a script that needs python3 and installs none. A new mod skeleton starts from this list. It is read from the scripts themselves; a script that calls another script needs that script's tools too.

| Script | Tools it calls |
| --- | --- |
| `scripts/package` | bash, the .NET SDK (`dotnet`, unless `--no-build`), cat, cp, dirname, find, mkdir, rm, sed, sort, xargs |
| `scripts/publish-github` | python3 (standard library only), git, `gh` |
| `scripts/run-all`, `scripts/run-scenarios`, `scripts/test-crash-report`, `scripts/test-map-determinism`, `scripts/test-runner-lifetime` | bash and the shared runner in `TestRunner/shared` (`git submodule update --init`); each also calls dirname |
| `scripts/test-package` | bash, find, grep, mktemp, cat, dirname, rm, and `scripts/package --no-build` |
| `scripts/test-ci-tools` | POSIX sh, awk, cat, cut, dirname, find, grep, iconv, mktemp, mv, readlink, rm, sed, sort, tr, wc; no python3 |
| `scripts/test-ci-tools-fixtures` | bash, basename, cat, cp, date, dirname, grep, head, mkdir, mktemp, rm, tr, and `scripts/test-ci-tools`; no python3 |
| `scripts/test-identity` | bash, python3 (standard library only), git (the `original-1.5` tag), grep, sed, xargs, sort, mktemp, cmp, cat, rm, dirname, the built load folders, `scripts/original_names.py`, `scripts/test-original-names` and `scripts/package --no-build` |
| `scripts/test-saved-settings` | bash, dirname, find, head, mktemp, basename, rm; it runs `scripts/run-scenarios`, so it needs the shared runner and a display |
| `scripts/test-translations` | python3 (standard library only), git (the `original-1.5` tag) |
| `scripts/test-original-names` | python3 (standard library only), `scripts/original_names.py` |

No unit test under `Tests/DoorsExpanded.Tests` runs a script, so the job that runs `dotnet test` needs no python3. `scripts/test-ci-tools` follows a `dotnet test` step into the C# sources of that test project and sees a script named as `"scripts/NAME"` or `"scripts", "NAME"`; a name passed to a helper is not seen, so list in this table every script a test runs.

What `scripts/test-ci-tools` does not see, with the count found in the three real repositories (Auto-Cut Blight, Raid Extension, Factional War at origin/main). Read these before trusting a pass:

- False negative, `python3.12 x` or any versioned name: 0 found.
- False negative, `xargs python3` or python3 anywhere but the start of a command: 0 found.
- False negative, a tool held in a variable (`"$PY" x`): 0 found.
- False negative, a script name a C# test builds at run time (`"scripts/" + name`): 1 found, in Auto-Cut Blight's packaging tests; none in this repository.
- False negative, install order inside a job (an install after the step that needs it): not checked, 0 known.
- False negative, workflows other than `ci.yml` (the release callers): not read.
- False negative, an install written any way but `apt-get`, `apt`, `apk`, `dnf` or `yum` with an `install` or `add` verb, or the `setup-python` action: 0 found.
- False positive, a job whose container image already ships python3: a `python:` image (block or one-line `container:` form) is handled, 0 found; any other image that ships it is reported as missing, 0 found.
- False positive, a C# test that writes a fake script with the name of a real one: 1 found, in Auto-Cut Blight (`"scripts/package"`); none in this repository.
- False positive, python3 at command position inside a heredoc body of another language: 0 found.
