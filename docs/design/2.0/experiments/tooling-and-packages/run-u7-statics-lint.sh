#!/usr/bin/env bash
# Part 3.3: does Unity 7's bundled statics analyzer (Unity.Analyzers.LongLiving / Common, UAL rules) report on a sample?
#   usage: run-u7-statics-lint.sh <variant>        variant: none | asmdef | root | root-manualkey | props
#     none    no configuration (the default)
#     asmdef  .globalconfig next to U7Lint.asmdef (the mechanism the 7000.0 manual documents)
#     root    the same keys in the project-root .globalconfig
#     root-manualkey  only the key the manual names (UnityEnableAutoStaticsCleanupAnalysis) in the project-root .globalconfig
#     props   MSBuild properties + CompilerVisibleProperty in UnityProject.Build.props
#   -> results/7000.0.0a23-statics-lint-<variant>.txt
# Uses the 7000.0 analyzer project from run-analyzers.sh (import phase first). Restores the project's config afterwards.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; source "$HERE/_common.sh"
VER=7000.0.0a23; V="$1"; P="$HERE/work-u7/$VER-analyzers"; L="$P/Assets/U7Lint"
OUT="$RESULTS/$VER-statics-lint-$V.txt"; LOG="$HERE/work-u7/logs/$VER-statics-lint-$V.log"
KEYS='build_property.UnityEnableAutoStaticsCleanupAnalysis = true
build_property.UnityEnableLongAutoStaticsCleanupUsageAnalysis = true'
cp "$P/.globalconfig" "$P/.globalconfig.orig"; cp "$P/UnityProject.Build.props" "$P/UnityProject.Build.props.orig"
restore() { mv "$P/.globalconfig.orig" "$P/.globalconfig"; mv "$P/UnityProject.Build.props.orig" "$P/UnityProject.Build.props"; }
trap restore EXIT
mkdir -p "$L"; cp "$HERE/unity/U7Lint/StaticsLint.cs" "$HERE/unity/U7Lint/U7Lint.asmdef" "$L/"
rm -f "$L/.globalconfig"
case "$V" in
none) ;;
asmdef) printf 'is_global = true\n%s\n' "$KEYS" > "$L/.globalconfig";;
root) printf '%s\n' "$KEYS" >> "$P/.globalconfig";;
root-manualkey) printf '%s\n' 'build_property.UnityEnableAutoStaticsCleanupAnalysis = true' >> "$P/.globalconfig";;
props) python3 -I - "$P/UnityProject.Build.props" <<'PY'
import sys
p = sys.argv[1]; s = open(p).read()
s = s.replace('</PropertyGroup>', '  <UnityEnableAutoStaticsCleanupAnalysis>true</UnityEnableAutoStaticsCleanupAnalysis>\n    <UnityEnableLongAutoStaticsCleanupUsageAnalysis>true</UnityEnableLongAutoStaticsCleanupUsageAnalysis>\n  </PropertyGroup>', 1)
s = s.replace('</ItemGroup>', '  <CompilerVisibleProperty Include="UnityEnableAutoStaticsCleanupAnalysis" />\n    <CompilerVisibleProperty Include="UnityEnableLongAutoStaticsCleanupUsageAnalysis" />\n  </ItemGroup>', 1)
open(p, 'w').write(s)
PY
;;
*) echo "unknown variant $V" >&2; exit 2;;
esac
{
  echo "# variant $V on $VER (project Enter Play Mode setting as found; see results/$VER-playmode.txt header)"
  unity_run "$VER" 1800 "$LOG" -batchmode -nographics -quit -projectPath "$P"
  echo "# U7Lint diagnostics in the Editor log:"
  grep -a -o -E '[^ ]*U7Lint/[^ ]*\([0-9]+,[0-9]+\): (warning|error) [A-Z]+[0-9]+[^[:cntrl:]]*' "$LOG" | sed -E 's#^.*/Assets/#Assets/#' | sort -u || echo "(none)"
  echo "# MultipleGlobalAnalyzerKeys lines in the log: $(grep -a -c 'MultipleGlobalAnalyzerKeys\|Multiple global analyzer config' "$LOG" || true)"
  S="$(find "$P/Library/MSBuild/obj" -path '*/Debug/U7Lint.sarif' | head -1)"
  echo "# U7Lint.sarif results (Debug): ${S#$P/}"
  [ -n "$S" ] && python3 -I - "$S" <<'PY'
import json, sys
r = json.load(open(sys.argv[1]))['runs'][0]
for x in r['results']:
    loc = x.get('locations', [{}])[0].get('resultFile', x.get('locations', [{}])[0].get('physicalLocation', {}))
    print(x['ruleId'], x['level'], '|', x['message']['text'][:260].replace('\n', ' '))
print('# UAL rules registered:', ' '.join(i['id'] for i in r['tool']['driver']['rules'] if i['id'].startswith('UAL')))
PY
  echo "# UnityEnable* keys in U7Lint's generated MSBuild.editorconfig: $(grep -h -i 'UnityEnable' $(dirname "$S")/MSBuild.editorconfig 2>/dev/null | tr '\n' ';')"
} > "$OUT" 2>&1
cat "$OUT"
