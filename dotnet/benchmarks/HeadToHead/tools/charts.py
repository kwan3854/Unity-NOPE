#!/usr/bin/env python3
"""The README's charts (#232): SVG files, light and dark, generated from the head-to-head page's committed tables.

  charts.py           writes docs/benchmarks/charts/ (the SVG files and README.md, their numbers as tables)
  charts.py --check   exit 1 when a committed file differs from what the committed tables give

The charts follow the page's publication rules (dotnet/benchmarks/HeadToHead/README.md, "What the page publishes"),
because they read the same tables through headtohead.py's own functions:

- A ratio NOPE/CFE is drawn only when it is published and reproduced (headtohead.confirmed): the only ratios a summary
  may quote. A comparison the page withholds is drawn as "withheld", with the page's reason, and without bars.
- Allocation: CoreCLR's exact B/op; a player's heap B/op with collection off only when both processes are calibrated
  (as the page's "Where CFE is as good or better" reads it); else "withheld (calibration)".
- Code size: run 1 of the size series, which sizes-publish only commits when run 2 built the same bytes.
- Every series the page publishes is a group of the time chart, in the page's order; no time is compared across
  series (each group has its own scale).

Standard library only. Run it after `headtohead.py page` whenever the page's tables change (CONTRIBUTING.md).
"""
import argparse
import html
import os
import sys

sys.dont_write_bytecode = True
import headtohead as H  # noqa: E402

sys.path.insert(0, os.path.join(H.REPO, ".github", "scripts"))
import check_doc_links as L  # noqa: E402  (GitHub's heading anchors, as the link checker computes them)

CHARTS = os.path.join(H.REPO, "docs", "benchmarks", "charts")
PAGE_LINK = "docs/benchmarks/head-to-head.md"
TABLE_LINK = "docs/benchmarks/charts/README.md"

# The flows the charts show (catalogue.json ids). Static lambdas: the way NOPE allocates nothing; the page and the
# README's "When CSharpFunctionalExtensions is the better choice" carry the capturing rows.
TIME_FAMILY = "P.enum.mixed"
ALLOC_FAMILIES = ("P.enum.mixed", "P.struct.mixed")
ASYNC_FAMILIES = ("A.completed", "A.suspended")
ASYNC_CONFIG = "mono"
LAMBDAS = "static"
# CoreCLR rows come from BenchmarkDotNet's isolated mode (one process per row); a player has mixed mode only.
CORECLR_MODE = "isolated"
PLAYER_MODE = "mixed"

THEMES = {
    "light": {"text": "#1f2328", "muted": "#59636e", "rule": "#d1d9e0",
              "nope": "#6f42c1", "cfe": "#818b98", "hand": "#c8d1da"},
    "dark": {"text": "#e6edf3", "muted": "#9198a1", "rule": "#3d444d",
             "nope": "#a371f7", "cfe": "#848d97", "hand": "#4a525c"},
}
FONT = "-apple-system, BlinkMacSystemFont, 'Segoe UI', 'Noto Sans', Helvetica, Arial, sans-serif"

# Layout, in SVG units. Every chart comes in two widths with the same type sizes. GitHub scales an image down to the
# column, about 315 px on a 390 px phone: at WIDTH 480 the 17-unit labels stay about 11 px there. The READMEs show the
# WIDE files (name-theme-wide.svg) from a 768 px viewport up, where the column is about 920 px and nothing scales.
WIDTH = 480
WIDE = 720
WIDTHS = {"": WIDTH, "-wide": WIDE}
PAD = 16
BAR = 16
BAR_GAP = 4
MIN_BAR = 6  # the shortest bar of a nonzero value: longer than the zero tick, with room for the rounded end
GROUP_GAP = 14
SIZE = {"title": 20, "subtitle": 14.5, "group": 17.5, "sub": 14, "label": 17, "value": 17, "foot": 12.5}

# Helvetica's advance widths (1/1000 em) for the characters the charts print; a system UI font is within about 8% of
# them. Layout only needs an upper bound, so every width is scaled by MEASURE_SLACK.
_WIDTHS = dict(zip(" !\"#$%&'()*+,-./0123456789:;<=>?@", [278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584,
                                                         278, 333, 278, 278] + [556] * 10 + [278, 278, 584, 584, 584,
                                                                                             556, 1015]))
_WIDTHS.update(zip("ABCDEFGHIJKLMNOPQRSTUVWXYZ", [667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722,
                                                  778, 667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611]))
_WIDTHS.update(zip("abcdefghijklmnopqrstuvwxyz", [556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556,
                                                  556, 556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500]))
_WIDTHS.update({"[": 278, "]": 278, "_": 556, "{": 334, "}": 334, "|": 260, "×": 584, "·": 278, "–": 556, "—": 1000,
                "’": 222, "…": 1000})
MEASURE_SLACK = 1.08


def text_width(text, size, bold=False):
    em = sum(_WIDTHS.get(ch, 600) for ch in text) / 1000.0
    return em * size * MEASURE_SLACK * (1.06 if bold else 1.0)


# ---------------------------------------------------------------------------------------------------- formatting

def fmt_ns(v):
    return "{:,.0f} ns".format(v) if v >= 100 else "{:.1f} ns".format(v) if v >= 10 else "{:.2f} ns".format(v)


def fmt_b(v):
    return "{:,} B".format(int(round(v)))


def fmt_size(n):
    """Bytes of sections, in decimal units: 3.27 MB, 542 KB."""
    return "{:.2f} MB".format(n / 1e6) if n >= 1e6 else "{:,.0f} KB".format(n / 1e3)


def fmt_x(r):
    return H.fmt_x(r)


def sentence(s):
    """The first letter upper case, the rest as it is (IEquatable keeps its capitals)."""
    return s[:1].upper() + s[1:]


# ---------------------------------------------------------------------------------------------------- the data

def published(data_dir=H.DATA):
    """The page's series and size series, refused as the page refuses them (headtohead.page_files)."""
    cfg = H.load_catalogue()
    runs = H.data_runs(data_dir)
    records = H.data_records(runs, data_dir)
    for name, (a, b) in runs.items():
        H.check_publishable(a, b, cfg)
        H.check_selection(a, b, records[name])
    sizes = H.data_sizes(data_dir)
    for s in sizes:
        H.check_sizes_publishable(s[0], s[1], cfg)
        H.check_sizes_selection(*s)
    return runs, sizes


def is_player(t):
    return H.run_kind(t) == "player"


def mode_of(t):
    return PLAYER_MODE if is_player(t) else CORECLR_MODE


def series_order(runs):
    """The page's series, the players first (IL2CPP before Mono, the desktop players before WebGL's), then CoreCLR by
    framework: the README's order."""
    def key(name):
        t = runs[name][0]
        if is_player(t):
            return (0, H.web_target(t), t["config"] != "il2cpp-release", name)
        return (1, False, False, name)
    return sorted(runs, key=key)


def run_ids(t, b):
    return [(x["environment"].get("github") or {}).get("run_id") or H.run_id(x) for x in (t, b)]


def unity_short(version):
    """Unity 6, Unity 7 (alpha): the major version a reader knows, from 6000.0.85f2 or 7000.0.0a23."""
    label = H.unity_label(version)
    major = (version or "?").split(".")[0]
    return "Unity {}{}".format(int(major) // 1000 if major.isdigit() and int(major) >= 1000 else major,
                               label[len("Unity " + version):])


def series_names(t):
    """(short name, full name, detail) of a series as the charts label it: a row label, the runtime with its exact
    version, and the platform and CPU of the runs."""
    e = t["environment"]
    cpu = H.short_cpu((e.get("machine") or {}).get("cpu"))
    if is_player(t) and H.web_target(t):
        # #214: a group of its own, never read as the desktop IL2CPP player's; the browser and its major version.
        rt = e["runtime"]
        b = e.get("browser") or {}
        chrome = "{}Chrome {}".format("headless " if b.get("headless") else "", str(b.get("version") or "?").split(".")[0])
        return ("{} WebGL".format(unity_short(rt["unity_version"])),
                "{} {} player for WebGL, {}".format(H.unity_label(rt["unity_version"]), rt["scripting_backend"],
                                                    H.browser_label(t)),
                "{} · {} · {}".format(rt["unity_version"], chrome, cpu))
    if is_player(t):
        rt = e["runtime"]
        short = "{} {}".format(unity_short(rt["unity_version"]), rt["scripting_backend"])
        full = "{} {} player".format(H.unity_label(rt["unity_version"]), rt["scripting_backend"])
        return short, full, "{} · {} · {}".format(rt["unity_version"], H.series_place(t), cpu)
    desc = (e.get("runtime") or {}).get("description") or H.series(t)
    version = desc.replace(".NET ", "")
    return (".NET {}".format(version.split(".")[0]), "CoreCLR, {}".format(desc),
            "CoreCLR {} · isolated processes · {}".format(version, cpu))


def family(t, fid):
    for f in t["families"]:
        if f["id"] == fid:
            return f
    raise H.GateError("charts.py: the tables have no family {}".format(fid))


def row(f, rid):
    for r in f["rows"]:
        if r["id"] == rid:
            return r
    raise H.GateError("charts.py: family {} has no row {}".format(f["id"], rid))


def comparison(a, b, fid, nope_id, cfe_id, mode):
    """A NOPE/CFE comparison of run a as the charts may show it: the ratio only when run b reproduced it, else why
    not; with both rows' times (run 1's medians, as the page's tables show them)."""
    f = family(a, fid)
    c = next((c for c in f["comparisons"] if c["nope"] == nope_id and c["cfe"] == cfe_id), None)
    if c is None or not c.get(mode):
        raise H.GateError("charts.py: {} has no {} comparison of {} with {}".format(fid, mode, nope_id, cfe_id))
    entry = c[mode]
    rep = H.reproduction(a, b).get("{}|{}|{}".format(mode, nope_id, cfe_id))
    out = {"ratio": entry["ratio"], "confirmed": H.confirmed(entry, rep),
           "nope_ns": row(f, nope_id)[mode]["nope"]["median_ns"], "cfe_ns": row(f, cfe_id)[mode]["cfe"]["median_ns"]}
    if not out["confirmed"]:
        if entry["status"] == H.PUBLISHED:
            out["why"] = "not reproduced by the second run"
        elif entry["status"] == H.DISAGREE:
            out["why"] = "the two processes disagree"
        elif entry["status"] == H.MARKED:
            out["why"] = "a row is too noisy" if entry.get("marked_by") != "twin" else "a twin is too noisy"
        elif entry["status"] in (H.WITHIN, H.WITHIN_TWINS):
            out["why"] = "no difference beyond the spread"
        else:
            out["why"] = entry["status"]
    return out


def ids(fid, library, backend=None):
    middle = "" if backend is None else backend + "."
    return "{}.{}{}.{}".format(fid, middle, library, LAMBDAS)


def alloc(t, f, rid, role):
    """A row's B/op as the charts show it, or None when the page withholds it (a player whose processes are not both
    calibrated, or whose reading is not valid)."""
    r = row(f, rid)
    if not is_player(t):
        return r["alloc_b_op"][role]
    gc = t.get("gc_off") or {}
    reading = (r.get("gc_off") or {}).get(role)
    if all((gc.get(x) or {}).get("calibrated") for x in H.ROLES) and reading and reading.get("b_op") is not None:
        return reading["b_op"]
    return None


def time_data(runs):
    out = []
    for name in series_order(runs):
        a, b = runs[name]
        mode = mode_of(a)
        c = comparison(a, b, TIME_FAMILY, ids(TIME_FAMILY, "nope"), ids(TIME_FAMILY, "cfe"), mode)
        out.append({"series": name, "names": series_names(a), "mode": mode, "runs": run_ids(a, b),
                    "date": a["environment"]["date"], **c})
    return out


def alloc_data(runs):
    """Per family, per series: NOPE's and CFE's B/op. CoreCLR series that allocate the same bytes in every row shown
    are one group (".NET 8.0.34 and 9.0.23"): the counts are exact, so equal means equal."""
    out = []
    for fid in ALLOC_FAMILIES:
        groups = []
        for name in series_order(runs):
            a = runs[name][0]
            if is_player(a) and H.gc_off_never_applied(a):
                # #214: a player that could not turn the collector off (WebGL) measured no bytes: no group to draw.
                continue
            f = family(a, fid)
            n, k = alloc(a, f, ids(fid, "nope"), "nope"), alloc(a, f, ids(fid, "cfe"), "cfe")
            groups.append({"series": name, "names": series_names(a), "player": is_player(a), "nope": n, "cfe": k,
                           "title": f["title"], "runs": [run_ids(*runs[name])[0]], "date": a["environment"]["date"]})
        out.append({"family": fid, "title": groups[0]["title"], "groups": groups})
    # Fold CoreCLR series with the same bytes in every family into the first of them.
    coreclr = [n for n in series_order(runs) if not is_player(runs[n][0])]
    same = [n for n in coreclr[1:] if all(
        next(g for g in fam["groups"] if g["series"] == n)[k] == next(g for g in fam["groups"] if g["series"] ==
                                                                        coreclr[0])[k]
        for fam in out for k in ("nope", "cfe"))]
    if coreclr and same:
        versions = [(runs[n][0]["environment"].get("runtime") or {}).get("description", n).replace(".NET ", "")
                    for n in [coreclr[0]] + same]
        for fam in out:
            folded = [g["runs"][0] for g in fam["groups"] if g["series"] in same]
            fam["groups"] = [g for g in fam["groups"] if g["series"] not in same]
            for g in fam["groups"]:
                if g["series"] == coreclr[0]:
                    g["runs"] = g["runs"] + folded
                    g["names"] = (".NET " + " and ".join(v.split(".")[0] for v in versions),
                                  "CoreCLR, .NET " + " and ".join(versions), "CoreCLR " + " and ".join(versions))
    return out


def async_data(runs):
    names = [n for n in series_order(runs) if is_player(runs[n][0]) and runs[n][0]["config"] == ASYNC_CONFIG
             and not H.workstation(runs[n][0])]
    if not names:
        raise H.GateError("charts.py: the page publishes no CI player series of configuration {}".format(ASYNC_CONFIG))
    name = names[0]
    a, b = runs[name]
    panels = []
    for fid in ASYNC_FAMILIES:
        f = family(a, fid)
        hand = {r["backend"]: r for r in f["rows"] if r["library"] == "hand"}
        cfe_id = ids(fid, "cfe", "task")
        bars, ratios = [], []
        for backend in ("unitask", "awaitable"):
            nope_id = ids(fid, "nope", backend)
            c = comparison(a, b, fid, nope_id, cfe_id, PLAYER_MODE)
            ratios.append((H.TASK_TYPES[backend], c))
            bars.append({"label": "NOPE on " + H.TASK_TYPES[backend], "kind": "nope", "id": nope_id,
                         "ns": c["nope_ns"], "bytes": alloc(a, f, nope_id, "nope")})
            # The twin of NOPE's task type in NOPE's process, as the page's floors split it.
            bars.append({"label": "hand-written " + H.TASK_TYPES[backend], "kind": "hand", "id": hand[backend]["id"],
                         "ns": hand[backend][PLAYER_MODE]["nope"]["median_ns"],
                         "bytes": alloc(a, f, hand[backend]["id"], "nope")})
        bars.append({"label": "CFE on Task", "kind": "cfe", "id": cfe_id,
                     "ns": row(f, cfe_id)[PLAYER_MODE]["cfe"]["median_ns"], "bytes": alloc(a, f, cfe_id, "cfe")})
        bars.append({"label": "hand-written Task", "kind": "hand", "id": hand["task"]["id"],
                     "ns": hand["task"][PLAYER_MODE]["cfe"]["median_ns"], "bytes": alloc(a, f, hand["task"]["id"], "cfe")})
        # Every row a bar draws, in both processes: a marked reading is one the page does not stand behind.
        for bar in bars:
            for role, reading in row(f, bar["id"])[PLAYER_MODE].items():
                if reading.get("mark"):
                    raise H.GateError("charts.py: {} is marked ({}, {} process) in {}: the async chart shows no marked "
                                      "row".format(bar["id"], reading["mark"], role, name))
        panels.append({"family": fid, "title": f["title"], "bars": bars, "ratios": ratios})
    return {"series": name, "names": series_names(a), "runs": run_ids(a, b), "date": a["environment"]["date"],
            "panels": panels}


def size_data(sizes):
    ci = [s for s in sizes if H.size_series(s[0]) == H.SIZES_DATA]
    if not ci:
        raise H.GateError("charts.py: the page publishes no CI size series")
    a, b, _ = ci[0]
    e = a["environment"]
    levels = []
    for level in H.SIZE_LEVELS:
        d = {(x["config"], x["against"]): x for x in a["levels"][level]["deltas"]}
        levels.append({"level": level, "nope": d[("nope", "base")]["sections"], "cfe": d[("cfe", "base")]["sections"],
                       "nope_code": d[("nope", "base")]["code"], "cfe_code": d[("cfe", "base")]["code"]})
    return {"unity": H.unity_label(e["unity_version"]), "short": unity_short(e["unity_version"]),
            "platform": H.sizes_platform(e),
            "runs": [(x["environment"].get("github") or {}).get("run_id") for x in (a, b)], "date": e["date"],
            "levels": levels}


# ---------------------------------------------------------------------------------------------------- links

def page_sections(path=H.PAGE):
    """(anchor base, anchor, body) of every heading of a Markdown page: the anchor as GitHub makes it (a repeated
    heading gets -1, -2, ...), the body up to the next heading of the same or a higher level."""
    with open(path, encoding="utf-8") as fh:
        lines = L.strip_code(fh.read().splitlines(), spans=False)
    heads, seen = [], {}
    for i, line in enumerate(lines):
        m = L.HEADING.match(line)
        if m:
            base = L.slug(m.group(2))
            n = seen.get(base, 0)
            seen[base] = n + 1
            heads.append((i, len(m.group(1)), base, base if n == 0 else "{}-{}".format(base, n)))
    out = []
    for k, (i, level, base, anchor) in enumerate(heads):
        end = next((j for j, lv, _, _ in heads[k + 1:] if lv <= level), len(lines))
        out.append((base, anchor, "\n".join(lines[i + 1:end])))
    return out


def page_anchor(prefix, holds, path=H.PAGE):
    """The anchor of the one section of the page whose heading's anchor starts with prefix and whose body holds every
    string of holds: where a chart's link lands, so it lands on the chart's own numbers."""
    found = [a for base, a, body in page_sections(path) if base.startswith(prefix) and all(h in body for h in holds)]
    if len(found) != 1:
        raise H.GateError("charts.py: {} sections of {} start with #{} and hold {}; want one (run headtohead.py page "
                          "first?)".format(len(found), os.path.relpath(path, H.REPO), prefix, holds))
    return found[0]


def table_headings(asyncs):
    """The table view's section of each chart."""
    return {"sync-time": "Time per synchronous purchase", "allocations": "Bytes allocated per purchase",
            "async-mono": "Async purchase on the {}".format(asyncs["names"][1]),
            "code-size": "What each library adds to an IL2CPP player"}


def chart_links(asyncs, size, path=H.PAGE):
    """{chart: (page anchor, table view anchor)}: where the README's links of a chart land. The async chart's land on
    its series' "Async: the task types' floors" (the page repeats that heading per series), the code-size chart's on
    the code-size section: the sections that hold the charts' own numbers. The time and allocation charts draw a
    number of every series, which no one section holds: theirs land on the top of the page ("" anchor)."""
    task = ["{}, NOPE on {}, {} lambdas: {}".format(p["family"], t, LAMBDAS, fmt_x(c["ratio"]) if c["confirmed"]
                                                    else "") for p in asyncs["panels"] for t, c in p["ratios"]]
    sizes = ["+{:,} B".format(lv[k]) for lv in size["levels"] for k in ("nope", "cfe")]
    page = {"sync-time": "", "allocations": "", "async-mono": page_anchor("async-the-task-types-floors", task, path),
            "code-size": page_anchor("code-size-on-", sizes, path)}
    return {name: (page[name], L.slug(heading)) for name, heading in table_headings(asyncs).items()}


def readme_hrefs(links):
    """{chart: (page href, table href)} as the READMEs write them."""
    return {name: (PAGE_LINK + ("#" + a if a else ""), TABLE_LINK + "#" + t) for name, (a, t) in links.items()}


# ---------------------------------------------------------------------------------------------------- SVG

def part(text, size="group", bold=True, color="text"):
    """A run of text in one style; a line of a chart is one or more of them."""
    return (text, size, bold, color)


def parts_width(parts):
    return sum(text_width(t, SIZE[s], b) for t, s, b, _ in parts)


class Svg:
    """Collects the elements of one chart, `width` units wide; y grows as rows are added."""

    def __init__(self, theme, width, title, subtitle, note):
        """A title, a line for what was measured and a line that starts "Lower is better"; each wraps if it must."""
        self.c = THEMES[theme]
        self.theme = theme
        self.w = width
        self.parts = []
        self.title = title
        self.y = PAD
        for i, line in enumerate(wrap(title, "title", width, bold=True)):
            self.y += SIZE["title"] + (4 if i else 0)
            self.text(PAD, self.y, line, "title", bold=True)
        self.y += 6
        for line in wrap(subtitle, "subtitle", width) + wrap(note, "subtitle", width):
            self.y += SIZE["subtitle"] + 4
            self.text(PAD, self.y, line, "subtitle", color="muted")
        self.y += 10

    def text(self, x, y, s, size, bold=False, color="text", anchor="start"):
        self.parts.append('<text x="{:.1f}" y="{:.1f}" font-size="{}"{}{} fill="{}">{}</text>'.format(
            x, y, SIZE[size], ' font-weight="600"' if bold else "",
            ' text-anchor="{}"'.format(anchor) if anchor != "start" else "", self.c[color], html.escape(s)))

    def rich(self, x, y, parts, anchor="start"):
        """One line of differently styled runs: a headline, then its ratio in smaller type."""
        spans = "".join('<tspan font-size="{}"{} fill="{}">{}</tspan>'.format(
            SIZE[s], ' font-weight="600"' if b else "", self.c[c], html.escape(t)) for t, s, b, c in parts)
        self.parts.append('<text x="{:.1f}" y="{:.1f}"{}>{}</text>'.format(
            x, y, ' text-anchor="{}"'.format(anchor) if anchor != "start" else "", spans))

    def bar(self, x, y, length, kind, label):
        """A bar from the baseline at x: square at the baseline, a 4 px rounded data end. A zero is a 2 px tick; any
        other value is at least MIN_BAR long, so it never reads as zero. Returns the length drawn."""
        color = self.c[kind]
        tip = '<title>{}</title>'.format(html.escape(label))
        if length <= 0:
            self.parts.append('<rect x="{:.1f}" y="{:.1f}" width="2" height="{}" fill="{}">{}</rect>'.format(
                x, y, BAR, color, tip))
            return 2
        length = max(length, MIN_BAR)
        r = 4
        self.parts.append(
            '<path d="M{x:.1f},{y:.1f}h{h:.1f}a{r},{r} 0 0 1 {r},{r}v{v}a{r},{r} 0 0 1 -{r},{r}h-{h:.1f}z" fill="{c}">'
            '{t}</path>'.format(x=x, y=y, h=length - r, r=r, v=BAR - 2 * r, c=color, t=tip))
        return length

    def rule(self, x1, y1, x2, y2):
        self.parts.append('<line x1="{:.1f}" y1="{:.1f}" x2="{:.1f}" y2="{:.1f}" stroke="{}" stroke-width="1"/>'.format(
            x1, y1, x2, y2, self.c["rule"]))

    def footer(self, date):
        """One short line under a rule: where the numbers come from, and the date of the CI runs. The README's caption
        under each chart names the runtimes, the CPUs and the runs, as links."""
        self.y += 8
        self.rule(PAD, self.y, self.w - PAD, self.y)
        self.y += 6
        for line in wrap("Source: {} · {}".format(PAGE_LINK, date), "foot", self.w):
            self.y += SIZE["foot"] + 4
            self.text(PAD, self.y, line, "foot", color="muted")
        self.y += PAD

    def render(self, desc):
        head = ('<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" role="img" '
                'aria-labelledby="t d" font-family="{f}">\n<title id="t">{title}</title>\n<desc id="d">{desc}</desc>\n'
                .format(w=self.w, h=int(round(self.y)), f=FONT, title=html.escape(self.title), desc=html.escape(desc)))
        return head + "\n".join(self.parts) + "\n</svg>\n"


# A viewer's sans can be wider than Helvetica (Noto Sans, DejaVu Sans on Linux): text that shares a line, or fills one,
# keeps this much more room than text_width measures.
WIDE_FONT = 1.2


def room(chart_width):
    """The width a line may measure (in Helvetica) in a chart chart_width wide."""
    return (chart_width - 2 * PAD) / WIDE_FONT


def as_parts(note):
    return [part(note)] if isinstance(note, str) else note


def side_by_side(left, right, chart_width=WIDTH):
    """Whether a left-aligned name and a right-aligned note (text or parts) fit on one line, with a 24-unit gap."""
    return text_width(left, SIZE["group"], True) + parts_width(as_parts(right)) + 24 / WIDE_FONT <= room(chart_width)


def wrap(text, size, chart_width=WIDTH, bold=False):
    """Greedy word wrap to the chart's width (titles, subtitles, the footer)."""
    out, line = [], ""
    for word in text.split(" "):
        trial = (line + " " + word).strip()
        if line and text_width(trial, SIZE[size], bold) > room(chart_width):
            out.append(line)
            line = word
        else:
            line = trial
    return out + ([line] if line else [])


def stacked(pairs, chart_width=WIDTH):
    """Whether a chart's group notes go under their names: all of them as soon as one does not fit beside its name,
    so that the groups of one chart look alike."""
    return not all(side_by_side(left, right, chart_width) for left, right in pairs)


# ---------------------------------------------------------------------------------------------------- speed-ups

def speedup(r):
    """The faster library and how many times faster it is, from the unrounded ratio NOPE/CFE, never from the
    two-decimal ratio the page prints: 0.3488 gives ("NOPE", "2.9×"), 0.2125 gives 4.7× (0.21× would give 4.8×),
    1.9901 gives ("CFE", "2.0×")."""
    if not r or r <= 0:
        raise H.GateError("charts.py: no speed-up for the ratio {!r}".format(r))
    return ("NOPE" if r < 1 else "CFE"), "{:.1f}×".format(1 / r if r < 1 else r)


def headline(r, size="group", small="sub"):
    """A confirmed comparison as a reader takes it in: the speed-up first, then the page's ratio in smaller type."""
    who, s = speedup(r)
    if s == "1.0×":
        lead, tail = "As fast as CFE", "({} CFE's time)"
    elif who == "NOPE":
        lead, tail = "{} faster than CFE".format(s), "({} CFE's time)"
    else:
        lead, tail = "CFE {} faster".format(s), "(NOPE: {} CFE's time)"
    return [part(lead + " ", size), part(tail.format(fmt_x(r)), small, bold=False, color="muted")]


def glance(r):
    """The headline as one string: the table view and the charts' descriptions."""
    return "".join(t for t, *_ in headline(r))


# ---------------------------------------------------------------------------------------------------- the charts

def group_head(svg, header, right, stack):
    svg.y += SIZE["group"]
    svg.text(PAD, svg.y, header, "group", bold=True)
    if not stack:
        svg.rich(svg.w - PAD, svg.y, as_parts(right), anchor="end")
    else:
        svg.y += SIZE["group"] + 4
        svg.rich(PAD, svg.y, as_parts(right))


def paired_group(svg, header, detail, right, bars, scale, track_x, value_w, stack):
    """A group header (name, a note beside or under it, detail) and its bars, each with a short label left of the
    track and its value at the tip."""
    track_w = svg.w - PAD - track_x
    group_head(svg, header, right, stack)
    svg.y += SIZE["sub"] + 4
    svg.text(PAD, svg.y, detail, "sub", color="muted")
    svg.y += 8
    top = svg.y
    for label, kind, value, value_text in bars:
        length = 0 if not scale else (track_w - value_w) * value / scale
        svg.text(track_x - 8, svg.y + BAR - 2, label, "label", color="muted", anchor="end")
        drawn = svg.bar(track_x, svg.y, length, kind, "{}: {}".format(label, value_text))
        svg.text(track_x + drawn + 6, svg.y + BAR - 2, value_text, "value", bold=kind == "nope")
        svg.y += BAR + BAR_GAP
    svg.rule(track_x, top - 3, track_x, svg.y - BAR_GAP + 3)
    svg.y += GROUP_GAP - BAR_GAP


def withheld_group(svg, header, detail, why, right, stack):
    group_head(svg, header, right, stack)
    svg.y += SIZE["sub"] + 4
    svg.text(PAD, svg.y, detail, "sub", color="muted")
    svg.y += SIZE["label"] + 8
    svg.text(PAD, svg.y, "No ratio on the page: {}.".format(why), "label", color="muted")
    svg.y += GROUP_GAP


WITHHELD = [part("withheld", color="muted")]


def chart_time(data, theme, width=WIDTH):
    svg = Svg(theme, width, "Time per synchronous purchase", "Enum error, mixed outcomes, static lambdas",
              "Lower is better · each runtime on its own scale")
    labels = [("NOPE", "nope"), ("CFE", "cfe")]
    track_x = PAD + max(text_width(s, SIZE["label"]) for s, _ in labels) + 10
    value_w = max(text_width(fmt_ns(max(d["nope_ns"], d["cfe_ns"])), SIZE["value"], True) for d in data) + 10
    notes = [headline(d["ratio"]) if d["confirmed"] else WITHHELD for d in data]
    stack = stacked(((d["names"][0], note) for d, note in zip(data, notes)), width)
    for d, note in zip(data, notes):
        name, _, detail = d["names"]
        if not d["confirmed"]:
            withheld_group(svg, name, detail, d["why"], note, stack)
            continue
        paired_group(svg, name, detail, note,
                     [("NOPE", "nope", d["nope_ns"], fmt_ns(d["nope_ns"])),
                      ("CFE", "cfe", d["cfe_ns"], fmt_ns(d["cfe_ns"]))], max(d["nope_ns"], d["cfe_ns"]),
                     track_x, value_w, stack)
    svg.footer(data[0]["date"])
    desc = "; ".join("{}: {}".format(d["names"][1], "NOPE {}, CFE {}: {}".format(
        fmt_ns(d["nope_ns"]), fmt_ns(d["cfe_ns"]), glance(d["ratio"])) if d["confirmed"] else "withheld, " + d["why"])
        for d in data)
    return svg.render(desc)


def chart_alloc(data, theme, width=WIDTH):
    svg = Svg(theme, width, "Bytes allocated per purchase", "Static lambdas",
              "Lower is better · one scale for every row")
    scale = max(max(g[k] or 0 for k in ("nope", "cfe")) for fam in data for g in fam["groups"])
    label_w = max(text_width(g["names"][0], SIZE["label"], True) for fam in data for g in fam["groups"])
    lib_w = max(text_width(s, SIZE["label"]) for s in ("NOPE", "CFE"))
    track_x = PAD + label_w + 14 + lib_w + 8
    value_w = text_width(fmt_b(scale), SIZE["value"], True) + 10
    track_w = width - PAD - track_x
    for fam in data:
        svg.y += SIZE["group"]
        svg.text(PAD, svg.y, sentence(fam["title"].replace("Purchase, ", "")), "group", bold=True)
        svg.y += 10
        for g in fam["groups"]:
            top = svg.y
            svg.text(PAD, svg.y + BAR + BAR_GAP / 2 + SIZE["label"] * 0.35, g["names"][0], "label")
            for lib, kind in (("NOPE", "nope"), ("CFE", "cfe")):
                v = g[kind]
                svg.text(track_x - 8, svg.y + BAR - 2, lib, "label", color="muted", anchor="end")
                if v is None:
                    svg.text(track_x + 6, svg.y + BAR - 2, "withheld (calibration)", "value", color="muted")
                else:
                    length = (track_w - value_w) * v / scale if scale else 0
                    drawn = svg.bar(track_x, svg.y, length, kind, "{} {}: {}".format(g["names"][1], lib, fmt_b(v)))
                    svg.text(track_x + drawn + 6, svg.y + BAR - 2, fmt_b(v), "value", bold=kind == "nope")
                svg.y += BAR + BAR_GAP
            svg.rule(track_x, top - 3, track_x, svg.y - BAR_GAP + 3)
            svg.y += 8
        svg.y += GROUP_GAP - 8
    svg.footer(data[0]["groups"][0]["date"])
    desc = "; ".join("{}: {}".format(fam["title"], ", ".join("{} NOPE {} CFE {}".format(
        g["names"][1], "withheld" if g["nope"] is None else fmt_b(g["nope"]),
        "withheld" if g["cfe"] is None else fmt_b(g["cfe"])) for g in fam["groups"])) for fam in data)
    return svg.render(desc)


def async_lines(p):
    """A panel's comparisons, one line each: NOPE's task type (the bars below name it in full), then the headline."""
    out = []
    for task, c in p["ratios"]:
        lead = part("{}: ".format(task), "sub", bold=False, color="muted")
        out.append([lead] + (headline(c["ratio"], "sub", "foot") if c["confirmed"] else
                             [part("withheld, {}".format(c["why"]), "sub", bold=False, color="muted")]))
    return out


def chart_async(data, theme, width=WIDTH):
    short, name, detail = data["names"]
    svg = Svg(theme, width, "Async purchase on {}".format(short), "Static lambdas",
              "Lower is better · right: bytes per purchase")
    label_w = max(text_width(b["label"], SIZE["label"]) for p in data["panels"] for b in p["bars"])
    bytes_w = max(text_width(fmt_b(b["bytes"]) if b["bytes"] is not None else "withheld", SIZE["label"])
                  for p in data["panels"] for b in p["bars"])
    track_x = PAD + label_w + 10
    track_end = width - PAD - bytes_w - 12
    scale = max(b["ns"] for p in data["panels"] for b in p["bars"])
    value_w = text_width(fmt_ns(scale), SIZE["value"], True) + 8
    track_w = track_end - track_x
    for p in data["panels"]:
        svg.y += SIZE["group"] + 6
        svg.text(PAD, svg.y, sentence(p["title"].replace("Async purchase, ", "")), "group", bold=True)
        for line in async_lines(p):
            svg.y += SIZE["sub"] + 4
            svg.rich(PAD, svg.y, line)
        svg.y += 8
        top = svg.y
        for b in p["bars"]:
            length = (track_w - value_w) * b["ns"] / scale
            svg.text(track_x - 8, svg.y + BAR - 2, b["label"], "label",
                     color="muted" if b["kind"] == "hand" else "text", anchor="end")
            drawn = svg.bar(track_x, svg.y, length, b["kind"], "{}: {}".format(b["label"], fmt_ns(b["ns"])))
            svg.text(track_x + drawn + 6, svg.y + BAR - 2, fmt_ns(b["ns"]), "value", bold=b["kind"] == "nope")
            svg.text(width - PAD, svg.y + BAR - 2, fmt_b(b["bytes"]) if b["bytes"] is not None else "withheld",
                     "label", color="muted", anchor="end")
            svg.y += BAR + BAR_GAP
        svg.rule(track_x, top - 3, track_x, svg.y - BAR_GAP + 3)
        svg.y += GROUP_GAP - BAR_GAP
    svg.footer(data["date"])
    desc = "; ".join("{}: {}; {}".format(p["title"], ", ".join("{} {} {}".format(
        b["label"], fmt_ns(b["ns"]), fmt_b(b["bytes"]) if b["bytes"] is not None else "") for b in p["bars"]),
        ", ".join("NOPE on {}: {}".format(task, glance(c["ratio"]) if c["confirmed"] else "withheld")
                  for task, c in p["ratios"]))
        for p in data["panels"])
    return svg.render(desc)


def chart_size(data, theme, width=WIDTH):
    svg = Svg(theme, width, "What each library adds to a player",
              "{} IL2CPP, section bytes over a player without it".format(data["short"]),
              "Lower is better · each level on its own scale")
    labels = ("NOPE", "CFE")
    track_x = PAD + max(text_width(s, SIZE["label"]) for s in labels) + 10
    value_w = max(text_width("+" + fmt_size(lv[k]), SIZE["value"], True) for lv in data["levels"]
                  for k in ("nope", "cfe")) + 10
    notes = ["{} adds {} less".format("NOPE" if lv["nope"] < lv["cfe"] else "CFE",
                                      fmt_size(abs(lv["cfe"] - lv["nope"]))) for lv in data["levels"]]
    stack = stacked((("{} stripping".format(lv["level"].capitalize()), note)
                     for lv, note in zip(data["levels"], notes)), width)
    for lv, right in zip(data["levels"], notes):
        n, k = lv["nope"], lv["cfe"]
        paired_group(svg, "{} stripping".format(lv["level"].capitalize()),
                     "Managed Stripping Level {}{}".format(lv["level"].capitalize(), ", Unity's default for IL2CPP"
                                                           if lv["level"] == "minimal" else ", drawn to its own scale"),
                     right, [("NOPE", "nope", n, "+" + fmt_size(n)), ("CFE", "cfe", k, "+" + fmt_size(k))],
                     max(n, k), track_x, value_w, stack)
    svg.footer(data["date"])
    desc = "; ".join("{}: NOPE +{} B, CFE +{} B".format(lv["level"], lv["nope"], lv["cfe"]) for lv in data["levels"])
    return svg.render(desc)


# ---------------------------------------------------------------------------------------------------- the table view

def table_view(time, allocs, asyncs, size, links):
    """docs/benchmarks/charts/README.md: every number the charts draw, as tables (their text equivalent)."""
    heads = table_headings(asyncs)

    def section(name):
        a = links[name][0]
        return ["## " + heads[name], "", "On the page: [{}](../head-to-head.md{}).".format(
            "the section with these numbers" if a else "every series' section", "#" + a if a else ""), ""]

    out = ["# The README's charts", "",
           "<!-- Generated by dotnet/benchmarks/HeadToHead/tools/charts.py from the tables of the head-to-head page. "
           "Do not edit by hand. -->", "",
           "Every number the README's charts draw, from the [head-to-head page](../head-to-head.md) (#86) and its "
           "committed tables. A ratio is NOPE's time over CFE's (CSharpFunctionalExtensions 3.7.0): below 1, NOPE is "
           "faster. A chart shows a ratio only when the page publishes it and a second CI run on the same CPU model "
           "reproduced it; anything else reads \"withheld\". The charts lead with the speed-up it gives (*At a "
           "glance*): 1 / ratio when NOPE is faster, the ratio when CFE is, computed from the unrounded ratio. Each "
           "chart is drawn 480 units wide for phones and 720 wide (`-wide.svg`) for wider screens. `charts.py --check` "
           "fails in CI when a chart differs from the tables.", ""] + section("sync-time") + [
           "`{}`, static lambdas. Players: shared-process (mixed) mode; CoreCLR: isolated mode (BenchmarkDotNet).".format(
               TIME_FAMILY), "",
           "| Runtime | Machine | NOPE | CFE | NOPE / CFE | At a glance | Runs (run 1, reproduction) |",
           "|---|---|---:|---:|---:|---|---|"]
    for d in time:
        out.append("| {} | {} | {} | {} | {} | {} | {} |".format(
            d["names"][1], d["names"][2], fmt_ns(d["nope_ns"]) if d["confirmed"] else "–",
            fmt_ns(d["cfe_ns"]) if d["confirmed"] else "–",
            fmt_x(d["ratio"]) + " (reproduced)" if d["confirmed"] else "withheld: " + d["why"],
            glance(d["ratio"]) if d["confirmed"] else "–", ", ".join(d["runs"])))
    out += [""] + section("allocations") + ["Static lambdas.", "",
            "| Flow | Runtime | NOPE | CFE | Run |", "|---|---|---:|---:|---|"]
    for fam in allocs:
        for g in fam["groups"]:
            out.append("| {} | {} | {} | {} | {} |".format(
                fam["title"], g["names"][1], "withheld" if g["nope"] is None else fmt_b(g["nope"]),
                "withheld" if g["cfe"] is None else fmt_b(g["cfe"]), ", ".join(g["runs"])))
    out += [""] + section("async-mono") + [
            "Static lambdas; {}; runs {} and {}.".format(asyncs["names"][2], *asyncs["runs"]), "",
            "| Flow | Row | Time | Bytes |", "|---|---|---:|---:|"]
    for p in asyncs["panels"]:
        for b in p["bars"]:
            out.append("| {} | {} | {} | {} |".format(p["title"], b["label"], fmt_ns(b["ns"]),
                                                      "withheld" if b["bytes"] is None else fmt_b(b["bytes"])))
        for task, c in p["ratios"]:
            out.append("| {} | NOPE on {} / CFE on Task | {} | |".format(
                p["title"], task, fmt_x(c["ratio"]) + " (reproduced): " + glance(c["ratio"]) if c["confirmed"]
                else "withheld: " + c["why"]))
    out += [""] + section("code-size") + [
            "{}, {}; bytes of sections (and of code) over the same player without a library; runs {} and {}.".format(
                size["unity"], size["platform"], *size["runs"]), "",
            "| Managed Stripping Level | NOPE (UniTask backend) | CFE |", "|---|---:|---:|"]
    for lv in size["levels"]:
        out.append("| {} | {} (code {}) | {} (code {}) |".format(
            lv["level"].capitalize(), H.fmt_size(lv["nope"], True), H.fmt_size(lv["nope_code"], True),
            H.fmt_size(lv["cfe"], True), H.fmt_size(lv["cfe_code"], True)))
    return "\n".join(out) + "\n"


# ---------------------------------------------------------------------------------------------------- files

CHART_NAMES = ("sync-time", "allocations", "async-mono", "code-size")


def chart_files(data_dir=H.DATA, out_dir=CHARTS):
    """{path: text} of every chart in both themes and both widths, and of the table view."""
    runs, sizes = published(data_dir)
    time, allocs, asyncs, size = time_data(runs), alloc_data(runs), async_data(runs), size_data(sizes)
    links = chart_links(asyncs, size)
    makers = {"sync-time": lambda th, w: chart_time(time, th, w),
              "allocations": lambda th, w: chart_alloc(allocs, th, w),
              "async-mono": lambda th, w: chart_async(asyncs, th, w),
              "code-size": lambda th, w: chart_size(size, th, w)}
    want = {}
    for name in CHART_NAMES:
        for theme in THEMES:
            for suffix, width in WIDTHS.items():
                want[os.path.join(out_dir, "{}-{}{}.svg".format(name, theme, suffix))] = makers[name](theme, width)
    want[os.path.join(out_dir, "README.md")] = table_view(time, allocs, asyncs, size, links)
    return want


def stale(want, out_dir=CHARTS):
    """The files that differ from what the tables give, then the files in out_dir the script does not generate."""
    out = []
    for path, text in want.items():
        try:
            with open(path, encoding="utf-8", newline="") as fh:
                have = fh.read().replace("\r\n", "\n")
        except OSError:
            have = None
        if have != text:
            out.append(os.path.relpath(path, H.REPO))
    if os.path.isdir(out_dir):
        names = {os.path.basename(p) for p in want}
        out += [os.path.relpath(os.path.join(out_dir, e), H.REPO) + " (not generated)"
                for e in sorted(os.listdir(out_dir)) if e not in names]
    return out


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--check", action="store_true", help="fail when a committed chart differs from the tables")
    args = p.parse_args(argv)
    try:
        want = chart_files(H.DATA, CHARTS)
        if args.check:
            bad = stale(want, CHARTS)
            if bad:
                raise H.GateError("{} differ from what the committed tables give: run "
                                  "python3 dotnet/benchmarks/HeadToHead/tools/charts.py".format(", ".join(bad)))
            print("the charts match the committed tables")
            return 0
        H.write_files(want)
        return 0
    except H.GateError as e:
        print("::error title=Charts::" + str(e).splitlines()[0])
        print(str(e), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
