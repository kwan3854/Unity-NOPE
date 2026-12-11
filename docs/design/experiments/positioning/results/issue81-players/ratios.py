#!/usr/bin/env python3
"""Ratios of the purchase rows (positioning harness, group 1, mixed 70/30) over the reports of run.sh (reports/<player>-r<round>.md).
Usage: ratios.py reports [first-round] [last-round]"""
import glob, os, re, statistics as st, sys

D = sys.argv[1]
LO = int(sys.argv[2]) if len(sys.argv) > 2 else 1
HI = int(sys.argv[3]) if len(sys.argv) > 3 else 99
ROWS = {
    "closure": "NOPE 1.4.1, capturing lambdas",
    "state": "NOPE 1.7.0, state overloads",
    "tuple": "NOPE 1.7.0, state overloads, value-tuple state",
    "static": "NOPE 1.4.1, static lambdas",
    "cfe": "CFE 3.7.0, capturing lambdas",
    "base": "baseline (hand-written)",
}
PLAYERS = ["u6-il2cpp", "u6-mono", "u7-coreclr", "u7-il2cpp"]
RATIOS = [("closure", "state"), ("closure", "tuple"), ("state", "static"), ("tuple", "static")]


def parse(path):
    rows = {}
    for line in open(path, encoding="utf-8"):
        m = re.match(r"\| mixed 70/30 \| (.+?) \| ([\d.]+) \| ([\d.]+) \| ([\d.]+) \| (\w+) \|", line)
        if m:
            rows[m.group(1)] = (float(m.group(2)), float(m.group(3)), float(m.group(4)), m.group(5))
    return rows


for p in PLAYERS:
    runs = []
    for f in sorted(glob.glob(os.path.join(D, p + "-r*.md")), key=lambda f: int(re.search(r"-r(\d+)\.md$", f).group(1))):
        r = int(re.search(r"-r(\d+)\.md$", f).group(1))
        if LO <= r <= HI:
            runs.append((r, parse(f)))
    if not runs:
        continue
    print(f"== {p}: rounds {[r for r, _ in runs]}")
    for key in ("base", "closure", "cfe", "state", "tuple", "static"):
        mins = [rows[ROWS[key]][1] for _, rows in runs if ROWS[key] in rows]
        meds = [rows[ROWS[key]][0] for _, rows in runs if ROWS[key] in rows]
        bop = sorted({rows[ROWS[key]][2] for _, rows in runs if ROWS[key] in rows})
        chk = sorted({rows[ROWS[key]][3] for _, rows in runs if ROWS[key] in rows})
        print(f"  {key:8s} min ns {min(mins):7.1f} (rounds {min(mins):.1f}-{max(mins):.1f}); median ns {min(meds):.1f}-{max(meds):.1f}; B/op {bop}; checksum {chk}")
    for a, b in RATIOS:
        per = [rows[ROWS[a]][1] / rows[ROWS[b]][1] for _, rows in runs]
        perm = [rows[ROWS[a]][0] / rows[ROWS[b]][0] for _, rows in runs]
        overall = min(rows[ROWS[a]][1] for _, rows in runs) / min(rows[ROWS[b]][1] for _, rows in runs)
        print(f"  {a}/{b}: min statistic {overall:.2f} (per round {min(per):.2f}-{max(per):.2f}, median {st.median(per):.2f}); medians per round {min(perm):.2f}-{max(perm):.2f}")
