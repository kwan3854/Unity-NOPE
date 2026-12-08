#!/usr/bin/env python3
"""Derives the committed result files from the raw per-target probe tables.

Usage: python3 -I summarize.py [raw-dir] [results-dir]      (defaults: work/raw and results)

Inputs : work/raw/<target>.tsv, one line per cell (target, mode, group, subject, view, expression, result, message),
         about 400 kB each, git-ignored; results/bench-<target>-run<N>.tsv from bench.sh (if any).
Outputs (each well under 200 kB):
  results/table.tsv     one row per (group, subject, view), one column per expression; a cell holds the value when
                        all targets agree, else "codes: value | codes: value" (target codes in the header)
  results/library.tsv   the same for group L (generic library checks over many T)
  results/messages.tsv  every distinct (exception type, first line of message): its id (#n in the tables) and targets
  results/summary.md    (a) Editor vs players, (a') Editor modes, (b) Unity 6 vs 7, (c) backends, (d) dev vs release,
                        condensed; exception messages; a classification per subject; bench tables (if any)
"""
import collections
import glob
import os
import re
import statistics
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
RAW = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "work", "raw")
RES = sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, "results")

# target -> (code, long name)
TARGETS = collections.OrderedDict([
    ("u6-editor-edit", ("E6e", "U6 Editor, edit mode")),
    ("u6-editor-play", ("E6p", "U6 Editor, play mode")),
    ("u6-editor-playnodr", ("E6n", "U6 Editor, play mode, domain reload disabled")),
    ("u6-mono-dev", ("M6d", "U6 Mono player, development")),
    ("u6-mono-release", ("M6r", "U6 Mono player, release")),
    ("u6-il2cpp-dev", ("I6d", "U6 IL2CPP player, development")),
    ("u6-il2cpp-release", ("I6r", "U6 IL2CPP player, release")),
    ("u7-editor-edit", ("E7e", "U7 Editor, edit mode")),
    ("u7-editor-play", ("E7p", "U7 Editor, play mode")),
    ("u7-editor-playnodr", ("E7n", "U7 Editor, play mode, domain reload disabled")),
    ("u7-coreclr-dev", ("C7d", "U7 CoreCLR player, development")),
    ("u7-coreclr-release", ("C7r", "U7 CoreCLR player, release")),
    ("u7-il2cpp-dev", ("I7d", "U7 IL2CPP player, development")),
    ("u7-il2cpp-release", ("I7r", "U7 IL2CPP player, release")),
])
ABBREV = {"MissingReferenceException": "MRE", "UnassignedReferenceException": "URE",
          "MissingComponentException": "MCE", "NullReferenceException": "NRE",
          "InvalidOperationException": "IOE", "ArgumentException": "AE"}
MAIN_EXPRS = ["x == null", "x != null", "(object)x == null", "ReferenceEquals(x, null)", "x is null", "x is not null",
              "x is { }", "x is UnityEngine.Object", "x is var y && y != null", 'x switch { null => "null", _ => "obj" }',
              "x?.name", "x?.GetInstanceID()", "x ?? fallback", "x ??= fallback", "x.Equals(null)", "Equals(x, null)",
              "EqualityComparer<T>.Default.Equals(x, null)", "if (x)", "x.name", "x.GetHashCode()", "x.GetInstanceID()",
              "x.ToString()", "x?.ToString()", "x.gameObject", "x.transform", "x.enabled", "x.destroyCancellationToken",
              "x?.Name", "x.Name", "x?.Ping()", "x.Ping()"]


def is_editor(t):
    return "-editor-" in t


def load():
    cells = collections.OrderedDict()   # (group, subject, view, expression) -> {target: (result, message)}
    headers, targets = {}, []
    for t in TARGETS:
        p = os.path.join(RAW, t + ".tsv")
        if not os.path.exists(p):
            continue
        targets.append(t)
        headers[t] = []
        with open(p, encoding="utf-8") as f:
            for line in f:
                line = line.rstrip("\n")
                if line.startswith("#"):
                    if not line.startswith("# columns") and not line.startswith("# target"):
                        headers[t].append(line[2:])
                    continue
                parts = (line.split("\t") + [""] * 8)[:8]
                _, _, group, subject, view, expr, result, message = parts
                cells.setdefault((group, subject, view, expr), {})[t] = (result, message.rstrip("."))
    return targets, headers, cells


class Encoder:
    """Short value strings: exception names abbreviated, '#n' = message id, targets merged into codes and aliases."""

    def __init__(self, targets):
        self.targets = targets
        self.msg_ids = collections.OrderedDict()     # (type, message) -> id
        self.msg_targets = collections.defaultdict(collections.Counter)
        code = {t: TARGETS[t][0] for t in targets}
        self.code = code
        ed = [t for t in targets if is_editor(t)]
        pl = [t for t in targets if not is_editor(t)]
        self.aliases = [("Ed", set(ed)), ("Pl", set(pl)),
                        ("Ed6", {t for t in ed if t.startswith("u6")}), ("Ed7", {t for t in ed if t.startswith("u7")}),
                        ("Pl6", {t for t in pl if t.startswith("u6")}), ("Pl7", {t for t in pl if t.startswith("u7")})]
        self.aliases = [(a, s) for a, s in self.aliases if len(s) > 1]

    def value(self, t, rm):
        r, m = rm
        if r.startswith("throws "):
            etype = r[7:]
            if ": " in etype and not m:      # a few rows record "throws Type: message" in the result column
                etype, m = etype.split(": ", 1)
                m = m.rstrip(".")
            k = (etype, m)
            if k not in self.msg_ids:
                self.msg_ids[k] = len(self.msg_ids) + 1
            self.msg_targets[k][t] += 1
            return "throws %s#%d" % (ABBREV.get(etype, etype), self.msg_ids[k])
        return r

    def targets_text(self, ts):
        ts = set(ts)
        if ts == set(self.targets):
            return "all"
        parts = []
        for a, s in self.aliases:
            if s and s <= ts:
                parts.append(a)
                ts -= s
        parts += [self.code[t] for t in self.targets if t in ts]
        return ",".join(parts)

    def cell(self, by_t):
        groups = collections.OrderedDict()
        for t in self.targets:
            if t in by_t:
                groups.setdefault(self.value(t, by_t[t]), []).append(t)
        if len(groups) == 1 and len(next(iter(groups.values()))) == len(self.targets):
            return next(iter(groups))
        return " | ".join("%s: %s" % (self.targets_text(ts), v) for v, ts in groups.items())


def esc(s):
    return s.replace("|", "\\|")


def short(v):
    for k, a in ABBREV.items():
        v = v.replace("throws " + k, "throws " + a)
    return v


def diff_rows(cells, sides, skip_expr=None):
    out = []
    for key, by_t in cells.items():
        if skip_expr and skip_expr(key[3]):
            continue
        vals = []
        for label, ts in sides:
            present = [by_t[t][0] for t in ts if t in by_t]
            if not present:
                vals = None
                break
            vals.append(" / ".join(sorted(set(short(x) for x in present))))
        if vals is not None and len(set(vals)) > 1:
            out.append((key, vals))
    return out


def condensed(rows, labels):
    """One line per (subject, values): the expressions and views that differ in exactly that way."""
    if not rows:
        return ["No differences.", ""]
    merged = collections.OrderedDict()
    for (g, s, v, e), vals in rows:
        exprs, views = merged.setdefault((g, s, tuple(vals)), ([], []))
        if e not in exprs:
            exprs.append(e)
        if v not in views:
            views.append(v)
    lines = ["| subject | expressions | views | " + " | ".join(labels) + " |", "|---|---|---|" + "---|" * len(labels)]
    for (g, s, vals), (exprs, views) in merged.items():
        lines.append("| %s: %s | %s | %s | %s |" % (esc(g.split(" ")[0]), esc(s), "<br>".join("`%s`" % esc(x) for x in exprs),
                                                   esc(", ".join(views)), " | ".join(esc(x) for x in vals)))
    return lines + [""]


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


def load_bench():
    out = collections.OrderedDict()
    info = collections.OrderedDict()
    for p in sorted(glob.glob(os.path.join(RES, "bench-*-run*.tsv"))):
        name = os.path.basename(p)[6:-4]
        t = re.sub(r"-run\d+$", "", name)
        lines = open(p, encoding="utf-8").read().splitlines()
        info.setdefault(t, []).append((name, [l[2:] for l in lines if l.startswith("# uptime") or l.startswith("# WARNING")]))
        for line in lines:
            if line.startswith("#") or not line.strip():
                continue
            parts = line.split("\t")
            try:
                mn, md = float(parts[3]), float(parts[4])
            except (IndexError, ValueError):
                continue
            out.setdefault(t, collections.OrderedDict()).setdefault(parts[1], []).append((mn, md, parts[2]))
    return out, info


def main():
    targets, headers, cells = load()
    if not targets:
        print("no result files in", RAW)
        return 1
    enc = Encoder(targets)
    codes_line = "# targets: " + "; ".join("%s = %s" % (TARGETS[t][0], TARGETS[t][1]) for t in targets)
    alias_line = "# aliases: all = every target; " + "; ".join("%s = %s" % (a, ",".join(enc.code[t] for t in targets if t in s))
                                                              for a, s in enc.aliases)
    legend = ("# a cell holds the value when every target agrees, else 'targets: value | targets: value'; "
              "'throws MRE#3' = exception type (MRE MissingReferenceException, URE UnassignedReferenceException, "
              "MCE MissingComponentException, NRE NullReferenceException, IOE InvalidOperationException) and the id of "
              "its message in messages.tsv; empty = not evaluated for that row")

    # ---- table.tsv / library.tsv
    rows = collections.OrderedDict()
    for (g, s, v, e), by_t in cells.items():
        rows.setdefault((g, s, v), collections.OrderedDict())[e] = by_t
    lib_exprs = []
    for (g, s, v, e) in cells:
        if g.startswith("L") and e not in lib_exprs:
            lib_exprs.append(e)
    with open(os.path.join(RES, "table.tsv"), "w", encoding="utf-8") as f, \
            open(os.path.join(RES, "library.tsv"), "w", encoding="utf-8") as fl:
        for out in (f, fl):
            out.write(codes_line + "\n" + alias_line + "\n" + legend + "\n")
        f.write("# 'other' holds the row's remaining expressions as 'expression = cell' separated by ' ;; '\n")
        f.write("group\tsubject\tview\t" + "\t".join(MAIN_EXPRS) + "\tother\n")
        fl.write("subject\tT\t" + "\t".join(lib_exprs) + "\n")
        for (g, s, v), per_e in rows.items():
            if g.startswith("L"):
                fl.write("\t".join([s, v] + [enc.cell(per_e[e]) if e in per_e else "" for e in lib_exprs]) + "\n")
                continue
            other = " ;; ".join("%s = %s" % (e, enc.cell(by_t)) for e, by_t in per_e.items() if e not in MAIN_EXPRS)
            f.write("\t".join([g, s, v] + [enc.cell(per_e[e]) if e in per_e else "" for e in MAIN_EXPRS] + [other]) + "\n")

    with open(os.path.join(RES, "messages.tsv"), "w", encoding="utf-8") as f:
        f.write(codes_line + "\n# first line of each exception message (a trailing period removed); cells = how many cells "
                "per target threw it\nid\texception\tmessage\tcells\n")
        for (etype, msg), i in enc.msg_ids.items():
            per_t = enc.msg_targets[(etype, msg)]
            f.write("%d\t%s\t%s\t%s\n" % (i, etype, msg, ", ".join("%s %d" % (enc.code[t], n) for t, n in per_t.items())))

    # ---- summary.md
    md = ["# Fake null: consolidated results\n",
          "Generated by `summarize.py` from the raw per-target tables in `work/raw/` (git-ignored, about 400 kB each). "
          "Every value is **measured**; the README has the commands. `table.tsv` and `library.tsv` hold every cell of every "
          "target, `messages.tsv` every exception message.\n", "## Targets\n"]
    for t in targets:
        md.append("- **%s** `%s`: %s" % (TARGETS[t][0], t, "; ".join(headers[t])))
    md.append("")

    def present(ts):
        return [t for t in ts if t in targets]

    def code(t):
        return TARGETS[t][0]

    is_id = (lambda e: "GetInstanceID" in e)
    comparisons = []
    eds = present([m + "-editor-" + k for m in ("u6", "u7") for k in ("edit", "play", "playnodr")])
    pls6 = present(["u6-mono-dev", "u6-mono-release", "u6-il2cpp-dev", "u6-il2cpp-release"])
    pls7 = present(["u7-coreclr-dev", "u7-coreclr-release", "u7-il2cpp-dev", "u7-il2cpp-release"])
    if eds and (pls6 or pls7):
        sides = [(code(t), [t]) for t in eds]
        if pls6:
            sides.append(("U6 players", pls6))
        if pls7:
            sides.append(("U7 players", pls7))
        comparisons.append(("(a) Editor (each mode) vs players", sides, None))
    for m in ("u6", "u7"):
        e = present([m + "-editor-edit", m + "-editor-play", m + "-editor-playnodr"])
        if len(e) >= 2:
            comparisons.append(("(a') %s Editor: edit vs play vs play without domain reload" % m.upper(), [(code(t), [t]) for t in e], None))
        e = present([m + "-editor-play", m + "-editor-playnodr"])
        if len(e) == 2:
            comparisons.append(("(a') %s Editor: play mode with vs without domain reload" % m.upper(), [(code(t), [t]) for t in e], None))
    for title, a, b in (("Editor edit mode", ["u6-editor-edit"], ["u7-editor-edit"]),
                        ("Editor play mode", ["u6-editor-play"], ["u7-editor-play"]),
                        ("Editor play mode, no domain reload", ["u6-editor-playnodr"], ["u7-editor-playnodr"]),
                        ("all players", pls6, pls7)):
        a, b = present(a), present(b)
        if a and b:
            comparisons.append(("(b) Unity 6 vs Unity 7, " + title, [("U6 " + ",".join(code(t) for t in a), a),
                                                                       ("U7 " + ",".join(code(t) for t in b), b)], is_id))
    for ts in (["u6-mono-release", "u6-il2cpp-release"], ["u6-mono-dev", "u6-il2cpp-dev"],
               ["u7-coreclr-release", "u7-il2cpp-release"], ["u7-coreclr-dev", "u7-il2cpp-dev"]):
        ts = present(ts)
        if len(ts) == 2:
            comparisons.append(("(c) backends %s vs %s" % (code(ts[0]), code(ts[1])), [(code(t), [t]) for t in ts], None))
    for m, bes in (("u6", ("mono", "il2cpp")), ("u7", ("coreclr", "il2cpp"))):
        for be in bes:
            ts = present(["%s-%s-dev" % (m, be), "%s-%s-release" % (m, be)])
            if len(ts) == 2:
                comparisons.append(("(d) development vs release %s vs %s" % (code(ts[0]), code(ts[1])), [(code(t), [t]) for t in ts], None))

    computed = [(title, sides, diff_rows(cells, sides, skip)) for title, sides, skip in comparisons]
    md.append("## Comparisons\n")
    md.append("A cell counts as different when the sets of results differ between the sides. Unity 7 has no "
              "`GetInstanceID()` (its rows call `GetEntityId()`), so the U6/U7 comparisons skip those two expressions. "
              "Tables are condensed: one line per (subject, values), listing the expressions and views (static types) "
              "that differ in exactly that way.\n")
    md.append("| comparison | differing cells |\n|---|---|")
    for title, sides, rows_ in computed:
        md.append("| %s | %d |" % (esc(title), len(rows_)))
    md.append("")
    for title, sides, rows_ in computed:
        md.append("### %s (%d cells)\n" % (title, len(rows_)))
        md.extend(condensed(rows_, [l for l, _ in sides]))

    md.append("## Exception messages (first line; `messages.tsv` has the ids)\n")
    md.append("| id | exception | message | cells per target |\n|---|---|---|---|")
    for (etype, msg), i in enc.msg_ids.items():
        per_t = enc.msg_targets[(etype, msg)]
        md.append("| %d | %s | %s | %s |" % (i, etype, esc(msg), ", ".join("%s %d" % (enc.code[t], n) for t, n in per_t.items())))
    md.append("")
    same_type = []
    for key, by_t in cells.items():
        bytype = collections.OrderedDict()
        for t in targets:
            if t in by_t and by_t[t][0].startswith("throws"):
                bytype.setdefault(by_t[t][0], collections.OrderedDict()).setdefault(by_t[t][1], []).append(code(t))
        for etype, msgs in bytype.items():
            if len(msgs) > 1:
                same_type.append((key, etype, msgs))
    md.append("Cells where targets throw the same exception type with different messages: %d.\n" % len(same_type))
    for (g, s, v, e), etype, msgs in same_type[:40]:
        md.append("- %s / %s / `%s`: %s" % (s, v, e, "; ".join("[%s] %s" % (",".join(ts), m) for m, ts in msgs.items())))
    md.append("")

    md.append("## Classification per subject\n")
    md.append("From `x == null` and `x is null` in the row's static type: **null** = genuine null (both true), **fake** = a "
              "non-null managed object that `==` reports as null, **live** = neither; then what `x.name` (or `x.Name`, "
              "`x.ToString()`) does: MRE / URE / MCE / NRE = throws that exception, ok = returns. `-` = not run.\n")
    md.append("| subject | view | " + " | ".join(code(t) for t in targets) + " |")
    md.append("|---|---|" + "---|" * len(targets))
    for (g, s, v), per_e in rows.items():
        if "x == null" in per_e and "x is null" in per_e:
            md.append("| %s: %s | %s | %s |" % (esc(g.split(" ")[0]), esc(s), esc(v), " | ".join(classify(per_e, t) or "-" for t in targets)))
    md.append("")

    # reproduction: earlier runs of the same target kept in work/raw/previous/ (another build or Editor session)
    prev_dir = os.path.join(RAW, "previous")
    if os.path.isdir(prev_dir):
        md.append("## Reproduction\n")
        md.append("Earlier runs of the same target (`work/raw/previous/`, an earlier build or Editor session) against "
                  "the current ones, cell by cell (result column; messages included).\n")
        md.append("| target | cells compared | differing | only in one run |\n|---|---|---|---|")
        for t in targets:
            pp = os.path.join(prev_dir, t + ".tsv")
            if not os.path.exists(pp):
                continue
            old = {}
            with open(pp, encoding="utf-8") as f:
                for line in f:
                    if line.startswith("#"):
                        continue
                    q = (line.rstrip("\n").split("\t") + [""] * 8)[:8]
                    old[tuple(q[2:6])] = (q[6], q[7].rstrip("."))
            cur = {k: v[t] for k, v in cells.items() if t in v}
            both = [k for k in cur if k in old]
            diff = [k for k in both if cur[k] != old[k]]
            md.append("| %s | %d | %d | %d |" % (code(t), len(both), len(diff), len(set(cur) ^ set(old))))
            for k in diff[:10]:
                md.append("|  | %s | %s | %s |" % (esc(" / ".join(k)), esc(" ".join(old[k])), esc(" ".join(cur[k]))))
        md.append("")

    bench, info = load_bench()
    if bench:
        bts = [t for t in TARGETS if t in bench]
        md.append("## Cost per call (ns): min over all runs / median of the per-run medians\n")
        md.append("`uptime` before and after each run:\n")
        for t in bts:
            for name, ls in info[t]:
                md.append("- %s: %s" % (name, " / ".join(ls)))
        md.append("")
        cases = []
        for t in bts:
            for c in bench[t]:
                if c not in cases:
                    cases.append(c)
        md.append("| case | " + " | ".join(code(t) for t in bts) + " |\n|---|" + "---|" * len(bts))
        for c in cases:
            row = []
            for t in bts:
                r = bench[t].get(c)
                row.append("-" if not r else "%.2f / %.2f" % (min(x[0] for x in r), statistics.median(x[1] for x in r)))
            md.append("| %s | %s |" % (esc(c), " | ".join(row)))
        md.append("")

    with open(os.path.join(RES, "summary.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(md))
    for n in ("table.tsv", "library.tsv", "messages.tsv", "summary.md"):
        print("%-13s %7d bytes" % (n, os.path.getsize(os.path.join(RES, n))))
    print(len(cells), "cells,", len(targets), "targets:", " ".join(code(t) for t in targets))
    return 0


if __name__ == "__main__":
    sys.exit(main())
