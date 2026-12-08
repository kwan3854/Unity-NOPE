#!/usr/bin/env bash
# Which source paths ([CallerFilePath] constants, PDB names) end up inside the built players?
#   usage: inspect-builds.sh <unity-version> <project-name>
# IL2CPP: string literals live in Contents/Resources/Data/il2cpp_data/Metadata/global-metadata.dat (UTF-8 here).
# CoreCLR: the managed assemblies ship as DLLs (string literals are UTF-16 in the #US heap).
# Output: results/build-strings-<tag>.txt, with this repository's absolute path replaced by <REPO>.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VERSION="$1"; NAME="$2"
case "$VERSION" in 7000.*) WORK="$HERE/work-u7" ;; *) WORK="$HERE/work" ;; esac
REPO="$(cd "$HERE/../../../../.." && pwd)"
for APP in "$WORK/$NAME"/Build/*/ConsoleProbe.app; do
  TAG="$(basename "$(dirname "$APP")")"
  OUT="$HERE/results/build-strings-$TAG.txt"
  {
    echo "# $TAG: strings ending in .cs found in the player ($(date +%F))"
    META="$APP/Contents/Resources/Data/il2cpp_data/Metadata/global-metadata.dat"
    if [ -f "$META" ]; then
      echo "## global-metadata.dat ($(stat -f %z "$META") bytes)"
      # literals are stored back to back without terminators: extract path-shaped tokens
      grep -aoE '(/Users/|\./|Assets/|Packages/|Library/)[A-Za-z0-9_./@+-]*\.cs' "$META" \
        | perl -pe 's/\.cs(?=.)/.cs\n/g' | sort | uniq -c || true
    fi
    find "$APP" -name '*.dll' \( -name 'Assembly-CSharp.dll' -o -name 'ProbeLib.*.dll' -o -name 'Recipe.dll' \) | sort | while read -r dll; do
      echo "## ${dll#$APP/}"
      python3 -I "$HERE/strings16.py" "$dll" '\.cs$' || true
    done
    echo "## any file in the bundle containing the build machine path ($REPO): file, occurrences, first strings"
    grep -rl --binary-files=binary "$REPO" "$APP" 2>/dev/null | while read -r f; do
      echo "${f#$APP/}	$(grep -ao "$REPO[A-Za-z0-9_./@+-]*" "$f" | wc -l | tr -d ' ')"
      grep -ao "$REPO[A-Za-z0-9_./@+-]*" "$f" | perl -pe 's/\.cs(?=.)/.cs\n/g' | grep -F "$REPO" | sort -u | head -8 | sed 's/^/    /'
    done || true
  } | sed "s#$REPO#<REPO>#g" > "$OUT"
  echo "wrote $OUT"
done
