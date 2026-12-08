#!/usr/bin/env bash
# IL2CPP code size ("Faster runtime", arm64, release), one player build per row.
#   usage: code-size.sh <unity-project-dir> <UniTask-package-folder> <Unity-binary> <out-dir>
# The project must have been created and imported once (setup-unity-project.sh + build-players.sh).
#
# Part 1, package footprint: what it costs to have the package in a build before anything in it is called.
#   Unity's default managed stripping level for IL2CPP (Minimal) keeps a referenced user assembly whole, and
#   IL2CPP compiles a fully shared body for every generic method in it.
# Part 2, use: what the audit scenarios add, per API variant, with and without the async scenarios.
# Sizes: the GameAssembly.dylib file, and its "il2cpp" section, which holds the code compiled from C#.
# Every build also writes a linker map (link-NN.map, NN = row number); tools/linkmap_diff.py compares two of them
# and says which functions the difference consists of.
set -uo pipefail
PROJ="$1"; UNITASK="$2"; UNITY="$3"; OUT="$(mkdir -p "$4" && cd "$4" && pwd)"
HERE="$(cd "$(dirname "$0")" && pwd)"
SETTINGS="$PROJ/ProjectSettings/ProjectSettings.asset"
TSV="$OUT/il2cpp-code-size.tsv"; ROW=0
printf 'configuration\tproject defines\tmanaged stripping\tGameAssembly.dylib bytes\tcode from C# bytes (il2cpp section)\tgenerated C++ bytes\tgenerated C++ files\n' > "$TSV"

set_defines() { # "" or a define list; rewrites PlayerSettings.scriptingDefineSymbols for Standalone
  local repl=' {}'; [ -n "$1" ] && repl=$'\n    Standalone: '"$1"
  REPL="$repl" perl -0pi -e 's/scriptingDefineSymbols:(?: \{\}|\n    Standalone:[^\n]*)/"scriptingDefineSymbols:".$ENV{REPL}/e' "$SETTINGS"
}
build() { # row label, setup variant, project defines, stripping level
  local label="$1" variant="$2" defines="$3" strip="$4" app="Build/Size.app"
  ROW=$((ROW + 1)); local map; map="$OUT/link-$(printf %02d "$ROW").map"
  echo "=== $ROW $label $(date +%H:%M:%S)"
  set_defines "$defines"
  "$HERE/setup-unity-project.sh" "$PROJ" "$UNITASK" "$variant"
  rm -rf "$PROJ/Build/Size.app" "$PROJ/Build/Size_BackUpThisFolder_ButDontShipItWithYourGame" "$map"
  "$UNITY" -batchmode -quit -nographics -projectPath "$PROJ" -executeMethod NopeAudit.BuildScript.BuildIl2CppSpeed \
     -auditBuildOut "$app" -auditStripping "$strip" -auditLinkMap "$map" -logFile "$OUT/unity-size.log"
  echo "exit=$? $(date +%H:%M:%S)"
  local dylib="$PROJ/$app/Contents/Frameworks/GameAssembly.dylib"
  local cpp="$PROJ/Library/Bee/artifacts/MacStandalonePlayerBuildProgram/il2cppOutput/cpp"
  printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\n' "$label" "${defines:-(none)}" "$strip" "$(stat -f%z "$dylib")" \
     "$(size -m "$dylib" | awk '/Section il2cpp:/{print $3; exit}')" \
     "$(cat "$cpp"/*.cpp | wc -c | tr -d ' ')" "$(ls "$cpp"/*.cpp | wc -l | tr -d ' ')" >> "$TSV"
}

# Part 1: package footprint (nothing in NOPE is called)
build "empty project (no UniTask, no NOPE)"             none         NOPE_UNITASK   Minimal   #  1
build "UniTask referenced, NOPE not referenced"         root-unitask NOPE_UNITASK   Minimal   #  2
build "+ NOPE, synchronous API only"                    root-nope    ""             Minimal   #  3
build "+ NOPE with the UniTask overloads"               root-nope    NOPE_UNITASK   Minimal   #  4
build "+ NOPE with the Awaitable overloads"             root-nope    NOPE_AWAITABLE Minimal   #  5
build "UniTask referenced, NOPE not referenced"         root-unitask NOPE_UNITASK   High      #  6
build "+ NOPE with the UniTask overloads"               root-nope    NOPE_UNITASK   High      #  7

# Part 2: the audit scenarios
build "scenarios, current, sync only"                   current-sync NOPE_UNITASK   Minimal   #  8
build "scenarios, current, sync + async"                current      NOPE_UNITASK   Minimal   #  9
build "scenarios, next, sync + async"                   next         NOPE_UNITASK   Minimal   # 10
build "scenarios, next+inline, sync only"               nextinl-sync NOPE_UNITASK   Minimal   # 11
build "scenarios, next+inline, sync + async"            nextinl      NOPE_UNITASK   Minimal   # 12
build "scenarios, current, sync only"                   current-sync NOPE_UNITASK   High      # 13
build "scenarios, current, sync + async"                current      NOPE_UNITASK   High      # 14

set_defines NOPE_UNITASK
"$HERE/setup-unity-project.sh" "$PROJ" "$UNITASK" all

# Where the added code goes: the UniTask overloads as shipped (row 3 -> 4), the synchronous scenarios (row 4 -> 8)
# and the async scenarios (row 8 -> 9).
python3 "$HERE/../tools/linkmap_diff.py" "$OUT/link-03.map" "$OUT/link-04.map" > "$OUT/il2cpp-code-size-unitask-overloads.tsv"
python3 "$HERE/../tools/linkmap_diff.py" "$OUT/link-04.map" "$OUT/link-08.map" > "$OUT/il2cpp-code-size-sync-scenarios.tsv"
python3 "$HERE/../tools/linkmap_diff.py" "$OUT/link-08.map" "$OUT/link-09.map" > "$OUT/il2cpp-code-size-async-scenarios.tsv"
cat "$TSV"
