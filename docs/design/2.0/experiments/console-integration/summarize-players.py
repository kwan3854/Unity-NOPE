#!/usr/bin/env python3
"""Merge the cost tables of all player runs into one table.

usage: python3 -I summarize-players.py results/   ->  writes results/player-cost-summary.md

For every (build tag, group, case) it reports the minimum of the per-run ns_min, the median of the per-run
ns_median and the minimum bytes/op, over the three runs of each player (each run: 7 interleaved passes).
"""
import glob
import os
import re
import statistics
import sys

ORDER = ["u6-il2cpp-rel", "u6-il2cpp-dev", "u7-coreclr-rel", "u7-coreclr-dev", "u7-il2cpp-rel", "u7-il2cpp-dev"]


def read_runs(results):
    data = {}   # (tag, group, case) -> list of (ns_min, ns_median, bytes)
    headers = {}
    uptimes = {}  # tag -> ["run N: before | after"]
    for path in sorted(glob.glob(os.path.join(results, "player-*-run*.tsv"))):
        m = re.match(r"player-(.+)-run(\d+)\.tsv$", os.path.basename(path))
        if not m:
            continue
        tag = m.group(1)
        with open(path, encoding="utf-8") as f:
            for line in f:
                cols = line.rstrip("\n").split("\t")
                if len(cols) == 2 and cols[0] in ("unity", "framework", "backend", "isDebugBuild", "stackTraceLogType.Error"):
                    headers.setdefault(tag, {})[cols[0]] = cols[1]
                if len(cols) == 2 and cols[0] in ("uptime.before", "uptime.after"):
                    uptimes.setdefault(tag, []).append("run %s %s: %s" % (m.group(2), cols[0][7:], cols[1].strip()))
                if len(cols) != 8 or cols[0] == "label":
                    continue
                key = (tag, cols[1], cols[2])
                data.setdefault(key, []).append((float(cols[5]), float(cols[6]), float(cols[7])))
    return data, headers, uptimes


def main():
    results = sys.argv[1] if len(sys.argv) > 1 else "results"
    data, headers, uptimes = read_runs(results)
    tags = [t for t in ORDER if any(k[0] == t for k in data)]
    out = ["# Player cost per call (merged over runs)", "",
           "Cells: ns per call, minimum of the per-run minima / median of the per-run medians; B = bytes per call",
           "(minimum over runs). Each run: 7 interleaved passes after 3 warm-up rounds.", ""]
    for t in tags:
        h = headers.get(t, {})
        out.append("- `%s`: unity %s, %s, backend %s, isDebugBuild %s, default stackTraceLogType.Error %s" % (
            t, h.get("unity"), h.get("framework"), h.get("backend"), h.get("isDebugBuild"), h.get("stackTraceLogType.Error")))
    out.append("")
    out.append("`uptime` around each run (a run without these lines was not made by time-players.sh: treat its timings as")
    out.append("taken on a loaded machine):")
    out.append("")
    for t in tags:
        for u in uptimes.get(t, ["(no uptime recorded)"]):
            out.append("- `%s` %s" % (t, u))
    out.append("")
    cases = []
    for k in data:
        if (k[1], k[2]) not in cases:
            cases.append((k[1], k[2]))
    runs_seen = sorted({len(v) for v in data.values()})
    out.append("Runs per player and case: %s." % ", ".join(str(r) for r in runs_seen))
    out.append("")
    for title, pick in (("Capture (g)", lambda g: g == "capture"), ("Log call", lambda g: g != "capture")):
        out.append("### " + title)
        out.append("")
        out.append("| setting | case | " + " | ".join(tags) + " |")
        out.append("|---|---|" + "---|" * len(tags))
        for group, case in cases:
            if not pick(group):
                continue
            cells = []
            for t in tags:
                runs = data.get((t, group, case))
                if not runs:
                    cells.append("-")
                    continue
                ns_min = min(r[0] for r in runs)
                ns_med = statistics.median(r[1] for r in runs)
                b = min(r[2] for r in runs)
                cells.append("%s / %s, %s B" % (fmt(ns_min), fmt(ns_med), fmt(b)))
            out.append("| %s | %s | %s |" % (group.replace("log/", ""), case, " | ".join(cells)))
        out.append("")
    path = os.path.join(results, "player-cost-summary.md")
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(out) + "\n")
    print("wrote " + path)


def fmt(v):
    if v >= 1000:
        return "{:,.0f}".format(v)
    return "{:.1f}".format(v)


if __name__ == "__main__":
    main()
