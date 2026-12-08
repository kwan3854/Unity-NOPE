#!/usr/bin/env bash
# Records the C# compiler options Unity used for the probe assemblies (what decides [CallerFilePath] strings).
#   usage: compiler-options.sh <unity-version> <project-name>  ->  results/compiler-options-<u6|u7>.txt
# Unity 6000.0 (Bee): Library/Bee/artifacts/<dag>/<assembly>.rsp, one dag per target (EDbg = Editor, P = player).
# Unity 7000.0 (MSBuild): Library/MSBuild/UnityProps/Common/BuildConfiguration.props (reflects the LAST compile:
# Editor domain or player build) and Library/MSBuild/ResponseFiles/<assembly>.rsp (copied csc.rsp files).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VERSION="$1"; NAME="$2"
case "$VERSION" in 7000.*) P="$HERE/work-u7/$NAME"; SHORT=u7 ;; *) P="$HERE/work/$NAME"; SHORT=u6 ;; esac
REPO="$(cd "$HERE/../../../../.." && pwd)"
OUT="$HERE/results/compiler-options-$SHORT.txt"
{
  echo "# $VERSION compiler options for the probe assemblies ($(date +%F))"
  if [ -d "$P/Library/Bee/artifacts" ]; then
    find "$P/Library/Bee/artifacts" -maxdepth 2 -name '*.rsp' ! -name '*.mvfrm.rsp' | sort | while read -r rsp; do
      case "$(basename "$rsp")" in Assembly-CSharp.rsp|Assembly-CSharp-Editor.rsp|ProbeLib.*.rsp|Recipe.rsp) ;; *) continue ;; esac
      echo "## ${rsp#$P/}"
      grep -E '^[-/](optimize|deterministic|debug|pathmap|langversion|define:(DEBUG|UNITY_EDITOR|ENABLE_IL2CPP|DEVELOPMENT_BUILD)\b)' "$rsp" || true
    done
  fi
  if [ -d "$P/Library/MSBuild" ]; then
    echo "## Library/MSBuild/UnityProps/Common/BuildConfiguration.props (last compile)"
    grep -E '<(Optimize|Deterministic|PathMap|UnityEditorConfiguration|DebugType)>' "$P/Library/MSBuild/UnityProps/Common/BuildConfiguration.props" || true
    echo "## PathMap anywhere under Library/MSBuild"
    grep -rl 'PathMap' "$P/Library/MSBuild" 2>/dev/null | sed "s#$P/##" || echo "(none)"
    for rsp in "$P"/Library/MSBuild/ResponseFiles/*.rsp; do
      [ -f "$rsp" ] || continue
      echo "## ${rsp#$P/}"; cat "$rsp"
    done
  fi
} | sed "s#$REPO#<REPO>#g" > "$OUT"
echo "wrote $OUT"
