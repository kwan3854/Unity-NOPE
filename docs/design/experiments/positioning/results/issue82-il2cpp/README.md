# #82 on the local IL2CPP players (PR #199)

The raw reports behind the IL2CPP figures of
[A-1, *Against hand-written `async UniTask`*](../../../../02-async-architecture.md#a-1-a-completed-source-still-pays-for-a-state-machine):
- the ratio to the hand-written pipeline (1.48× on Unity 6, 1.60× on Unity 7);
- the v1.6.0 column;
- the prototype column;
- the gap diagnosis.

These are **local runs, not CI evidence**: macOS arm64 (Apple M4 Max), with other agents working on the same machine. A
CI twin of the hand-written pipeline belongs to #86.

## Players

All players are IL2CPP, *Release* C++, Minimal stripping, macOS arm64, from the positioning harness's `both` variant:

```sh
cd docs/design/experiments/positioning/unity
./setup.sh 6000.0.85f2 && ./build.sh both il2cpp minimal 6000.0.85f2   # -> work/both/Build/il2cpp-minimal/Bench.app
./setup.sh 7000.0.0a23 && ./build.sh both il2cpp minimal 7000.0.0a23   # -> work-u7/both/Build/il2cpp-minimal/Bench.app
cp -R work/both/Build/il2cpp-minimal/Bench.app    "$PLAYERS/u6-<name>.app"
cp -R work-u7/both/Build/il2cpp-minimal/Bench.app "$PLAYERS/u7-<name>.app"
```

Each code state was built in its own throwaway worktree, with at most two Unity instances at a time.

| Player | Code | Series |
|---|---|---|
| `u6-head`, `u7-head` | 3ae486c, a merge of develop into c37d38f. Its runtime differs from cc4341e only in two comments | `review-round/` |
| `u6-v160`, `u7-v160` | the same worktree after `git checkout v1.6.0 -- Packages/Unity-NOPE/Runtime`, checked with `git diff --quiet v1.6.0 -- Packages/Unity-NOPE/Runtime` | `review-round/` |
| `u6-before`, `u7-before` | cc4341e plus [`diagnosis-rows.patch`](diagnosis-rows.patch) | `before-after/`, `group4-only/` |
| `u6-diag`, `u7-diag` | the same binaries as `u6-before` / `u7-before`, under their earlier name | `hybrids/` |
| `u6-after`, `u7-after` | the `before` worktree plus 8f06454's runtime change (`git diff cc4341e 8f06454 -- Packages/Unity-NOPE/Runtime \| git apply`). The runtime equals a6a558f's except one comment | `before-after/`, `group4-only/` |

[`diagnosis-rows.patch`](diagnosis-rows.patch) applies to `Scenarios/` at cc4341e and at a6a558f, and is not committed
to the harness. It adds the "D: …" rows of group 4: one prototype operator at a time in NOPE's pipeline, then NOPE,
the prototype and the baseline once more, to check row order. The harness labels NOPE's row "NOPE 1.4.1 on UniTask";
the label is fixed, and the row runs the package sources of the build.

`GameAssembly.dylib` has the same size before and after 8f06454: 26,383,334 bytes on Unity 6 and 32,275,366 bytes on
Unity 7.

## Runs

[`series.sh`](series.sh) runs every player once per round. The order rotates with the round. Before each run the
script waits for at least 50% idle CPU, as `run-all.sh` does, and records the load in `runs.txt`. Each run passes an
absolute `-benchOut`, because the player resolves a relative one inside its own bundle.

```sh
R=docs/design/experiments/positioning/results/issue82-il2cpp
$R/series.sh "$PLAYERS" "$PWD/$R/review-round" 6 5 "Async pipeline" u6-head u6-v160 u7-head u7-v160
$R/series.sh "$PLAYERS" "$PWD/$R/hybrids" 6 5 "every step completes synchronously" u6-diag u7-diag
$R/series.sh "$PLAYERS" "$PWD/$R/before-after" 6 5 "Async pipeline" u6-before u6-after u7-before u7-after
$R/series.sh "$PLAYERS" "$PWD/$R/group4-only" 3 5 "every step completes synchronously" u6-before u6-after u7-before u7-after
```

- **Output:** each process writes `r<round>-<player>.md`, which holds the tables and a CSV block. Each process runs 5
  passes × 15 iterations of 16 frames.
- **Logs:** the `.log` files are not committed.
- **Checksums:** every checksum is `ok`, and each scenario's checksum is the same in every process (`summary.txt`).

| Series | Players | Rounds | Groups | Load average (1 min) | CPU idle before each run |
|---|---|---:|---|---|---|
| `review-round/` | 4 | 6 | 4 and 5 | 3.54–8.04 | 65–83% |
| `hybrids/` | 2 | 6 | 4 | 4.06–6.96 | 76–82% |
| `before-after/` | 4 | 6 | 4 and 5 | 3.30–6.61 | 74–85% |
| `group4-only/` | 4 | 3 | 4 | 3.59–6.79 | 75–84% |

## Statistics

NOPE's time ÷ the hand-written `async UniTask` row **of the same process**:
- **The statistic:** the ratio of minimums, that is, the minimum over all passes of a player divided by the baseline's
  minimum.
- **In brackets:** the median over the processes of each process's ratio of medians.

Each folder's `summary.txt` is the output of its script, run from this folder:

```sh
python3 il2cpp_ratio.py review-round > review-round/summary.txt
python3 ba_ratio.py before-after > before-after/summary.txt
python3 ba_ratio.py group4-only > group4-only/summary.txt
python3 diag_ratio.py hybrids > hybrids/summary.txt
```

## Results

**Sync pipeline (group 4, mixed 70/30)**, NOPE ÷ hand-written:

| IL2CPP player | v1.6.0 (`review-round`) | cc4341e (`review-round`) | before = cc4341e (`before-after`) | **after (`before-after`)** | after, per process | prototype (`group4-only`, after processes) |
|---|---:|---:|---:|---:|---|---:|
| Unity 6000.0.85f2 | 2.131 (2.162) | 1.793 (1.777) | 1.758 (1.716) | **1.476** (1.472) | 1.47–1.52 | 1.349 |
| Unity 7000.0.0a23 | 2.161 (2.168) | 1.889 (1.902) | 1.873 (1.858) | **1.596** (1.646) | 1.57–1.64 | 1.458 |

- **NOPE's own minimum:** 73.5 → 62.3 ns on Unity 6 and 68.5 → 58.6 ns on Unity 7 (`before-after`).
- **`group4-only` agrees:** after 1.471 and 1.593. The gap to the prototype is 0.121× (5.0 ns) on Unity 6 and 0.135×
  (4.9 ns) on Unity 7.
- **The prototype's code** is the same in every player. In `review-round` it measures 1.370 / 1.488 in the cc4341e
  players and 1.426 / 1.501 in the v1.6.0 players (median of per-process ratios of minimums). So two builds of the same
  code differ by up to about 4%.
- **A Unity 6 artefact:** with group 5 interleaved (`before-after`), the Unity 6 prototype rows measure 1.77–1.78,
  because the rows that use its `BindFast` slow down. NOPE's rows do not, and in `group4-only` the prototype is back to
  1.35. The prototype column therefore comes from `group4-only`.

**Two suspensions (group 5, all succeed)**, NOPE ÷ hand-written:

| IL2CPP player | v1.6.0 | cc4341e | before | after |
|---|---:|---:|---:|---:|
| Unity 6000.0.85f2 | 1.797 (1.748) | 1.748 (1.767) | 1.913 (1.867) | 1.889 (1.868) |
| Unity 7000.0.0a23 | 1.777 (1.762) | 1.871 (1.851) | 1.870 (1.845) | 1.892 (1.848) |

**Against v1.6.0, derived across two series.** The v1.6.0 players ran only in `review-round` and the after players only
in `before-after`. The ratio below is (after ÷ hand-written) ÷ (v1.6.0 ÷ hand-written), with each player normalised by
the hand-written row of its own process. Raw ns are not comparable across players: the hand-written row itself differs
by up to 14% between players of one series.

| IL2CPP player | Sync pipeline (bound ≤ 0.75) | Chained through cc4341e | Two suspensions (bound ≤ 1.08) | Chained |
|---|---:|---:|---:|---:|
| Unity 6000.0.85f2 | 1.476 / 2.131 = **0.693** | 0.841 × 0.839 = 0.706 | 1.889 / 1.797 = **1.051** | 0.973 × 0.987 = 0.960 |
| Unity 7000.0.0a23 | 1.596 / 2.161 = **0.739** | 0.874 × 0.852 = 0.745 | 1.892 / 1.777 = **1.065** | 1.053 × 1.012 = 1.066 |

- **The chained columns** multiply the `review-round` ratio (cc4341e ÷ v1.6.0) by the `before-after` ratio (after ÷
  before). Both are normalised in the same way.
- **The Unity 7 sync margin is 0.5–1.1 points.** That is smaller than the 4% difference between two builds of the same
  code. A series that runs v1.6.0 and a6a558f together would settle it.

**Hybrids (`hybrids/`, the before players, group 4 only):** NOPE's minimum minus each hybrid's, in ns, Unity 6 /
Unity 7:
- prototype Ensure 3.6 / 2.0;
- prototype Bind 12.2 / 7.8;
- prototype Map 10.3 / 8.1;
- prototype Match 0.6 / 1.4;
- NOPE again, after the prototype: 0.5 / −0.2.

The gap to the prototype is 18.3 / 14.6 ns. The hybrids do not add up: each is an upper bound of its operator's
share. After the change (`group4-only`, after players): Ensure 0.2 / 0.0, Bind 4.9 / 4.2, Map 2.4 / −1.0,
Match 0.3 / −0.9.
