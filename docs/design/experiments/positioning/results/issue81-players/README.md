# #81 on the players (PR #211)

The raw reports behind the player figures of #81's acceptance: the state-passing overloads with a reference state and
with a `ValueTuple` state, against capturing and `static` lambdas, on four players. The figures are in
[positioning.md, section 7.1](../../../../positioning.md#71-match-cheap-and-their-absence-is-felt-on-the-first-day-of-a-migration)
and in PR #211's acceptance table.

These are **local runs, not CI evidence**: macOS arm64 (Apple M4 Max), on 2026-12-11, with other work on the same
machine (see "What else was running"). CI's players cannot give these ratios (see "CI").

## Players and code

The positioning harness's `both` variant, which compiles the `BENCH_STATE` rows against the package sources of the
worktree. Its runtime was that of 4bde728, PR #211's head (`git diff --quiet 4bde728 -- Packages/Unity-NOPE/Runtime`).

| Player | Unity | Backend, stripping | `GameAssembly.dylib` |
|---|---|---|---:|
| `u6-il2cpp` | 6000.0.85f2 | IL2CPP (*Release* C++), Minimal | 26,516,134 B |
| `u6-mono` | 6000.0.85f2 | Mono, Disabled | |
| `u7-coreclr` | 7000.0.0a23 | CoreCLR, Minimal | |
| `u7-il2cpp` | 7000.0.0a23 | IL2CPP (*Release* C++), Minimal | 32,358,102 B |

[`run.sh`](run.sh) builds them (`unity/build.sh both <backend> <stripping> <version>`, one Unity instance at a time) and
runs the rounds.

## Rows and statistic

Group 1 of the harness, the purchase pipeline with 70 % successes (`mixed 70/30`). The ratios use these rows:

| Name here | Harness row |
|---|---|
| closure | `NOPE 1.4.1, capturing lambdas` |
| state | `NOPE 1.7.0, state overloads` (a reference state) |
| tuple | `NOPE 1.7.0, state overloads, value-tuple state` |
| static | `NOPE 1.4.1, static lambdas` (no context) |

The row labels are fixed; every NOPE row runs the package sources of the build. The harness takes 75 samples per row
in a run (5 passes, 15 timed iterations each) and reports their median and minimum.

- **Nine filtered rounds** ([`reports/`](reports), 22:42 to 22:55): `run.sh` starts a fresh player for each run, with
  `-benchPasses 5 -benchFilter "1. Sync purchase pipeline, enum error / mixed 70/30"`. Odd rounds run the players in the
  order `u6-il2cpp`, `u6-mono`, `u7-coreclr`, `u7-il2cpp`, even rounds in reverse. [`ratios.py reports`](ratios.py)
  takes, per row, the minimum over all 9 runs (*min statistic*), and also gives the ratio of minimums per round (its
  range and median) and the ratio of medians per round.
- **One run over the whole list** ([`full-list/`](full-list), 22:56 to 23:03): each player once, with `-benchPasses 5`
  and no filter, as the harness is normally run.

## Results

Nine filtered rounds, min statistic (per-round range of the ratio in brackets):

| Player | closure / state | closure / tuple | state / static | tuple / static | ns: closure, state, tuple, static | B/op: closure, state, tuple |
|---|---:|---:|---:|---:|---|---|
| Unity 6 IL2CPP | **12.52** (12.39–14.14) | **11.28** (10.68–13.08) | **0.92** (0.87–1.00) | **1.02** (0.99–1.04) | 217.8, 17.4, 19.3, 19.0 | 486–487, 0, 0 |
| Unity 6 Mono | **5.67** (5.67–6.51) | 5.04 (4.98–5.43) | 1.01 (0.97–1.04) | 1.14 (1.14–1.20) | 305.6, 53.9, 60.6, 53.3 | 485–486, 0, 0 |
| Unity 7 CoreCLR | 1.19 (0.97–1.29) | 1.21 (1.08–1.27) | 0.90 (0.80–0.96) | 0.89 (0.72–1.08) | 11.1, 9.3, 9.2, 10.3 | 32, 0, 0 |
| Unity 7 IL2CPP | **9.98** (8.42–10.75) | **8.19** (7.52–9.64) | **0.85** (0.78–0.99) | **1.03** (0.98–1.12) | 141.7, 14.2, 17.3, 16.8 | 486–487, 0, 0 |

One run over the whole list, minimum (median in brackets):

| Player | closure / state | closure / tuple | state / static | tuple / static | ns (min): closure, state, tuple, static |
|---|---:|---:|---:|---:|---|
| Unity 6 IL2CPP | **4.00** (4.89) | **4.09** (4.69) | **1.01** (0.99) | **0.98** (1.03) | 79.2, 19.8, 19.4, 19.7 |
| Unity 6 Mono | **5.91** (6.58) | 5.24 (5.57) | 1.01 (1.01) | 1.14 (1.19) | 317.3, 53.7, 60.5, 53.1 |
| Unity 7 CoreCLR | 1.20 (1.17) | 1.20 (1.16) | 0.89 (0.85) | 0.89 (0.85) | 11.7, 9.7, 9.8, 11.0 |
| Unity 7 IL2CPP | **4.32** (5.52) | **3.90** (4.80) | **0.90** (0.90) | **0.99** (1.03) | 73.0, 16.9, 18.7, 18.8 |

Every run's checksums are `ok`, and the state and tuple rows allocate 0 B in every run of every player.

## #81's bounds

Bold figures above are the ones a bound applies to. Each bound holds in both series:

| Bound (#81) | Lowest margin measured | Holds |
|---|---|---|
| IL2CPP, closure / state ≥ 3× | 4.00 (Unity 6, whole list); 4.32 (Unity 7, whole list) | yes, on these players |
| IL2CPP, closure / tuple ≥ 2.8× | 4.09 (Unity 6, whole list); 3.90 (Unity 7, whole list) | yes, on these players |
| IL2CPP, state at most 5 % slower than static | state / static 1.01 (Unity 6, whole list); 1.00 is the highest per-round ratio (Unity 6) | yes |
| IL2CPP, tuple 0 B and at most 20 % slower than static | 0 B; tuple / static at most 1.12 per round (Unity 7) | yes |
| Mono, closure / state ≥ 4× | 5.67 (nine rounds) | yes |
| 0 B with a reference and a `ValueTuple` state (Unity 6 Mono and IL2CPP, Unity 7 CoreCLR and IL2CPP) | 0 B in every run | yes |

Unity 7 CoreCLR has no speed bound: its capturing row allocates 32 B, not .NET 9's 224 B, and runs within 20 % of
the state row.

## The capturing row depends on the run

On IL2CPP, the capturing row's minimum is 1.9 to 2.8 times higher in the filtered rounds than in the run over the whole
list (Unity 6 217.8 against 79.2 ns, Unity 7 141.7 against 73.0 ns). The rows that allocate nothing move by 19 % at
most, and Mono and CoreCLR barely move (Mono's capturing row 305.6 against 317.3 ns). The capturing row allocates
487 B per call, so its time includes garbage collections; on IL2CPP's Boehm collector how often they run depends on
the heap that the rest of the run leaves, and a filtered run builds and runs much less. That explanation is not
measured. The prototype's run over the whole list in [`summary.md`](../summary.md) had the capturing row at 97.6 ns
(Unity 6) and 89.2 ns (Unity 7), close to this one.

So on IL2CPP the closure ratios are a range, and the run over the whole list gives the low end. The bounds use the low
end.

## CI

Nightly players [run 48788527595](https://github.com/kwan3854/Unity-NOPE/actions/runs/48788527595), at 4bde728, Unity
6000.0.85f2: the regression suite's Mono player and IL2CPP player (Linux x64, AMD EPYC), each scenario order run in 6
processes.

- `S4.state`, `P1.state` and `P1.tuple` are `since: "v1.7.0"` scenarios. CI checks their checksums (equal to CoreCLR's,
  2,565,568 and 1,729,900) and their allocation (0 B on both players), but does not time them, by design. So none of the
  four ratios can come from CI.
- `P1.closure` / `P1.static` (both timed), the ratio of per-process medians:
  - Mono: 6.89–7.37 (median 7.12); scenario order as catalogued 6.89–7.33, reversed 7.00–7.37. Closure 731–781 ns,
    static 105–107 ns.
  - IL2CPP: 2.75–3.00 (median 2.87); as catalogued 2.75–3.00, reversed 2.82–2.91. Closure 190–204 ns, static 67–73 ns.
    `P1.closure` triggered 1 garbage collection on this player (578 on Mono).

The local Unity 6 players put the state row at 0.97–1.04× the static row on Mono and at 0.87–1.01× on IL2CPP (per
round and whole list). If that holds on CI's players, Mono's closure / state is 6.6–7.6×, well over 4×, and IL2CPP's
2.7–3.4×: the 3× bound is **not shown** for CI's Linux IL2CPP player. It may be met or missed there; only a timed
`P1.state` would tell.

## What else was running

[`load.txt`](load.txt) has a snapshot before each of the 36 runs of the rounds, and
[`full-list/load.txt`](full-list/load.txt) one before each run over the whole list: the load average, the busiest
processes, and the benchmark and compiler processes.

- 1-minute load average 6.2 to 26.5, median 9.2, during the rounds (round 1 started at 26.5, right after the builds);
  5.5 to 7.5 during the runs over the whole list. The machine has 16 cores (12 performance, 4 efficiency).
- No other NOPE Unity Editor in any snapshot. A Unity 6000.3.30f1 Editor with another, unrelated project was open the
  whole time, idle (about 1 % CPU).
- macOS's indexers throughout: `FSEvents` at 94 to 150 % of a core, `mediaanalysisd` at 25 to 154 %, and
  `spotlightknowledged` once at 89 %. Chrome up to 135 % at times.
- Idle compiler servers (`VBCSCompiler` of Unity 6 and of the .NET 9 SDK).
- Another reviewer's work on PR #211, in its own worktree: the positioning harness's console benchmark at 88 to 100 % of
  a core during rounds 4 and 5, a Roslyn probe at 185 % before the round-3 Mono run, and `dotnet test` processes in
  rounds 7 and 8 (335 % before the round-8 Unity 6 IL2CPP run).

Rounds 4 to 9 alone give the same verdicts: closure / state 13.19 and closure / tuple 11.72 on Unity 6 IL2CPP, 9.98 and
8.14 on Unity 7 IL2CPP, closure / state 5.67 on Mono; state / static 0.92 and 0.85, tuple / static 1.04 and 1.04 on IL2CPP.

The Unity projects and builds (`unity/work`, `unity/work-u7`) were deleted afterwards; `run.sh` rebuilds them.
