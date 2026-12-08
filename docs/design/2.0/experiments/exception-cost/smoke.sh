#!/usr/bin/env bash
# CORRECTNESS run, not a timing: runs each built player once, one at a time, with tiny iteration counts, and writes
# results/correctness-<target>.md: the environment the player reports, what Exception.StackTrace contains, what
# .Forget() reports, and per row only the checksum verdict and the bytes allocated per operation. Every time
# (ns) is removed, because the run is short and may share the machine. Raw output stays in work/smoke/.
# Usage: smoke.sh [target ...]          (default: every built player)
# Environment: MIN_FREE_GB=25 (refuse to start a player below this much free disk)
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
MIN_FREE_GB="${MIN_FREE_GB:-25}"
OUTDIR="$HERE/work/smoke"; mkdir -p "$OUTDIR"

APPS=()
while IFS= read -r app; do APPS+=("$app"); done < <(find "$HERE/work" "$HERE/work-u7" -maxdepth 4 -type d -name Bench.app -path '*/Build/*' 2> /dev/null | sort)
for app in "${APPS[@]+"${APPS[@]}"}"; do
  t="$(basename "$(dirname "$app")")"
  if [ $# -gt 0 ]; then
    keep=0; for want in "$@"; do [ "$want" = "$t" ] && keep=1; done
    [ "$keep" = 1 ] || continue
  fi
  free=$(df -g "$HOME" | awk 'NR == 2 {print $4}')
  [ "$free" -ge "$MIN_FREE_GB" ] || { echo "only ${free} GB free on $HOME: stopping" >&2; exit 5; }
  raw="$OUTDIR/$t.md"; rm -f "$raw"
  up_before="$(uptime | sed 's/^ *//')"
  set +e
  "$app/Contents/MacOS/Bench" -batchmode -nographics -benchPasses 1 -benchIters 1 -benchFrameMs 0.2 \
    -benchOut "$raw" -logFile "$OUTDIR/$t.log" > /dev/null 2>&1 &
  pid=$!
  ( w=0; while kill -0 "$pid" 2> /dev/null; do sleep 2; w=$((w + 2)); [ "$w" -ge 900 ] && kill -9 "$pid" 2> /dev/null; done ) &
  wd=$!
  wait "$pid"; rc=$?
  wait "$wd" 2> /dev/null
  set -e
  echo "$t: exit $rc ($up_before)"
  sed -i '' -e "s#$HERE/##g" -e "s#/Users/[^/ ]*/#~/#g" "$raw" 2> /dev/null || true
  python3 - "$raw" "$HERE/results/correctness-$t.md" "$t" "$rc" <<'PY'
import csv, io, re, sys
raw, out, target, rc = sys.argv[1:5]
text = open(raw, encoding="utf-8").read() if __import__("os").path.exists(raw) else ""
lines = ["# Correctness run (not a timing): " + target, "",
         "Written by `smoke.sh`: one player process with tiny iteration counts. Every time is removed; what remains "
         "does not depend on machine load: the checksum verdict of every row, the bytes allocated per operation, and "
         "the probes. Player exit code: " + rc + ".", ""]
if not text:
    lines.append("**No report: the player wrote nothing.**")
else:
    head = text.split("\n### sync\n")[0]
    head = re.sub(r"### S9: first throws in the process\n\n.*?\n\n", "", head, flags=re.S)  # a timing
    head = re.sub(r"- Harness: .*\n", "", head)
    head = head.replace("(partial: measuring)", "").rstrip()
    lines.append(head.replace("## Unity", "## Environment: Unity", 1))
    m = re.search(r"```csv\n(.*?)```", text, re.S)
    lines += ["", "## Rows", "",
              "| Family | Row | d or n | What | B/op | Checksum | Check |", "|---|---|---:|---|---:|---:|---|"]
    if m:
        for r in csv.DictReader(io.StringIO(m.group(1))):
            lines.append(f"| {r['family']} | {r['id']} | {r['depth']} | {r['label']} | {float(r['bytes_per_op']):.0f} | {r['checksum']} | {r['check']} |")
    else:
        lines.append("| (no CSV block: the run did not finish) | | | | | | |")
open(out, "w", encoding="utf-8").write("\n".join(lines) + "\n")
PY
done

# One table of bytes allocated per operation across every target that has a correctness report.
python3 - "$HERE/results" <<'PY'
import glob, os, re, sys
res = sys.argv[1]
order = ["6000.0.85f2-mono", "6000.0.85f2-mono-nopdb", "6000.0.85f2-il2cpp-speed", "6000.0.85f2-il2cpp-size",
         "7000.0.0a23-il2cpp-speed", "7000.0.0a23-coreclr"]
found = [os.path.basename(p)[len("correctness-"):-3] for p in glob.glob(os.path.join(res, "correctness-*.md"))]
targets = [t for t in order if t in found] + sorted(t for t in found if t not in order)
rows, label, env = {}, {}, {}
for t in targets:
    for line in open(os.path.join(res, f"correctness-{t}.md"), encoding="utf-8"):
        if line.startswith("- Runtime:") or line.startswith("- Allocation probe:"):
            env.setdefault(t, []).append(line[2:].strip())
        p = [x.strip() for x in line.split("|")]
        if len(p) > 8 and p[1] in ("sync", "UniTask", "Task", "Awaitable"):
            k = (p[1], p[2], p[3]); rows.setdefault(k, {})[t] = p[5]; label[k] = p[4]
out = ["# Bytes allocated per operation, every target (correctness runs, not a timing)", "",
       "Written by `smoke.sh` from `correctness-<target>.md`. Measured in macOS arm64 release players on an Apple M4 Max "
       "(the machine line of each correctness file). Allocation does not depend on machine load. CoreCLR counts "
       "`GC.GetAllocatedBytesForCurrentThread`; Mono and IL2CPP count managed heap growth with the GC disabled "
       "(Boehm block granularity, so values below about 16 B are noise).", ""]
for t in targets:
    out.append(f"- `{t}`: " + "; ".join(env.get(t, [])))
out += ["", "| Family | Row | d or n | What | " + " | ".join(targets) + " |",
        "|---|---|---:|---|" + "---:|" * len(targets)]
for k, v in rows.items():
    out.append(f"| {k[0]} | {k[1]} | {k[2]} | {label[k]} | " + " | ".join(v.get(t, "-") for t in targets) + " |")
open(os.path.join(res, "allocation.md"), "w", encoding="utf-8").write("\n".join(out) + "\n")
PY
echo "wrote $HERE/results/allocation.md"
