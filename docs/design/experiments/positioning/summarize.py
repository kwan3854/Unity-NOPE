#!/usr/bin/env python3
"""Builds the cross-runtime summary tables of docs/design/positioning.md from results/*.md.

Each result file ends with a ```csv block (runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,
bytes_per_op,checksum). Usage: python3 summarize.py [results-dir] > results/summary.md
"""
import csv, glob, io, os, re, sys

RESULTS = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "results")

# (file name pattern, column title), in column order
COLUMNS = [
    (r"^coreclr-net9\.md$", ".NET 9 CoreCLR (console)"),
    (r"^unity-7.*-coreclr-player\.md$", "Unity 7 CoreCLR player"),
    (r"^unity-6.*-mono-jit\.md$", "Unity 6 Mono JIT (console)"),
    (r"^unity-6.*-mono-player\.md$", "Unity 6 Mono player"),
    (r"^unity-6.*-il2cpp-player\.md$", "Unity 6 IL2CPP player"),
    (r"^unity-7.*-il2cpp-player\.md$", "Unity 7 IL2CPP player"),
]


def load(path):
    text = open(path, encoding="utf8").read()
    m = re.search(r"```csv\n(.*?)```", text, flags=re.S)
    if not m:
        return None
    rows = {}
    for r in csv.DictReader(io.StringIO(m.group(1))):
        rows[(r["group"], r["scenario"], r["lib"])] = (float(r["median_ns_per_op"]), float(r["min_ns_per_op"]), float(r["bytes_per_op"]))
    return rows


def main():
    files = sorted(os.listdir(RESULTS))
    cols = []
    for pattern, title in COLUMNS:
        for f in files:
            if re.match(pattern, f):
                rows = load(os.path.join(RESULTS, f))
                if rows:
                    cols.append((title, f, rows))
    if not cols:
        sys.exit("no result files with a csv block in " + RESULTS)

    keys = []
    for _, _, rows in cols:
        for k in rows:
            if k not in keys:
                keys.append(k)
    groups = []
    for g, _, _ in keys:
        if g not in groups:
            groups.append(g)
    groups.sort()

    print("Minimum ns per operation over the timed iterations / bytes allocated per operation. "
          "Medians are in the source files: " + ", ".join("`results/%s`" % f for _, f, _ in cols) + ".")
    for g in groups:
        print("\n**" + g + "**\n")
        print("| Scenario | Library | " + " | ".join(t for t, _, _ in cols) + " |")
        print("|---|---|" + "---:|" * len(cols))
        for k in keys:
            if k[0] != g:
                continue
            cells = []
            for _, _, rows in cols:
                if k in rows:
                    _, best, b = rows[k]
                    cells.append("%s / %s" % (fmt_ns(best), fmt_b(b)))
                else:
                    cells.append("n/a")
            print("| %s | %s | %s |" % (k[1], k[2], " | ".join(cells)))


def fmt_ns(v):
    return ("%.1f" % v) if v < 100 else ("%.0f" % v)


def fmt_b(v):
    return "0 B" if v < 0.5 else "%.0f B" % v


if __name__ == "__main__":
    main()
