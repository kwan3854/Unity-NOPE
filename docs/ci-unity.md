# Unity CI Setup (`unity-tests.yml`)

This repository includes `.github/workflows/unity-tests.yml` to run the Unity-NOPE functional test suite on:

- **Mono (EditMode + PlayMode)** across three Unity streams:
  - `2022.3.62f2` (minimum supported version in `Packages/Unity-NOPE/package.json`)
  - `6000.0.85f2` (Unity 6000.0 LTS, matching `ProjectSettings/ProjectVersion.txt`)
  - `6000.6.12f1` (latest Unity 6000.x)
- **IL2CPP (Standalone Linux Player)** on `6000.0.85f2` using the `unityci/editor:ubuntu-6000.0.85f2-linux-il2cpp-4` container image, `game-ci/unity-test-runner`'s `testMode: standalone`, and NOPE's `-nopeScriptingBackend IL2CPP` build modifier.

When Unity license secrets are not configured in GitHub Actions (or on pull requests from forks where secrets are unavailable), the `unity-credentials` gate job succeeds with a visible notice and skips the Unity jobs cleanly.

---

## Enabling Unity CI with a Personal License

Unity Personal licenses require a one-time manual activation file (`.ulf`) stored as a GitHub Actions secret (`UNITY_LICENSE`), alongside `UNITY_EMAIL` and `UNITY_PASSWORD`.

### Step 1: Generate a manual activation request file (`.alf`)

Run the GameCI request-activation workflow or generate the `.alf` locally inside Docker using the same base image version:

```sh
docker run --rm -it \
  -v "$(pwd):/workspace" \
  -w /workspace \
  unityci/editor:ubuntu-6000.0.85f2-base-4 \
  unity-editor -batchmode -nographics -createManualActivationFile -logfile /dev/stdout
```

> **Note:** On Apple Silicon (arm64) Macs, add `--platform linux/amd64` to the `docker run` command because `unityci/editor` images are `linux/amd64`. Also note that Unity normally exits with code `1` even when `.alf` file generation succeeds—check your current working directory (`ls *.alf`) to verify the file was created.

Alternatively, follow GameCI's [Personal License activation workflow](https://game.ci/docs/github/activation#personal-license) using `game-ci/unity-request-activation-file`.

This creates a file named `Unity_v6000.0.85f2.alf` (or similar).

### Step 2: Obtain the signed `.ulf` license file

1. Visit <https://license.unity3d.com/manual> and sign in with your Unity ID.
2. Upload the `.alf` file generated in Step 1.
3. Choose **Unity Personal Edition** and answer the eligibility prompt.
4. Download the resulting `Unity_v6000.x.ulf` file.

### Step 3: Add Repository Secrets in GitHub

In your GitHub repository go to **Settings → Secrets and variables → Actions → New repository secret** and add:

| Secret | Value |
|---|---|
| `UNITY_LICENSE` | The **entire XML contents** of the downloaded `.ulf` file |
| `UNITY_EMAIL` | Your Unity ID email address |
| `UNITY_PASSWORD` | Your Unity ID password |

> **Using Unity Pro / Plus / Enterprise instead?**
> You can omit `UNITY_LICENSE` and provide `UNITY_SERIAL` (in `XX-XXXX-XXXX-XXXX-XXXX-XXXX` format) along with `UNITY_EMAIL` and `UNITY_PASSWORD`.

### Step 4: Verify the Workflow

Trigger **Actions → Unity Runtime Tests (Mono & IL2CPP) → Run workflow** on `develop`. Confirm that:

1. `Check Unity license secrets` reports credentials detected.
2. All three Mono matrix jobs (`2022.3.62f2`, `6000.0.85f2`, `6000.6.12f1`) and `IL2CPP (Linux Standalone Player)` execute and upload NUnit 3 XML artifacts. Note that until issue #54 (unobserved `UniTask` exceptions in existing async tests) is resolved, the IL2CPP test step (`id: il2cpp`) sets `continue-on-error: true` and runs `scripts/ci/classify-il2cpp-failure` on failure: it downgrades the failure to a `::warning::` annotation **only** when `standalone-results.xml` exists, parses cleanly with `total > 0` and `failed > 0`, and every failure matches a known #54 signature; build, activation, infrastructure, zero-test, or non-#54 regression failures still fail the job with `::error::`. Also note that the `2022.3.62f2` and Linux IL2CPP CI legs will be exercised for the first time once secrets are added.

---

## Local Testing Commands

Local runner scripts exercise Mono (`6000.0.85f2`), macOS/Linux IL2CPP standalone players (`6000.0.85f2`), and Unity 7 CoreCLR (`7000.0.0a23`) directly without Docker (whereas CI covers Linux Mono across `2022.3`/`6000.0`/`6000.6` and Linux IL2CPP):

```sh
# Mono (EditMode + PlayMode in Unity 6000.0 LTS Editor)
./scripts/test-mono

# Include comparison benchmarks in EditMode
./scripts/test-mono --include-benchmarks

# IL2CPP (headless standalone player build + execution)
./scripts/test-il2cpp

# CoreCLR (Unity 7 alpha Editor PlayMode + Standalone Player, isolated in Builds/Unity7Project/)
./scripts/test-coreclr

# Opt out of release C# optimization (-releaseCodeOptimization / -optimize+) when debugging
./scripts/test-mono --debug-code
./scripts/test-il2cpp --debug-code
./scripts/test-coreclr --debug-code

# Compile & run with NOPE_AWAITABLE instead of NOPE_UNITASK
./scripts/test-mono --awaitable
./scripts/test-il2cpp --awaitable
./scripts/test-coreclr --awaitable
```

All scripts pass `-releaseCodeOptimization` (and add `-optimize+` to Standalone compiler arguments during standalone test player builds) by default so allocation and JIT/AOT tests run on Release-compiled IL (pass `--debug-code` to opt out). All scripts return a non-zero exit code on any build, runtime-verification, timeout, or test failure.

### Stable NUnit XML Result Paths

Every script writes its NUnit 3 XML report to a stable path under `TestResults/` (gitignored, overridable via `--results-dir`) so downstream gates such as the test-set equality gate (#73) can compare executed test names per target and flavor against `dotnet test`:

| Target / Script | Flavor (default `NOPE_UNITASK`) | `--awaitable` (`NOPE_AWAITABLE`) |
|---|---|---|
| Mono EditMode (`scripts/test-mono`) | `TestResults/mono-editmode.xml` | `TestResults/mono-editmode-nope_awaitable.xml` |
| Mono PlayMode (`scripts/test-mono`) | `TestResults/mono-playmode.xml` | `TestResults/mono-playmode-nope_awaitable.xml` |
| IL2CPP Standalone Player (`scripts/test-il2cpp`) | `TestResults/il2cpp-standalone.xml` | `TestResults/il2cpp-standalone-nope_awaitable.xml` |
| Mono Standalone Player (`scripts/test-il2cpp --backend Mono2x`) | `TestResults/mono2x-standalone.xml` | `TestResults/mono2x-standalone-nope_awaitable.xml` |
| Unity 7 CoreCLR Editor PlayMode (`scripts/test-coreclr`) | `TestResults/coreclr-playmode.xml` | `TestResults/coreclr-playmode-nope_awaitable.xml` |
| Unity 7 CoreCLR Standalone Player (`scripts/test-coreclr`) | `TestResults/coreclr-standalone-coreclr.xml` | `TestResults/coreclr-standalone-coreclr-nope_awaitable.xml` |
| Unity 7 IL2CPP Standalone Player (`scripts/test-coreclr --backend IL2CPP`) | `TestResults/coreclr-standalone-il2cpp.xml` | `TestResults/coreclr-standalone-il2cpp-nope_awaitable.xml` |

When `--defines <SYMBOLS>` is used, the filename suffix is `-<lowercase-symbols>` (with `;`/`,` normalized to `-`). `--debug-code` does not alter the XML path. Logs are written under `TestResults/logs/`.

---

## Notes on Unity 2022.3 Compatibility in CI

The development project at the repository root targets Unity 6 (`6000.0.85f2`), whose `Packages/manifest.json` references Unity 6-specific packages (such as URP `17.x`, `com.unity.multiplayer.center`, and `com.unity.ugui` `2.0.0`). Because `Packages/Unity-NOPE/package.json` declares `"unity": "2022.3"`, the `2022.3.62f2` CI job adjusts `Packages/manifest.json` in the ephemeral runner workspace before invoking Unity so the package and functional test suite are continuously verified against the minimum supported Unity version.

## Notes on Unity 7 CoreCLR in CI

GameCI does not yet publish official Docker images for Unity 7 alpha (`7000.0.0a*`). CoreCLR testing is therefore executed locally via `./scripts/test-coreclr` until official `unityci/editor` Unity 7 images become available, at which point a `coreclr` job can be added to `.github/workflows/unity-tests.yml`.
