"""#82 diagnosis, before / after building the completed task after the try. Same statistics as il2cpp_ratio.py
(ratio of minimums; median over processes of each process's ratio of medians), plus the per-operator rows of group 4.
Usage: ba_ratio.py DIR"""
import csv, glob, io, os, re, statistics, sys

d = sys.argv[1]
G4 = "4. Async pipeline, every step completes synchronously (cache hit)"
G5 = "5. Async pipeline, two real suspensions per operation"
BASE = "baseline: hand-written async UniTask"
NOPE = "NOPE 1.4.1 on UniTask"
PROTO = "NOPE prototype, sync fast path on UniTask"
D_ROWS = [
    ("proto Ensure", "D: prototype Ensure, PR rest"),
    ("proto Bind", "D: prototype Bind, PR rest"),
    ("proto Map", "D: prototype Map, PR rest"),
    ("proto Match", "D: prototype Match, PR rest"),
    ("PR again", "D: PR again (after the prototype)"),
    ("prototype again", "D: prototype again"),
    ("baseline again", "D: baseline again"),
]
rows = {}
checks = set()
for f in sorted(glob.glob(os.path.join(d, "r*-*.md"))):
    m = re.match(r"r(\d+)-(.+)\.md", os.path.basename(f))
    rnd, player = int(m.group(1)), m.group(2)
    block = open(f).read().split("```csv\n", 1)[1].split("```", 1)[0]
    for r in csv.DictReader(io.StringIO(block)):
        if r["group"] not in (G4, G5): continue
        assert r["checksum"] != "", f
        checks.add((r["group"][:1], r["checksum"]))
        rows.setdefault((player, r["group"], r["lib"]), {})[rnd] = (float(r["median_ns_per_op"]), float(r["min_ns_per_op"]))

def stat(player, group, lib):
    b, n = rows.get((player, group, BASE), {}), rows.get((player, group, lib), {})
    rs = sorted(set(b) & set(n))
    if not rs: return None
    bmin, nmin = min(b[r][1] for r in rs), min(n[r][1] for r in rs)
    med = statistics.median(n[r][0] / b[r][0] for r in rs)
    per = [n[r][1] / b[r][1] for r in rs]
    return dict(n=len(rs), bmin=bmin, nmin=nmin, ratio=nmin / bmin, med=med, lo=min(per), hi=max(per),
                nmed=statistics.median(n[r][0] for r in rs))

for u in ("u6", "u7"):
    for gname, g in (("sync (G4)", G4), ("two suspensions (G5)", G5)):
        for when in ("before", "after"):
            p = f"{u}-{when}"
            s, q = stat(p, g, NOPE), stat(p, g, PROTO)
            if not s: continue
            print(f"{p:10} {gname:21} n={s['n']} base min {s['bmin']:6.1f} | NOPE min {s['nmin']:6.1f} med {s['nmed']:6.1f} | "
                  f"ratio of mins {s['ratio']:.3f} (per process {s['lo']:.2f}-{s['hi']:.2f}), median of ratios of medians {s['med']:.3f}"
                  + (f" | prototype {q['ratio']:.3f} ({q['med']:.3f}), NOPE - prototype {s['nmin'] - q['nmin']:+.1f} ns" if q else ""))
        b, a = stat(f"{u}-before", g, NOPE), stat(f"{u}-after", g, NOPE)
        if b and a:
            print(f"{u:10} {gname:21} after / before: NOPE min {a['nmin'] / b['nmin']:.3f}, NOPE median {a['nmed'] / b['nmed']:.3f}, "
                  f"normalised by each process's baseline {a['ratio'] / b['ratio']:.3f}")
    print()
    for when in ("before", "after"):
        p = f"{u}-{when}"
        nope = stat(p, G4, NOPE)
        if not nope: continue
        parts = []
        for short, lib in D_ROWS:
            s = stat(p, G4, lib)
            if s: parts.append(f"{short} {nope['nmin'] - s['nmin']:+.1f}")
        print(f"{p:10} G4, NOPE min minus row min (ns): " + "; ".join(parts))
    print()
runs = os.path.join(d, "runs.txt")
if os.path.exists(runs):
    lines = open(runs).read().splitlines()
    loads = [float(re.search(r"load=\[([\d.]+)", l).group(1)) for l in lines if "load=[" in l]
    idles = [int(re.search(r"idle_before=(\d+)", l).group(1)) for l in lines if "idle_before=" in l]
    rcs = [l for l in lines if "rc=0" not in l]
    print(f"runs {len(lines)}, non-zero exits {len(rcs)}; load average (1 min) before each run: median {statistics.median(loads):.2f}, "
          f"range {min(loads):.2f}-{max(loads):.2f}; CPU idle before each run: median {statistics.median(idles)}%, range {min(idles)}-{max(idles)}%")
print("distinct checksums per group:", sorted(checks))
