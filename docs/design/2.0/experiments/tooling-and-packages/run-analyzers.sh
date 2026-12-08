#!/usr/bin/env bash
# Part 1 and Part 3 runs on one Editor version.
#   usage: run-analyzers.sh <unity-version> <phase>
#   phases: import     create the project, import, compile, ProbeEditor.Report        -> results/<ver>-report.txt, -diagnostics.txt, -compiler-inputs.txt
#           playmode   two play sessions under each Enter Play Mode setting             -> results/<ver>-playmode.txt
#           player     build a player (IL2CPP on 6.x, CoreCLR on 7) and run it          -> results/<ver>-player-<backend>.txt
#           errplayer  add an error diagnostic visible only to the player compile, build -> results/<ver>-errplayer.txt
#           erreditor  add an error diagnostic visible to the Editor compile             -> results/<ver>-erreditor.txt
#           configfiles  which analyzer-config file names/places the compile honours (tag V43 IDs) -> results/<ver>-configfiles.txt
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; source "$HERE/_common.sh"
VER="$1"; PHASE="$2"
case "$VER" in 7*) W="$HERE/work-u7"; BACKEND=CoreCLR;; *) W="$HERE/work"; BACKEND=IL2CPP;; esac
P="$W/$VER-analyzers"; LOGS="$W/logs"; mkdir -p "$LOGS" "$RESULTS"
R="$RESULTS/$VER"

collect_diagnostics() { # log -> unique compiler diagnostics from the probe analyzers, Roslyn loader warnings and Unity's UAL rules
  grep -a -o -E '[^ ]*\([0-9]+,[0-9]+\): (warning|error) (P[A-Z0-9]+[WEM][0-9]|CS8032|CS9057|CS8784|CS8785|CS8033|CS0436|UAL[0-9]+|CS[0-9]+)[^[:cntrl:]]*' "$1" \
    | sed -E 's#^.*/(Assets|LocalPackages|Library/PackageCache)/#\1/#' | sort -u
  grep -a -E '(warning|error) (CS8032|CS9057|CS8784|CS8785|CS8033|AD[0-9]+|MSBU[0-9]+)' "$1" | grep -a -v -E '\([0-9]+,[0-9]+\)' | sed -E 's#/Users/[^ ]*/(work|work-u7)/#<work>/#g' | sort -u
}

compiler_inputs() { # what the compile pipeline passed to csc per assembly
  if [ -d "$P/Library/Bee/artifacts" ]; then
    find "$P/Library/Bee/artifacts" -name '*.rsp' -path '*.dag/*' | sort | while read -r rsp; do
      local name; name="$(basename "$rsp" .rsp)"
      case "$name" in Probe*|App*|Assembly-CSharp*) ;; *) continue;; esac
      echo "== $name"
      grep -a -E '^-?(/|-)(analyzer|additionalfile|ruleset|analyzerconfig|features|warnaserror|nowarn|langversion|define)' "$rsp" \
        | sed -E 's#"[^"]*/(Assets|LocalPackages|Library/PackageCache|Library|Packages)/#"\1/#g; s#/Applications/Unity/Hub/Editor/[^/]*/Unity.app/Contents/#<Unity>/#g' \
        | grep -v -E 'define:(UNITY_|PLATFORM_|ENABLE_|CSHARP_|NET_|DEBUG|TRACE|ENABLE)' | sort -u
    done
  fi
  if [ -d "$P/Library/MSBuild" ]; then
    find "$P/Library/MSBuild" -name 'Unity.AnalyzerPaths.txt' | sort | while read -r f; do
      local proj; proj="$(grep -a -l -o -E '<AssemblyName>[^<]*' "$(dirname "$f")"/*.csproj 2>/dev/null | head -1 || true)"
      echo "== $(dirname "$f" | sed -E 's#.*/Library/MSBuild/##')"
      sed -E 's#^.*/(Assets|LocalPackages|Library/PackageCache|Library)/#\1/#; s#/Applications/Unity/Hub/Editor/[^/]*/Unity.app/Contents/#<Unity>/#' "$f" | sort -u
    done
  fi
}

case "$PHASE" in
import)
  "$HERE/setup-analyzer-project.sh" "$P" > /dev/null
  echo "import $VER $(date +%H:%M:%S)"
  unity_run "$VER" 2400 "$LOGS/$VER-import.log" -batchmode -nographics -quit -projectPath "$P" \
     -executeMethod ProbeEditor.Report -probeOut "$R-report.txt" | tee "$R-import-exit.txt"
  collect_diagnostics "$LOGS/$VER-import.log" > "$R-diagnostics.txt" || true
  compiler_inputs > "$R-compiler-inputs.txt" || true
  ;;
report) # re-run the report without re-creating the project
  unity_run "$VER" 1800 "$LOGS/$VER-report.log" -batchmode -nographics -quit -projectPath "$P" \
     -executeMethod ProbeEditor.Report -probeOut "$R-report.txt" | tee "$R-report-exit.txt"
  collect_diagnostics "$LOGS/$VER-report.log" > "$R-diagnostics-rerun.txt" || true
  compiler_inputs > "$R-compiler-inputs.txt" || true
  ;;
playmode)
  case "$VER" in 7*) # Unity 7: add the [AutoStaticsCleanup] sample with the UAL analysis switched on for its assembly
    mkdir -p "$P/Assets/U7Statics"; cp "$HERE/unity/U7Statics/StaticsSample.cs" "$HERE/unity/U7Statics/U7Statics.asmdef" "$P/Assets/U7Statics/"
    cp "$HERE/unity/U7Statics/dot-globalconfig.txt" "$P/Assets/U7Statics/.globalconfig";;
  esac
  rm -f "$P/Library/probe-reload.tsv" "$P/Library/probe-domains.txt" "$P/Library/probe-driver.txt" "$P/Library/probe-session.txt"
  unity_run "$VER" 1500 "$LOGS/$VER-playmode.log" -batchmode -nographics -projectPath "$P" \
     -executeMethod ProbeEditor.PlayModeProbe -probeOut "$R-playmode.txt" | tee "$R-playmode-exit.txt"
  collect_diagnostics "$LOGS/$VER-playmode.log" | grep -E 'U7Statics|UAL|UAC' > "$R-playmode-diagnostics.txt" || true
  grep -a -o -E '[^ ]*\([0-9]+,[0-9]+\): (warning|error) (UAL|UAC)[0-9]+[^[:cntrl:]]*' "$LOGS/$VER-playmode.log" \
    | sed -E 's#^.*/(Assets|LocalPackages|Library/PackageCache)/#\1/#' | grep -v PackageCache | sort -u >> "$R-playmode-diagnostics.txt" || true
  ;;
player)
  APP="$P/Build/Probe-$BACKEND.app"; rm -rf "$APP"
  EXTRA=(); case "$VER" in 7*) EXTRA=(-releaseCodeOptimization);; esac
  unity_run "$VER" 2400 "$LOGS/$VER-player-$BACKEND.log" -batchmode -nographics -quit ${EXTRA[@]+"${EXTRA[@]}"} -projectPath "$P" \
     -executeMethod ProbeEditor.BuildPlayer -probeBackend "$BACKEND" -probeBuildOut "$APP" | tee "$R-player-$BACKEND-build-exit.txt"
  grep -a -E 'PROBE_BUILD' "$LOGS/$VER-player-$BACKEND.log" | tail -1 >> "$R-player-$BACKEND-build-exit.txt" || true
  collect_diagnostics "$LOGS/$VER-player-$BACKEND.log" > "$R-player-$BACKEND-diagnostics.txt" || true
  EXE="$(find "$APP/Contents/MacOS" -type f -maxdepth 1 | head -1)"
  "$EXE" -batchmode -nographics -probeOut "$R-player-$BACKEND.txt" -logFile "$LOGS/$VER-player-$BACKEND-run.log" > /dev/null 2>&1 &
  PID=$!; n=0; while kill -0 $PID 2>/dev/null && [ $n -lt 120 ]; do sleep 1; n=$((n+1)); done; kill $PID 2>/dev/null || true
  echo "player ran: $(test -f "$R-player-$BACKEND.txt" && echo ok || echo NO-OUTPUT)"
  ;;
errplayer)
  cat > "$P/Assets/Scripts/PlayerOnlyError.cs" <<'CS'
// The error analyzer (tag C) fires on the identifier below; the block only exists in a player compile.
namespace ProbeApp
{
    public static class PlayerOnlyError
    {
#if !UNITY_EDITOR
        static int ProbeErrorTrigger_C;
        public static int Use() { return ProbeErrorTrigger_C; }
#endif
    }
}
CS
  APP="$P/Build/ProbeErr-$BACKEND.app"; rm -rf "$APP"
  unity_run "$VER" 2400 "$LOGS/$VER-errplayer.log" -batchmode -nographics -quit -projectPath "$P" \
     -executeMethod ProbeEditor.BuildPlayer -probeBackend "$BACKEND" -probeBuildOut "$APP" | tee "$R-errplayer.txt"
  { grep -a -E 'PROBE_BUILD|Build Finished|Error building Player|scripts have compiler errors' "$LOGS/$VER-errplayer.log" | tail -5;
    collect_diagnostics "$LOGS/$VER-errplayer.log" | grep -E 'E1|error' ; } >> "$R-errplayer.txt" || true
  echo "app exists after build: $(test -d "$APP" && echo yes || echo no)" >> "$R-errplayer.txt"
  rm -f "$P/Assets/Scripts/PlayerOnlyError.cs" "$P/Assets/Scripts/PlayerOnlyError.cs.meta"
  ;;
erreditor)
  cat > "$P/Assets/Scripts/EditorError.cs" <<'CS'
namespace ProbeApp
{
    public static class EditorError
    {
        static int ProbeErrorTrigger_C;
        public static int Use() { return ProbeErrorTrigger_C; }
    }
}
CS
  unity_run "$VER" 1800 "$LOGS/$VER-erreditor.log" -batchmode -nographics -quit -projectPath "$P" \
     -executeMethod ProbeEditor.Report -probeOut "$R-erreditor-report.txt" | tee "$R-erreditor.txt"
  { grep -a -E 'Scripts have compiler errors|compilation failed|executeMethod class|Aborting batchmode' "$LOGS/$VER-erreditor.log" | sort -u | head -5;
    collect_diagnostics "$LOGS/$VER-erreditor.log" | grep -E 'E1' ; } >> "$R-erreditor.txt" || true
  rm -f "$P/Assets/Scripts/EditorError.cs" "$P/Assets/Scripts/EditorError.cs.meta"
  ;;
configfiles) # each file silences one V43 diagnostic; a diagnostic that disappears means the file was honoured
  CF=("Assets/.globalconfig|is_global = true\ndotnet_diagnostic.PV43W1.severity = none"
      "Assets/Default.globalconfig|is_global = true\ndotnet_diagnostic.PV43M3.severity = none"
      "Assets/Probe.globalconfig|is_global = true\ndotnet_diagnostic.PV43W2.severity = none"
      "Assets/AppRef/.globalconfig|is_global = true\ndotnet_diagnostic.PV43M1.severity = none"
      "Assets/AppNoRef/AppNoRef.globalconfig|is_global = true\ndotnet_diagnostic.PV43M2.severity = none"
      "LocalPackages/com.probe.pkgplain/Runtime/PkgPlain.globalconfig|is_global = true\ndotnet_diagnostic.PV43M5.severity = none"
      "Assets/.editorconfig|[*.cs]\ndotnet_diagnostic.PV43M4.severity = none")
  for c in "${CF[@]}"; do printf "${c#*|}\n" > "$P/${c%%|*}"; done
  # force a recompile of every probed assembly even if the compiler ignores the new files
  for d in Assets/AppRef Assets/AppNoRef Assets/AppIndirect Assets/Scripts LocalPackages/com.probe.pkgplain/Runtime LocalPackages/com.probe.pkga/Runtime; do
    printf 'namespace ProbeTouch_%s { static class T { const long Stamp = %s; } }\n' "$(basename "$(dirname "$d")")_$(basename "$d")" "$(date +%s)" | tr '.-' '__' > "$P/$d/ProbeTouch.cs"; done
  unity_run "$VER" 1800 "$LOGS/$VER-configfiles.log" -batchmode -nographics -quit -projectPath "$P" | tee "$R-configfiles.txt"
  { printf '# file -> silenced ID(s):\n'; for c in "${CF[@]}"; do printf '#   %s -> %s\n' "${c%%|*}" "$(printf "${c#*|}" | grep -o 'PV43[A-Z][0-9]' | tr '\n' ' ')"; done
    grep -a -o 'The root folder may contain only these .globalconfig files[^[:cntrl:]]*' "$LOGS/$VER-configfiles.log" | sort -u
    echo "# V43 diagnostics per source folder (absent ID = silenced):"
    collect_diagnostics "$LOGS/$VER-configfiles.log" | grep -E ': (warning|error) PV43[WME][0-9]' | grep -v PackageCache \
      | sed -E 's#^(Assets|LocalPackages)/([^/]*)/.*(PV43[WME][0-9]).*#\1/\2 \3#' | sort -u | awk '{a[$1]=a[$1]" "$2} END {for (k in a) print k":"a[k]}' | sort
    echo "# analyzer-config arguments passed to the compiler:"
    if [ -d "$P/Library/Bee/artifacts" ]; then grep -H -o -E -- '^[-/]analyzerconfig:.*' "$P"/Library/Bee/artifacts/*.dag/*.rsp 2>/dev/null | sed -E 's#^.*/([^/]*)\.rsp:#\1 #' | grep -E '^(App|Assembly-CSharp|Probe)' | sort -u || echo "(none in Bee rsp files)"
    else grep -h -E 'globalconfig|editorconfig' "$P"/Assets/App*/*.Analyzers.gen.props 2>/dev/null | sort | uniq -c; fi
  } >> "$R-configfiles.txt" 2>&1 || true
  for c in "${CF[@]}"; do rm -f "$P/${c%%|*}" "$P/${c%%|*}.meta"; done
  for d in Assets/AppRef Assets/AppNoRef Assets/AppIndirect Assets/Scripts LocalPackages/com.probe.pkgplain/Runtime LocalPackages/com.probe.pkga/Runtime; do rm -f "$P/$d/ProbeTouch.cs" "$P/$d/ProbeTouch.cs.meta"; done
  ;;
*) echo "unknown phase $PHASE" >&2; exit 2;;
esac
