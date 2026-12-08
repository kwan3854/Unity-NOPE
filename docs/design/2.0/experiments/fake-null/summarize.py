#!/usr/bin/env python3
"""Merges the probe and bench outputs in results/ into results/matrix.tsv, results/diffs.tsv, results/bench-summary.tsv
and results/summary.md.

Usage: python3 -I summarize.py [results-dir]

summary.md highlights every cell (subject x view x expression) whose result differs
  (a) between the Editor (edit or play mode) and the players of the same Unity major,
  (b) between Unity 6 and Unity 7 (same Editor mode; release players vs release players),
  (c) between scripting backends (players of one major and one configuration),
  (d) between development and release players (same major and backend),
condensed over the views that agree; diffs.tsv lists the same cells one per line. It also has the exception messages,
a classification per subject, the key expressions per subject and the cost tables (min and median over all runs).
"""
import collections
import glob
import os
import re
import statistics
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
RES = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "results")

ORDER = [
    "u6-editor-edit", "u6-editor-play", "u6-editor-playnodr", "u6-mono-dev", "u6-mono-release", "u6-il2cpp-dev", "u6-il2cpp-release",
    "u7-editor-edit", "u7-editor-play", "u7-editor-playnodr", "u7-coreclr-dev", "u7-coreclr-release", "u7-il2cpp-dev", "u7-il2cpp-release",
]
SHORT = {
    "u6-editor-edit": "U6 Ed edit", "u6-editor-play": "U6 Ed play", "u6-editor-playnodr": "U6 Ed play noDR", "u6-mono-dev": "U6 Mono dev",
    "u6-mono-release": "U6 Mono rel", "u6-il2cpp-dev": "U6 IL2CPP dev", "u6-il2cpp-release": "U6 IL2CPP rel",
    "u7-editor-edit": "U7 Ed edit", "u7-editor-play": "U7 Ed play", "u7-editor-playnodr": "U7 Ed play noDR", "u7-coreclr-dev": "U7 CoreCLR dev",
    "u7-coreclr-release": "U7 CoreCLR rel", "u7-il2cpp-dev": "U7 IL2CPP dev", "u7-il2cpp-release": "U7 IL2CPP rel",
}
ABBREV = {"MissingReferenceException": "MRE", "UnassignedReferenceException": "URE",
          "MissingComponentException": "MCE", "NullReferenceException": "NRE"}


def load():
    cells = collections.OrderedDict()   # (group, subject, view, expression) -> {target: (result, message)}
    headers = {}
    targets = []
    for t in ORDER:
        p = os.path.join(RES, t + ".tsv")
        if not os.path.exists(p):
            continue
        targets.append(t)
        headers[t] = []
        with open(p, encoding="utf-8") as f:
            for line in f:
                line = line.rstrip("\n")
                if line.startswith("#"):
                    if not line.startswith("# columns"):
                        headers[t].append(line[2:])
                    continue
                parts = line.split("\t")
                if len(parts) < 8:
                    parts += [""] * (8 - len(parts))
                _, _, group, subject, view, expr, result, message = parts[:8]
                cells.setdefault((group, subject, view, expr), {})[t] = (result, message)
    return targets, headers, cells


def esc(s):
    return s.replace("|", "\\|")


def diff_rows(cells, sides):
    """sides: list of (label, [targets]); a cell is reported when the sets of results differ between sides."""
    out = []
    for key, by_t in cells.items():
        vals = []
        for label, ts in sides:
            present = [by_t[t][0] for t in ts if t in by_t]
            if not present:
                vals = None
                break
            vals.append(" / ".join(sorted(set(present))))
        if vals is not None and len(set(vals)) > 1:
            out.append((key, vals))
    return out


def short_value(v):
    for k, a in ABBREV.items():
        v = v.replace("throws " + k, "throws " + a)
    return v


def condensed_table(rows, labels, all_views):
    """One line per (subject, values): the expressions and the views (static types) that differ in exactly that way.
    diffs.tsv keeps the exact (view, expression) pairs."""
    if not rows:
        return "No differences.\n"
    merged = collections.OrderedDict()
    for (g, s, v, e), vals in rows:
        exprs, views = merged.setdefault((g, s, tuple(vals)), ([], []))
        if e not in exprs:
            exprs.append(e)
        if v not in views:
            views.append(v)
    lines = ["| group | subject | expressions | views | " + " | ".join(labels) + " |",
             "|---|---|---|---|" + "---|" * len(labels)]
    for (g, s, vals), (exprs, views) in merged.items():
        n_all = len(all_views.get((g, s), ()))
        vtxt = "all %d" % n_all if n_all > 2 and len(views) == n_all else ", ".join(views)
        lines.append("| " + " | ".join(esc(x) for x in (g, s, "<br>".join("`%s`" % x for x in exprs), vtxt)) + " | " +
                     " | ".join(esc(short_value(x)) for x in vals) + " |")
    return "\n".join(lines) + "\n"


def classify(per_e, t):
    eq, isn = per_e.get("x == null"), per_e.get("x is null")
    if eq is None or isn is None or t not in eq or t not in isn:
        return None
    a, b = eq[t][0], isn[t][0]
    c = {("true", "true"): "null", ("true", "false"): "fake", ("false", "false"): "live"}.get((a, b), "?(%s,%s)" % (a, b))
    nm = per_e.get("x.name") or per_e.get("x.Name") or per_e.get("x.ToString()")
    if nm is not None and t in nm:
        r = nm[t][0]
        c += "/" + (ABBREV.get(r[7:], r[7:]) if r.startswith("throws ") else "ok")
    return c


def grouped_values(by_t, targets):
    """'value [targets]' lines, targets with the same value together, in target order."""
    groups = collections.OrderedDict()
    for t in targets:
        groups.setdefault(by_t.get(t, ("-",))[0], []).append(SHORT[t])
    if len(groups) == 1:
        return next(iter(groups))
    return "<br>".join("%s: %s" % (", ".join(ts), v) for v, ts in groups.items())


# ------------------------------------------------------------------ bench
def load_bench():
    """bench-<target>.tsv and bench-<target>-run<N>.tsv -> {target: {case: [(min, median, detail), ...]}}"""
    out = collections.OrderedDict()
    meta = {}
    files = sorted(glob.glob(os.path.join(RES, "bench-*.tsv")))
    for p in files:
        name = os.path.basename(p)[6:-4]
        if name == "summary":
            continue
        t = re.sub(r"-run\d+$", "", name)
        with open(p, encoding="utf-8") as f:
            for line in f:
                line = line.rstrip("\n")
                if line.startswith("# bench:"):
                    meta.setdefault(t, set()).add(line[2:])
                if line.startswith("#") or not line.strip():
                    continue
                parts = line.split("\t")
                if len(parts) < 5:
                    continue
                try:
                    mn, md = float(parts[3]), float(parts[4])
                except ValueError:
                    continue
                out.setdefault(t, collections.OrderedDict()).setdefault(parts[1], []).append((mn, md, parts[2]))
    return out, meta


def main():
    targets, headers, cells = load()
    if not targets:
        print("no result files in", RES)
        return 1

    with open(os.path.join(RES, "matrix.tsv"), "w", encoding="utf-8") as f:
        f.write("# one row per cell; one column per target: result (exception messages are in the per-target files)\n")
        f.write("group\tsubject\tview\texpression\t" + "\t".join(targets) + "\n")
        for (g, s, v, e), by_t in cells.items():
            f.write("\t".join((g, s, v, e)) + "\t" + "\t".join(by_t.get(t, ("-", ""))[0] for t in targets) + "\n")

    all_views = collections.OrderedDict()
    for (g, s, v, e) in cells:
        all_views.setdefault((g, s), [])
        if v not in all_views[(g, s)]:
            all_views[(g, s)].append(v)

    def present(ts):
        return [t for t in ts if t in targets]

    comparisons = []   # (title, sides)
    for major in ("u6", "u7"):
        eds = present([major + "-editor-edit", major + "-editor-play", major + "-editor-playnodr"])
        pls = present([t for t in ORDER if t.startswith(major) and "editor" not in t])
        if eds and pls:
            comparisons.append(("(a) %s: Editor differs from players" % major.upper(),
                                [(SHORT[t], [t]) for t in eds] + [("players (all)", pls)]))
    for major in ("u6", "u7"):
        eds = present([major + "-editor-edit", major + "-editor-play", major + "-editor-playnodr"])
        if len(eds) >= 2:
            comparisons.append(("(a') %s: Editor modes differ (edit, play, play without domain reload)" % major.upper(),
                                [(SHORT[t], [t]) for t in eds]))
    for title, a, b in (("Editor edit mode", ["u6-editor-edit"], ["u7-editor-edit"]),
                        ("Editor play mode", ["u6-editor-play"], ["u7-editor-play"]),
                        ("Editor play mode without domain reload", ["u6-editor-playnodr"], ["u7-editor-playnodr"]),
                        ("release players", ["u6-mono-release", "u6-il2cpp-release"], ["u7-coreclr-release", "u7-il2cpp-release"]),
                        ("development players", ["u6-mono-dev", "u6-il2cpp-dev"], ["u7-coreclr-dev", "u7-il2cpp-dev"])):
        a, b = present(a), present(b)
        if a and b:
            comparisons.append(("(b) Unity 6 differs from Unity 7, " + title,
                                [("U6 " + ", ".join(SHORT[t] for t in a), a), ("U7 " + ", ".join(SHORT[t] for t in b), b)]))
    for ts in (["u6-mono-release", "u6-il2cpp-release"], ["u7-coreclr-release", "u7-il2cpp-release"],
               ["u6-mono-dev", "u6-il2cpp-dev"], ["u7-coreclr-dev", "u7-il2cpp-dev"]):
        ts = present(ts)
        if len(ts) == 2:
            comparisons.append(("(c) backends: %s vs %s" % (SHORT[ts[0]], SHORT[ts[1]]), [(SHORT[t], [t]) for t in ts]))
    for major, bes in (("u6", ("mono", "il2cpp")), ("u7", ("coreclr", "il2cpp"))):
        for be in bes:
            ts = present(["%s-%s-dev" % (major, be), "%s-%s-release" % (major, be)])
            if len(ts) == 2:
                comparisons.append(("(d) development vs release: %s vs %s" % (SHORT[ts[0]], SHORT[ts[1]]),
                                    [(SHORT[t], [t]) for t in ts]))

    md = ["# Fake null: consolidated results\n",
          "Generated by `summarize.py` from `results/<target>.tsv` and `results/bench-*.tsv`. Every value below is "
          "**measured** (the README has the commands). `matrix.tsv` has every cell for every target, `diffs.tsv` every "
          "differing cell of the comparisons below, one per line; the per-target files have the exception messages.\n",
          "## Targets\n"]
    for t in targets:
        md.append("- **%s** (`%s.tsv`): %s" % (t, t, "; ".join(h for h in headers[t] if not h.startswith("target:"))))
    md.append("")
    md.append("## Comparisons\n")
    md.append("Cells are condensed: one line per (subject, expression, values) with the views (static types) that "
              "behave that way. Unity 7 has no `GetInstanceID()`: its rows call `GetEntityId()`, so U6/U7 "
              "comparisons skip those expressions (counted separately).\n")
    md.append("| comparison | differing cells |")
    md.append("|---|---|")
    computed = []
    with open(os.path.join(RES, "diffs.tsv"), "w", encoding="utf-8") as f:
        f.write("# one line per differing cell; the 'values' column has one entry per side, in the order of the 'sides' column\n")
        f.write("comparison\tgroup\tsubject\tview\texpression\tsides\tvalues\n")
        for title, sides in comparisons:
            rows = diff_rows(cells, sides)
            skipped = 0
            if title.startswith("(b)"):
                skipped = sum(1 for r in rows if "GetInstanceID" in r[0][3])
                rows = [r for r in rows if "GetInstanceID" not in r[0][3]]
            computed.append((title, sides, rows, skipped))
            for (g, s, v, e), vals in rows:
                f.write("\t".join((title, g, s, v, e, " || ".join(l for l, _ in sides), " || ".join(vals))) + "\n")
            md.append("| %s | %d%s |" % (esc(title), len(rows), " (+%d GetInstanceID/GetEntityId)" % skipped if skipped else ""))
    md.append("")
    for title, sides, rows, skipped in computed:
        md.append("### %s (%d cells)\n" % (title, len(rows)))
        md.append(condensed_table(rows, [l for l, _ in sides], all_views))

    # exception messages
    md.append("## Exception messages\n")
    md.append("Every distinct (exception type, first line of the message) pair, with the number of cells per target. "
              "A trailing period is ignored.\n")
    variants = collections.OrderedDict()
    for key, by_t in cells.items():
        for t in targets:
            if t in by_t and by_t[t][0].startswith("throws"):
                k = (by_t[t][0][7:], by_t[t][1].rstrip("."))
                variants.setdefault(k, collections.OrderedDict()).setdefault(t, 0)
                variants[k][t] += 1
    md.append("| exception | first line of message | cells per target |")
    md.append("|---|---|---|")
    for (etype, msg), per_t in sorted(variants.items()):
        md.append("| %s | %s | %s |" % (esc(etype), esc(msg), esc(", ".join("%s: %d" % (SHORT[t], n) for t, n in per_t.items()))))
    md.append("")
    md.append("### Cells whose exception message differs between targets that throw the same type\n")
    rows = []
    for key, by_t in cells.items():
        bytype = collections.OrderedDict()
        for t in targets:
            if t in by_t and by_t[t][0].startswith("throws"):
                bytype.setdefault(by_t[t][0], collections.OrderedDict()).setdefault(by_t[t][1].rstrip("."), []).append(SHORT[t])
        for etype, msgs in bytype.items():
            if len(msgs) > 1:
                rows.append((key, etype, msgs))
    if not rows:
        md.append("None.\n")
    else:
        md.append("| group | subject | view | expression | exception | variants |")
        md.append("|---|---|---|---|---|---|")
        for (g, s_, v, e), etype, msgs in rows:
            md.append("| " + " | ".join(esc(x) for x in (g, s_, v, e, etype[7:])) + " | " +
                      "<br>".join(esc("[" + ", ".join(ts) + "] " + m) for m, ts in msgs.items()) + " |")
        md.append("")

    # classification
    md.append("## Classification per subject\n")
    md.append("From `x == null` and `x is null` in the row's own static type: **null** = genuine null (both true), "
              "**fake** = a non-null managed object that `==` reports as null, **live** = neither; then what `x.name` "
              "does: MRE = MissingReferenceException, URE = UnassignedReferenceException, MCE = MissingComponentException, "
              "NRE = NullReferenceException, ok = returns a value. `-` = not run on that target.\n")
    md.append("| group | subject | view | " + " | ".join(SHORT[t] for t in targets) + " |")
    md.append("|---|---|---|" + "---|" * len(targets))
    by_row = collections.OrderedDict()
    for (g, s_, v, e), by_t in cells.items():
        by_row.setdefault((g, s_, v), {})[e] = by_t
    for (g, s_, v), per_e in by_row.items():
        if "x == null" not in per_e or "x is null" not in per_e:
            continue
        md.append("| " + " | ".join(esc(x) for x in (g, s_, v)) + " | " +
                  " | ".join(classify(per_e, t) or "-" for t in targets) + " |")
    md.append("")

    # key expressions
    key_exprs = ["x == null", "x is null", "x?.name", "x ?? fallback", "x.Equals(null)", "if (x)", "x.name"]
    md.append("## Key expressions per subject (all targets)\n")
    md.append("Static type = the `view` column. A cell with one value means all targets agree; otherwise the targets "
              "are grouped by value.\n")
    md.append("| group | subject | view | " + " | ".join("`%s`" % e for e in key_exprs) + " |")
    md.append("|---|---|---|" + "---|" * len(key_exprs))
    seen = collections.OrderedDict()
    for (g, s, v, e), by_t in cells.items():
        if e in key_exprs:
            seen.setdefault((g, s, v), {})[e] = by_t
    for (g, s, v), per_e in seen.items():
        row = [grouped_values(per_e[e], targets) if e in per_e else "" for e in key_exprs]
        md.append("| " + " | ".join(esc(x) for x in (g, s, v)) + " | " + " | ".join(esc(x) for x in row) + " |")
    md.append("")

    # bench
    bench, meta = load_bench()
    if bench:
        bts = [t for t in ORDER if t in bench] + [t for t in bench if t not in ORDER]
        md.append("## Cost per call (ns), min over all samples of all runs / median of the per-run medians\n")
        md.append("Each run: passes x samples per pass x calls per sample as in `# bench:` (runs per target: %s). "
                  "Editor rows are Debug-mode Editor code and are not comparable with players.\n"
                  % ", ".join("%s %d" % (SHORT.get(t, t), len(next(iter(bench[t].values())))) for t in bts))
        cases = []
        for t in bts:
            for c in bench[t]:
                if c not in cases:
                    cases.append(c)
        md.append("| case | " + " | ".join(SHORT.get(t, t) for t in bts) + " |")
        md.append("|---|" + "---|" * len(bts))
        with open(os.path.join(RES, "bench-summary.tsv"), "w", encoding="utf-8") as f:
            f.write("# min = minimum over all runs of the per-run minimum; median = median of the per-run medians; runs = number of runs\n")
            f.write("target\tcase\tdetail\tmin_ns\tmedian_ns\truns\tper_run_min_ns\n")
            for c in cases:
                row = []
                for t in bts:
                    r = bench[t].get(c)
                    if not r:
                        row.append("-")
                        continue
                    mn = min(x[0] for x in r)
                    md_ = statistics.median(x[1] for x in r)
                    row.append("%.2f / %.2f" % (mn, md_))
                    f.write("%s\t%s\t%s\t%.3f\t%.3f\t%d\t%s\n" % (t, c, r[0][2], mn, md_, len(r), ",".join("%.3f" % x[0] for x in r)))
                md.append("| %s | %s |" % (esc(c), " | ".join(row)))
        md.append("")

    with open(os.path.join(RES, "summary.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(md))
    print("wrote summary.md, matrix.tsv, diffs.tsv, bench-summary.tsv;", len(cells), "cells,", len(targets), "targets")
    return 0


if __name__ == "__main__":
    sys.exit(main())
