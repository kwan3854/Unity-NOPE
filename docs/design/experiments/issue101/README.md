# Equivalence proof of #101

#101 replaced the hand-written UniTask and `Awaitable` overloads with blocks that `dotnet/tools/AsyncOverloads`
generates from one template per file. The first output had to be the hand-written code, drift included (#203 unified
the drift later, [`issue203`](../issue203/README.md)). [`prove.sh`](prove.sh) shows that it is, in two ways:

1. **Text.** Every file of `Packages/Unity-NOPE/Runtime` is equal on both sides once the comments on directive lines
   are removed: the template marker on an `#if` line, `// NOPE_UNITASK` / `// NOPE_AWAITABLE` after `#endif`, and
   trailing white space on a directive line. Every other file (`.meta`, `.asmdef`, …) is equal byte for byte.
2. **IL.** `NOPE.Runtime.dll`, built from each side's runtime with the same build files, is equal byte for byte in 15
   define combinations. The build is deterministic and writes no PDB (`-p:DebugType=none`), so a comment cannot
   change a byte. Two control builds, with one condition of the head side changed in the UniTask block and in the
   Awaitable block, give other DLLs: the builds read the runtime they are given.

The combinations cover what Unity and the .NET build compile:
- no backend, with and without Unity's built-in modules;
- `NOPE_UNITASK` alone (the CoreCLR shape) and with each symbol that selects #82's fast path (`NOPE_SYNC_FAST_PATH`,
  `ENABLE_MONO`, `ENABLE_IL2CPP`), also without the modules;
- `NOPE_AWAITABLE` against the compile-only stub and against the behavioural double, with fast-path symbols too (the
  Awaitable blocks have no fast path, so the DLL must not change);
- both backends, alone and with the fast path.

## Rerun

From anywhere in the repository (needs git, python3 and the .NET SDK of `dotnet/global.json`; a few minutes):

```sh
docs/design/experiments/issue101/prove.sh                  # base: merge base of origin/develop and HEAD; head: HEAD
docs/design/experiments/issue101/prove.sh <base> <head>    # any two commits
```

It reads both sides with `git archive` into a temporary folder and builds there, so the working tree, its `obj/`
folders and its lock files are not touched. The exit code is 0 only when the text check passes, every DLL is equal
and both controls differ. The table shows the first 16 hex digits of each SHA-256; the script compares whole files.

## Output

macOS 26.4.1 arm64, .NET SDK 9.0.202, 2026-12-10:

```text
$ docs/design/experiments/issue101/prove.sh
base a9df9466c8077dd1f8d0f507fe022d79468408d1
head 72b80494f5ec637dc9b7146d742bd134bf085337
build files of the runtime (dotnet/src, build, api, Directory.*.props, global.json): equal on both sides

== 1. Text
97 files (44 .cs, 53 other); 31 .cs files differ as text; all equal after normalisation, the others byte for byte: yes
base, directive comments removed: marker on an #if line 0, comment after #endif 22, trailing white space on a directive line 1
head, directive comments removed: marker on an #if line 132, comment after #endif 0, trailing white space on a directive line 0

== 2. NOPE.Runtime.dll in 15 define combinations
#   defines                                  base sha256      head sha256      equal
1   no defines, no modules                   72d82119b07f92dc 72d82119b07f92dc yes
2   modules only                             d5d752aef077ac3a d5d752aef077ac3a yes
3   UNITASK                                  5e163dcb1a4039d1 5e163dcb1a4039d1 yes
4   UNITASK + SYNC_FAST_PATH                 bd931ffa7d7c65ad bd931ffa7d7c65ad yes
5   UNITASK + ENABLE_MONO                    bd931ffa7d7c65ad bd931ffa7d7c65ad yes
6   UNITASK + ENABLE_IL2CPP                  bd931ffa7d7c65ad bd931ffa7d7c65ad yes
7   UNITASK + SYNC_FAST_PATH, no modules     6156fdd69c477e58 6156fdd69c477e58 yes
8   AWAITABLE (stub)                         14e0dc48977403c9 14e0dc48977403c9 yes
9   AWAITABLE (stub) + ENABLE_MONO           14e0dc48977403c9 14e0dc48977403c9 yes
10  AWAITABLE (stub) + ENABLE_IL2CPP         14e0dc48977403c9 14e0dc48977403c9 yes
11  AWAITABLE (double)                       60576f0b720398b7 60576f0b720398b7 yes
12  AWAITABLE (double) + SYNC_FAST_PATH      60576f0b720398b7 60576f0b720398b7 yes
13  UNITASK + AWAITABLE                      a6b6980c6873b508 a6b6980c6873b508 yes
14  UNITASK + AWAITABLE + SYNC_FAST_PATH     b2150ed53e7a4f04 b2150ed53e7a4f04 yes
15  UNITASK + AWAITABLE + ENABLE_IL2CPP      b2150ed53e7a4f04 b2150ed53e7a4f04 yes
15 of 15 combinations equal byte for byte; 9 distinct DLLs among the 15 combinations

== Control: head's runtime with one condition changed per backend must give other DLLs
UNITASK + SYNC_FAST_PATH, 'if (result.IsSuccess)' -> 'if (!result.IsFailure)' in one Tap overload: 6989cfe65eea6fd4 (differs from #4)
AWAITABLE (stub), the same change in the Awaitable block: 8e20e3e298bafa48 (differs from #8)

PROVED: the text is equal up to directive comments, and all 15 DLLs are equal byte for byte.
```

- Base `a9df946` is `develop` after #201, merged into the branch; it has the same runtime as `a8a2ba4`, where the
  branch started, and the first run (base `a8a2ba4`, head `f0ca544`) gave the same 15 hashes. Head `72b8049` is the
  branch with the tool, the templates, the markers, the CI step and the review fixes.
- 9 distinct DLLs among 15: the three fast-path symbols select the same code, and so do the fast-path symbols in a
  build without UniTask. The stub and the double give different DLLs because the assembly references differ.
- The text counts are the whole runtime diff: 132 markers added, 22 `#endif` comments removed, one trailing space
  removed (`Result.Combine.Async.cs`, `#if NOPE_AWAITABLE `).
