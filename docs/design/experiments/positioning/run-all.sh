#!/usr/bin/env bash
# Reproduces every number in docs/design/positioning.md. Takes about two hours on an Apple M4 Max.
# Usage: [STEPS="builds players console isolated sizes stripping upm burst bdn"] run-all.sh [unity-6-version] [unity-7-version]
# Requires: .NET 9 SDK; Unity 6000.0.85f2 with Mac IL2CPP build support; optionally a Unity 7 alpha editor
# (its steps are skipped when it is not installed). Run it on an otherwise idle machine: "players", "console"
# and "bdn" are timing steps.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
U6="${1:-6000.0.85f2}"
U7="${2:-7000.0.0a23}"
STEPS="${STEPS:-builds players console isolated sizes stripping upm burst bdn}"
MONO="/Applications/Unity/Hub/Editor/$U6/Unity.app/Contents/MonoBleedingEdge/bin/mono"
R="$HERE/results"; L="$R/logs"
mkdir -p "$L"
cd "$HERE"
HAVE_U7=0
[ -x "/Applications/Unity/Hub/Editor/$U7/Unity.app/Contents/MacOS/Unity" ] && HAVE_U7=1

has() { case " $STEPS " in *" $1 "*) return 0 ;; *) return 1 ;; esac; }

# Waits (at most 5 minutes) until at least half of the CPU is idle, so that a timing run does not start in
# the middle of somebody else's build. Prints the idle share it saw.
wait_quiet() {
  local idle=0 i
  for i in $(seq 1 60); do
    idle=$(top -l 2 -n 0 -s 3 | awk '/CPU usage/ {v=$7} END {sub("%","",v); print int(v)}')
    [ "$idle" -ge 50 ] && break
    sleep 2
  done
  echo "cpu idle before run: ${idle}%"
}

# Runs a player built by unity/build.sh; kills it after 20 minutes so that a hang cannot stall the batch.
run_player() { # <app> <report> <log> [extra player arguments]
  local app="$1" report="$2" log="$3"; shift 3
  rm -f "$report"
  if [ ! -d "$app" ]; then echo "$(basename "$report"): no player at $app (build failed?)"; return; fi
  [ "${QUIET:-1}" = 1 ] && wait_quiet
  "$app/Contents/MacOS/Bench" -batchmode -nographics -benchPasses 5 -benchOut "$report" -logFile "$log" "$@" > /dev/null 2>&1 &
  local pid=$!
  # The watchdog must not keep the caller's stdout open: run_player is also called inside $( ), which would
  # otherwise wait for the watchdog's sleep. Its sleep is killed together with it.
  ( sleep 1200; kill -9 "$pid" 2> /dev/null ) > /dev/null 2>&1 & local watchdog=$!
  wait "$pid"; local rc=$?
  pkill -P "$watchdog" 2> /dev/null; kill "$watchdog" 2> /dev/null; wait "$watchdog" 2> /dev/null
  echo "$(basename "$report"): player exit code $rc"
}

if has builds; then
  echo "== builds"
  dotnet build Console -c Release -v q -nologo || exit 1
  dotnet build Bdn -c Release -v q -nologo || exit 1
  unity/setup.sh "$U6" || exit 1
  unity/build.sh both il2cpp minimal "$U6" > "$L/build-both-il2cpp-minimal.txt" 2>&1 || echo "build failed: both il2cpp minimal"
  unity/build.sh both mono disabled "$U6" > "$L/build-both-mono-disabled.txt" 2>&1 || echo "build failed: both mono disabled"
  unity/build.sh both mono minimal "$U6" > "$L/build-both-mono-minimal.txt" 2>&1 || echo "build failed: both mono minimal"
  if [ "$HAVE_U7" = 1 ]; then
    unity/setup.sh "$U7" || exit 1
    unity/build.sh both coreclr minimal "$U7" > "$L/build-u7-both-coreclr.txt" 2>&1 || echo "build failed: Unity 7 both coreclr"
    unity/build.sh both il2cpp minimal "$U7" > "$L/build-u7-both-il2cpp.txt" 2>&1 || echo "build failed: Unity 7 both il2cpp"
  fi
fi

if has players; then
  echo "== players (frame-sliced, see unity/template/Assets/Bench/PlayerRunner.cs)"
  run_player "$HERE/unity/work/both/Build/il2cpp-minimal/Bench.app" "$R/unity-$U6-il2cpp-player.md" "$L/player-il2cpp.log"
  run_player "$HERE/unity/work/both/Build/mono-disabled/Bench.app" "$R/unity-$U6-mono-player.md" "$L/player-mono-disabled.log"
  # Mono with managed stripping: documents that CFE's Result extensions fail to initialise there.
  run_player "$HERE/unity/work/both/Build/mono-minimal/Bench.app" "$R/unity-$U6-mono-player-stripping-minimal.md" "$L/player-mono-minimal.log"
  if [ "$HAVE_U7" = 1 ]; then
    run_player "$HERE/unity/work-u7/both/Build/coreclr-minimal/Bench.app" "$R/unity-$U7-coreclr-player.md" "$L/player-u7-coreclr.log"
    # Unity 7 keeps IL2CPP for every platform without a CoreCLR player, with the class library of CoreCLR.
    run_player "$HERE/unity/work-u7/both/Build/il2cpp-minimal/Bench.app" "$R/unity-$U7-il2cpp-player.md" "$L/player-u7-il2cpp.log"
  fi
fi

if has console; then
  echo "== console harness on CoreCLR and on Unity's Mono"
  wait_quiet
  dotnet Console/bin/Release/net9.0/PositioningBench.dll --out "$R/coreclr-net9.md" > /dev/null
  wait_quiet
  "$MONO" Console/bin/Release/net48/PositioningBench.exe --out "$R/unity-$U6-mono-jit.md" > /dev/null
fi

if has isolated; then
  echo "== CoreCLR: the sync rows of group 1 again, each alone in its process"
  out="$R/coreclr-net9-isolated-rows.md"
  {
    echo "## .NET 9 CoreCLR, one process per row"
    echo
    echo "The \"mixed 70/30\" rows of group 1 of \`coreclr-net9.md\`, measured again with the same console harness but"
    echo "with one process per row (\`--filter \"<group> / <scenario> / <library>\" --passes 3\`). This is the situation"
    echo "BenchmarkDotNet creates: every delegate call site inside an operator sees a single lambda, and the JIT's"
    echo "profile-guided devirtualisation can inline it. In \`coreclr-net9.md\` all rows share one process, as the"
    echo "pipelines of a game do."
    echo
    echo "| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |"
    echo "|---|---|---:|---:|---:|---|"
  } > "$out"
  for lib in "baseline (hand-written)" "NOPE 1.4.1, capturing lambdas" "CFE 3.7.0, capturing lambdas" \
             "NOPE prototype, state overloads /" "NOPE prototype, state overloads, value-tuple state" \
             "NOPE prototype, struct functors" \
             "NOPE 1.4.1, static lambdas" "CFE 3.7.0, static lambdas"; do
    wait_quiet > /dev/null
    # The filter is matched against "group / scenario / library /", so a trailing " /" ends the library name.
    dotnet Console/bin/Release/net9.0/PositioningBench.dll --filter "enum error / mixed 70/30 / $lib" --passes 3 --out "$L/isolated-row.md" > /dev/null
    grep -E '^\| mixed 70/30 ' "$L/isolated-row.md" >> "$out"
  done
fi

if has sizes; then
  echo "== IL2CPP code size per variant and stripping level"
  versions="$U6"; [ "$HAVE_U7" = 1 ] && versions="$U6 $U7"
  for v in $versions; do
    unity/setup.sh "$v" || exit 1
    case "$v" in 7000.*) work="$HERE/unity/work-u7"; tag="u7-" ;; *) work="$HERE/unity/work"; tag="" ;; esac
    : > "$R/il2cpp-code-size-$v.txt"
    for strip in minimal high; do
      for variant in base nope cfe; do
        unity/build.sh "$variant" il2cpp "$strip" "$v" > "$L/build-$tag$variant-il2cpp-$strip.txt" 2>&1 || echo "build failed: $variant il2cpp $strip $v"
        unity/sizes.sh "$variant" "$strip" "$v" >> "$R/il2cpp-code-size-$v.txt"
        # Does the stripped player still run every scenario? (one timed iteration; exit code 0 = yes)
        echo "  smoke run: $(QUIET=0 run_player "$work/$variant/Build/il2cpp-$strip/Bench.app" "$L/smoke-$tag$variant-il2cpp-$strip.md" "$L/smoke-$tag$variant-il2cpp-$strip.log" -benchIters 1 -benchPasses 1)" >> "$R/il2cpp-code-size-$v.txt"
      done
    done
  done
fi

if has stripping; then
  echo "== Mono (Unity 6) and CoreCLR (Unity 7) players with managed stripping: does each library still run?"
  unity/setup.sh "$U6" || exit 1
  {
    echo "Mono players (Unity $U6, macOS arm64) with managed code stripping, built and run by unity/stripping-check.sh."
    echo "Each player runs every scenario of its variant once. No link.xml in any project."
    echo
    unity/stripping-check.sh "$U6"
  } > "$R/mono-stripping-$U6.txt" 2>&1
  if [ "$HAVE_U7" = 1 ]; then
    unity/setup.sh "$U7" || exit 1
    {
      echo "CoreCLR players (Unity $U7, macOS arm64) with managed code stripping, built and run by unity/stripping-check.sh."
      echo "Each player runs every scenario of its variant once. No link.xml in any project."
      echo
      unity/stripping-check.sh "$U7"
    } > "$R/coreclr-stripping-$U7.txt" 2>&1
  fi
fi

if has upm; then
  echo "== Can a UPM package depend on CSharpFunctionalExtensions and use Unity APIs?"
  : > "$R/upm-package-depending-on-cfe.md"
  versions="$U6"; [ "$HAVE_U7" = 1 ] && versions="$U6 $U7"
  for v in $versions; do
    unity/upm-bridge-check.sh "$v" >> "$R/upm-package-depending-on-cfe.md" 2>&1
    echo >> "$R/upm-package-depending-on-cfe.md"
  done
fi

if has burst; then
  echo "== Burst check"
  unity/burst-check.sh "$U6" > "$L/burst-check.txt" 2>&1 || echo "burst check failed, see $L/burst-check.txt"
fi

if has bdn; then
  echo "== BenchmarkDotNet cross-check on CoreCLR"
  (cd Bdn && dotnet bin/Release/net9.0/PositioningBdn.dll --filter '*' --artifacts "$L/bdn" > "$L/bdn.log" 2>&1)
  if ls "$L/bdn/results/"*-report-github.md > /dev/null 2>&1; then
    {
      echo "BenchmarkDotNet cross-check of the console harness on CoreCLR. Every benchmark runs in its own process"
      echo "(compare \`coreclr-net9-isolated-rows.md\`). BenchmarkDotNet reports the mean, so a row whose StdDev is more"
      echo "than a tenth of its mean was disturbed by other jobs on the machine and is not used in \`positioning.md\`."
      echo
      cat "$L/bdn/results/"*-report-github.md
    } > "$R/coreclr-net9-benchmarkdotnet.md"
  else
    echo "no BenchmarkDotNet report, see $L/bdn.log"
  fi
fi

# Stack traces in a failure report contain absolute paths of this machine; make them relative.
sed -i '' -e "s#$HERE/##g" -e "s#/Users/[^/]*/#~/#g" "$R"/*.md 2> /dev/null || true
python3 summarize.py "$R" > "$R/summary.md" 2> /dev/null || true
echo "done"
