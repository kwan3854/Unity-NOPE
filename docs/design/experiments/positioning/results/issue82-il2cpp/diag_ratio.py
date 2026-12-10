"""#82 diagnosis: per-operator attribution of the gap between the PR's pipeline and the prototype's (group 4).
Usage: diag_ratio.py DIR [player ...]   (reads DIR/r<round>-<player>.md and DIR/runs.txt)"""
import csv, glob, io, os, re, statistics, sys

d = sys.argv[1]
players = sys.argv[2:] or ["u6-diag", "u7-diag"]
G4 = "4. Async pipeline, every step completes synchronously (cache hit)"
BASE = "baseline: hand-written async UniTask"
LIBS = [
    ("baseline", BASE),
    ("PR", "NOPE 1.4.1 on UniTask"),
    ("prototype", "NOPE prototype, sync fast path on UniTask"),
    ("proto unguarded", "NOPE prototype, fast path without the exception guard"),
    ("proto Ensure", "D: prototype Ensure, PR rest"),
    ("proto Bind", "D: prototype Bind, PR rest"),
    ("proto Map", "D: prototype Map, PR rest"),
    ("proto Match", "D: prototype Match, PR rest"),
    ("PR again", "D: PR again (after the prototype)"),
    ("prototype again", "D: prototype again"),
    ("baseline again", "D: baseline again"),
]
rows = {}  # (player, lib) -> {round: (median, min)}
for f in sorted(glob.glob(os.path.join(d, "r*-*.md"))):
    m = re.match(r"r(\d+)-(.+)\.md", os.path.basename(f))
    rnd, player = int(m.group(1)), m.group(2)
    text = open(f).read()
    block = text.split("```csv\n", 1)[1].split("```", 1)[0]
    for r in csv.DictReader(io.StringIO(block)):
        if r["group"] != G4: continue
        assert r["checksum"] != "", f
        rows.setdefault((player, r["lib"]), {})[rnd] = (float(r["median_ns_per_op"]), float(r["min_ns_per_op"]), r["checksum"])

for player in players:
    base = rows.get((player, BASE), {})
    rounds = sorted(base)
    if not rounds: continue
    print(f"== {player}  ({len(rounds)} processes)")
    pr_min = min(rows[(player, LIBS[1][1])][r][1] for r in rounds)
    proto_min = min(rows[(player, LIBS[2][1])][r][1] for r in rounds)
    bmin = min(base[r][1] for r in rounds)
    print(f"{'row':18} {'min ns':>8} {'med of meds':>11} {'min/base':>9} {'med ratio':>9} {'PR - row':>9}  checksum")
    for short, lib in LIBS:
        v = rows.get((player, lib))
        if not v: continue
        mn = min(v[r][1] for r in rounds)
        md = statistics.median(v[r][0] for r in rounds)
        ratios = [v[r][0] / base[r][0] for r in rounds]
        cks = {v[r][2] for r in rounds}
        print(f"{short:18} {mn:8.1f} {md:11.1f} {mn / bmin:9.3f} {statistics.median(ratios):9.3f} {pr_min - mn:9.1f}  {','.join(sorted(cks))}")
    print(f"gap PR - prototype (min): {pr_min - proto_min:.1f} ns")
    print()
runs = os.path.join(d, "runs.txt")
if os.path.exists(runs):
    loads = [float(re.search(r"load=\[([\d.]+)", l).group(1)) for l in open(runs) if "load=[" in l]
    idles = [int(re.search(r"idle_before=(\d+)", l).group(1)) for l in open(runs) if "idle_before=" in l]
    print(f"load average (1 min) before each run: median {statistics.median(loads):.2f}, range {min(loads):.2f}-{max(loads):.2f}; "
          f"CPU idle before each run: median {statistics.median(idles)}%, range {min(idles)}-{max(idles)}%; runs {len(loads)}")
