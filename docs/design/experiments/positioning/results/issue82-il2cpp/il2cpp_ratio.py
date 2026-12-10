"""Ratios of the local IL2CPP series: NOPE / hand-written async UniTask, this PR / v1.6.0.
Usage: il2cpp_ratio.py DIR   (reads DIR/r<round>-<player>.md and DIR/runs.txt)"""
import csv, glob, io, os, re, statistics, sys

d = sys.argv[1]
G4 = "4. Async pipeline, every step completes synchronously (cache hit)"
G5 = "5. Async pipeline, two real suspensions per operation"
BASE = "baseline: hand-written async UniTask"
NOPE = "NOPE 1.4.1 on UniTask"   # label kept by the harness; the rows run the package sources of the build
PROTO = "NOPE prototype, sync fast path on UniTask"
rows = {}  # (player, group, lib) -> list of (round, median, min)
for f in sorted(glob.glob(os.path.join(d, "r*-*.md"))):
    m = re.match(r"r(\d+)-(.+)\.md", os.path.basename(f))
    rnd, player = int(m.group(1)), m.group(2)
    text = open(f).read()
    block = text.split("```csv\n", 1)[1].split("```", 1)[0]
    for r in csv.DictReader(io.StringIO(block)):
        if r["group"] not in (G4, G5) or r["lib"] not in (BASE, NOPE, PROTO): continue
        assert r["checksum"] != "", f
        rows.setdefault((player, r["group"], r["lib"]), []).append((rnd, float(r["median_ns_per_op"]), float(r["min_ns_per_op"])))

def per_round(player, group, lib):
    return {rnd: (med, mn) for rnd, med, mn in rows.get((player, group, lib), [])}

def fmt(x): return f"{x:.3f}"
summary = {}
for player in ("u6-head", "u6-v160", "u7-head", "u7-v160"):
    for gname, group in (("G4 sync", G4), ("G5 two suspensions", G5)):
        b, n, p = per_round(player, group, BASE), per_round(player, group, NOPE), per_round(player, group, PROTO)
        rounds = sorted(set(b) & set(n))
        if not rounds: continue
        rmin = [n[r][1] / b[r][1] for r in rounds]
        rmed = [n[r][0] / b[r][0] for r in rounds]
        bmin, nmin = min(b[r][1] for r in rounds), min(n[r][1] for r in rounds)
        bmedmed, nmedmed = statistics.median(b[r][0] for r in rounds), statistics.median(n[r][0] for r in rounds)
        pr = [p[r][1] / b[r][1] for r in rounds if r in p]
        summary[(player, gname)] = dict(bmin=bmin, nmin=nmin, bmed=bmedmed, nmed=nmedmed, rounds=len(rounds))
        print(f"{player:8} {gname:19} n={len(rounds)}  base min {bmin:7.1f} med {bmedmed:7.1f} | NOPE min {nmin:7.1f} med {nmedmed:7.1f} | "
              f"ratio of mins {fmt(nmin / bmin)}; per-process ratio of mins median {fmt(statistics.median(rmin))} [{fmt(min(rmin))}-{fmt(max(rmin))}]; "
              f"of medians median {fmt(statistics.median(rmed))} [{fmt(min(rmed))}-{fmt(max(rmed))}]"
              + (f" | prototype ratio of mins median {fmt(statistics.median(pr))}" if pr else ""))
print()
for u in ("u6", "u7"):
    for gname in ("G4 sync", "G5 two suspensions"):
        h, v = summary.get((u + "-head", gname)), summary.get((u + "-v160", gname))
        if not h or not v: continue
        print(f"{u} {gname:19} PR / v1.6.0: NOPE min {fmt(h['nmin'] / v['nmin'])}, NOPE median {fmt(h['nmed'] / v['nmed'])}; "
              f"normalized by each process's baseline (ratio of mins) {fmt((h['nmin'] / h['bmin']) / (v['nmin'] / v['bmin']))}")
runs = os.path.join(d, "runs.txt")
if os.path.exists(runs):
    loads = [float(re.search(r"load=\[([\d.]+)", l).group(1)) for l in open(runs) if "load=[" in l]
    idles = [int(re.search(r"idle_before=(\d+)", l).group(1)) for l in open(runs) if "idle_before=" in l]
    print(f"\nload average (1 min) before each run: median {statistics.median(loads):.2f}, range {min(loads):.2f}-{max(loads):.2f}; "
          f"CPU idle before each run: median {statistics.median(idles)}%, range {min(idles)}-{max(idles)}%; runs {len(loads)}")
