#!/usr/bin/env python3
"""Tests of charts.py (#232): the committed charts match the committed tables, the charts keep the page's publication
rules (a withheld ratio draws no bars, an uncalibrated player has no bytes, a marked async row stops the script), and
the drawing stays inside the chart in both themes.

Run: python3 -B dotnet/benchmarks/HeadToHead/tools/test_charts.py
Standard library only.
"""
import contextlib
import copy
import io
import os
import re
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import charts as C  # noqa: E402
import headtohead as H  # noqa: E402

SVG = "{http://www.w3.org/2000/svg}"
RUNS, SIZES = C.published()


def quiet(fn, *args, **kwargs):
    with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
        return fn(*args, **kwargs)


def runs_copy():
    return copy.deepcopy(RUNS)


def bars(svg_text):
    """The marks of a chart: (fill, tooltip) of every bar and zero tick."""
    root = ET.fromstring(svg_text)
    out = []
    for el in root.iter():
        if el.tag in (SVG + "path", SVG + "rect"):
            tip = el.find(SVG + "title")
            out.append((el.get("fill"), tip.text if tip is not None else ""))
    return out


class CommittedChartsTests(unittest.TestCase):
    def test_the_committed_charts_match_the_committed_tables(self):
        self.assertEqual(C.stale(C.chart_files()), [])

    def test_every_chart_exists_in_both_themes_and_both_widths(self):
        files = C.chart_files()
        names = {os.path.basename(p) for p in files}
        for chart in C.CHART_NAMES:
            for theme in ("light", "dark"):
                self.assertIn("{}-{}.svg".format(chart, theme), names)
                self.assertIn("{}-{}-wide.svg".format(chart, theme), names)
                narrow = ET.fromstring(files[os.path.join(C.CHARTS, "{}-{}.svg".format(chart, theme))])
                wide = ET.fromstring(files[os.path.join(C.CHARTS, "{}-{}-wide.svg".format(chart, theme))])
                self.assertEqual((narrow.get("width"), wide.get("width")), (str(C.WIDTH), str(C.WIDE)))
        self.assertIn("README.md", names)

    def test_every_chart_is_an_image_with_a_title_and_a_description(self):
        for path, text in C.chart_files().items():
            if not path.endswith(".svg"):
                continue
            root = ET.fromstring(text)
            self.assertEqual(root.get("role"), "img", path)
            self.assertTrue((root.find(SVG + "title").text or "").strip(), path)
            self.assertTrue((root.find(SVG + "desc").text or "").strip(), path)
            self.assertNotIn("<script", text)

    def test_every_chart_says_lower_is_better_and_names_its_source(self):
        for path, text in C.chart_files().items():
            if path.endswith(".svg"):
                self.assertIn(">Lower is better", text, path)
                self.assertIn("docs/benchmarks/head-to-head.md", text, path)

    def test_a_theme_uses_only_its_own_inks(self):
        for path, text in C.chart_files().items():
            if not path.endswith(".svg"):
                continue
            theme = "dark" if "-dark" in os.path.basename(path) else "light"
            used = set(re.findall(r'(?:fill|stroke)="(#[0-9a-f]{6})"', text))
            self.assertTrue(used, path)
            self.assertLessEqual(used, set(C.THEMES[theme].values()), path)

    def test_the_accent_marks_nope_and_nothing_else(self):
        for path, text in C.chart_files().items():
            if not path.endswith(".svg"):
                continue
            c = C.THEMES["dark" if "-dark" in os.path.basename(path) else "light"]
            marks = bars(text)
            self.assertTrue(marks, path)
            for fill, tip in marks:
                if fill == c["nope"]:
                    self.assertIn("NOPE", tip, path)
                elif fill == c["cfe"]:
                    self.assertIn("CFE", tip, path)
                else:
                    self.assertEqual(fill, c["hand"], path)
                    self.assertIn("hand-written", tip, path)

    def test_every_text_stays_inside_the_chart(self):
        """Measured with the widths the layout uses (text_width: Helvetica's, with MEASURE_SLACK). The lines a viewer's
        wider sans could push out keep the larger WIDE_FONT room: the next test."""
        for path, text in C.chart_files().items():
            if not path.endswith(".svg"):
                continue
            root = ET.fromstring(text)
            width = float(root.get("width"))
            for el in root.iter(SVG + "text"):
                runs = [(el.text or "", el)] + [(t.text or "", t) for t in el.iter(SVG + "tspan")]
                w = sum(C.text_width(t, float(e.get("font-size")), e.get("font-weight") == "600") for t, e in runs
                        if t)
                x = float(el.get("x"))
                anchor = el.get("text-anchor", "start")
                left, right = (x - w, x) if anchor == "end" else (x, x + w)
                label = "{}: {!r}".format(path, "".join(el.itertext()))
                self.assertGreaterEqual(left, 0, label)
                self.assertLessEqual(right, width, label)

    def test_a_line_of_headline_and_ratio_keeps_room_for_a_wider_font(self):
        for path, text in C.chart_files().items():
            if not path.endswith(".svg"):
                continue
            root = ET.fromstring(text)
            for el in root.iter(SVG + "text"):
                spans = list(el.iter(SVG + "tspan"))
                if spans and el.get("text-anchor") != "end":
                    w = sum(C.text_width(t.text, float(t.get("font-size")), t.get("font-weight") == "600")
                            for t in spans)
                    self.assertLessEqual(w, C.room(float(root.get("width"))), "".join(el.itertext()))

    def test_the_table_view_carries_every_charted_ratio(self):
        table = C.chart_files()[os.path.join(C.CHARTS, "README.md")]
        for d in C.time_data(RUNS):
            self.assertIn(C.fmt_x(d["ratio"]) + " (reproduced)" if d["confirmed"] else "withheld: " + d["why"], table)
            if d["confirmed"]:
                self.assertIn(C.glance(d["ratio"]), table)
        for p in C.async_data(RUNS)["panels"]:
            for _, c in p["ratios"]:
                self.assertIn(C.glance(c["ratio"]) if c["confirmed"] else c["why"], table)

    def test_the_time_charts_lead_with_the_speed_up(self):
        files = C.chart_files()
        for theme in C.THEMES:
            for suffix in C.WIDTHS:
                sync = files[os.path.join(C.CHARTS, "sync-time-{}{}.svg".format(theme, suffix))]
                asyn = files[os.path.join(C.CHARTS, "async-mono-{}{}.svg".format(theme, suffix))]
                for d in C.time_data(RUNS):
                    if d["confirmed"]:
                        self.assertIn(">{}× faster than CFE <".format(C.speedup(d["ratio"])[1][:-1]), sync)
                self.assertIn(">CFE 2.0× faster <", asyn)
                self.assertNotIn("takes", sync)


class PublicationRuleTests(unittest.TestCase):
    def test_a_webgl_series_is_a_group_of_its_own_after_the_desktop_players(self):
        """#214: a WebGL series is never read as the desktop IL2CPP player's: its own label, the browser in its detail,
        after every desktop player."""
        runs = runs_copy()
        desktop = next(n for n in C.series_order(runs) if C.is_player(runs[n][0])
                       and runs[n][0]["config"] == "il2cpp-release")
        web = [copy.deepcopy(t) for t in runs[desktop]]
        for t in web:
            t["environment"]["target"] = H.WEB_TARGET
            t["environment"]["browser"] = {"name": "Chrome for Testing", "version": "159.0.8154.59", "headless": True}
        runs["player-6000.0.85f2-il2cpp-release-webgl"] = tuple(web)
        order = C.series_order(runs)
        players = [n for n in order if C.is_player(runs[n][0])]
        self.assertEqual(players[-1], "player-6000.0.85f2-il2cpp-release-webgl")
        short, full, detail = C.series_names(web[0])
        self.assertEqual(short, "Unity 6 WebGL")
        self.assertNotEqual(short, C.series_names(runs[desktop][0])[0])
        self.assertIn("for WebGL, headless Chrome for Testing 159.0.8154.59", full)
        self.assertIn("· headless Chrome 159 ·", detail)
        svg = C.chart_time(C.time_data(runs), "light")
        self.assertIn(">Unity 6 WebGL<", svg)
        # Its players measured bytes with the collector off: a group of the allocation chart too. A WebGL player that
        # could not turn it off (setting GarbageCollector.GCMode throws there) measured none: no group.
        name = "player-6000.0.85f2-il2cpp-release-webgl"
        self.assertTrue(all(any(g["series"] == name for g in fam["groups"]) for fam in C.alloc_data(runs)))
        for t in web:
            for role in H.ROLES:
                t["gc_off"][role]["mode_applied"] = False
        self.assertFalse(any(g["series"] == name for fam in C.alloc_data(runs) for g in fam["groups"]))

    def test_a_ratio_the_second_run_did_not_reproduce_draws_no_bars(self):
        with mock.patch.object(H, "reproduction", return_value={}):
            data = C.time_data(RUNS)
        self.assertTrue(data)
        for d in data:
            self.assertFalse(d["confirmed"])
            self.assertIn(d["why"], ("not reproduced by the second run", "the two processes disagree",
                                     "a row is too noisy", "a twin is too noisy", "no difference beyond the spread"))
        svg = C.chart_time(data, "light")
        self.assertEqual(bars(svg), [])
        self.assertEqual(svg.count(">withheld<"), len(data))
        self.assertNotIn("CFE's time", svg)

    def test_only_the_withheld_series_loses_its_bars(self):
        data = C.time_data(RUNS)
        shown = [d for d in data if d["confirmed"]]
        self.assertTrue(shown, "the committed tables publish no reproduced ratio")
        d = copy.deepcopy(shown[0])
        d.update(confirmed=False, why="the two processes disagree")
        mixed = [d if x["series"] == d["series"] else x for x in data]
        svg = C.chart_time(mixed, "light")
        self.assertEqual(len(bars(svg)), 2 * (len(shown) - 1))
        self.assertNotIn(C.fmt_ns(d["nope_ns"]) + "<", svg)
        self.assertIn("No ratio on the page: the two processes disagree.", svg)

    def test_an_uncalibrated_player_has_no_bytes(self):
        runs = runs_copy()
        player = next(n for n in C.series_order(runs) if C.is_player(runs[n][0]))
        runs[player][0]["gc_off"]["cfe"]["calibrated"] = False
        data = C.alloc_data(runs)
        for fam in data:
            g = next(g for g in fam["groups"] if g["series"] == player)
            self.assertIsNone(g["nope"])
            self.assertIsNone(g["cfe"])
        self.assertIn("withheld (calibration)", C.chart_alloc(data, "light"))

    def test_coreclr_series_share_a_group_only_when_their_bytes_are_equal(self):
        coreclr = [n for n in C.series_order(RUNS) if not C.is_player(RUNS[n][0])]
        if len(coreclr) < 2:
            self.skipTest("one CoreCLR series")
        folded = C.alloc_data(RUNS)
        runs = runs_copy()
        f = C.family(runs[coreclr[1]][0], C.ALLOC_FAMILIES[0])
        C.row(f, C.ids(C.ALLOC_FAMILIES[0], "cfe"))["alloc_b_op"]["cfe"] += 8
        apart = C.alloc_data(runs)
        for a, b in zip(folded, apart):
            self.assertEqual(len(b["groups"]), len(a["groups"]) + 1)

    def test_a_marked_async_row_stops_the_charts(self):
        runs = runs_copy()
        name = next(n for n in C.series_order(runs) if C.is_player(runs[n][0])
                    and runs[n][0]["config"] == C.ASYNC_CONFIG and not H.workstation(runs[n][0]))
        f = C.family(runs[name][0], C.ASYNC_FAMILIES[0])
        C.row(f, C.ids(C.ASYNC_FAMILIES[0], "nope", "unitask"))[C.PLAYER_MODE]["nope"]["mark"] = "wide"
        with self.assertRaises(H.GateError):
            C.async_data(runs)

    def test_a_mark_on_any_drawn_async_row_stops_the_charts(self):
        """Named here, not taken from charts.py: the NOPE rows, the CFE row and the three hand-written twins."""
        name = next(n for n in C.series_order(RUNS) if C.is_player(RUNS[n][0])
                    and RUNS[n][0]["config"] == C.ASYNC_CONFIG and not H.workstation(RUNS[n][0]))
        for fid in C.ASYNC_FAMILIES:
            drawn = [C.ids(fid, "nope", "unitask"), C.ids(fid, "nope", "awaitable"), C.ids(fid, "cfe", "task"),
                     fid + ".unitask.hand", fid + ".awaitable.hand", fid + ".task.hand"]
            for rid in drawn:
                for role in C.row(C.family(RUNS[name][0], fid), rid)[C.PLAYER_MODE]:
                    runs = runs_copy()
                    C.row(C.family(runs[name][0], fid), rid)[C.PLAYER_MODE][role]["mark"] = "wide"
                    with self.assertRaises(H.GateError, msg="{} {}".format(rid, role)):
                        C.async_data(runs)

    def test_no_ci_player_series_stops_the_async_chart(self):
        runs = {n: v for n, v in RUNS.items() if not C.is_player(v[0])}
        with self.assertRaises(H.GateError):
            C.async_data(runs)

    def test_a_withheld_async_ratio_reads_withheld(self):
        data = copy.deepcopy(C.async_data(RUNS))
        task, c = data["panels"][0]["ratios"][0]
        c.update(confirmed=False, why="not reproduced by the second run")
        for width in C.WIDTHS.values():
            svg = C.chart_async(data, "dark", width)
            self.assertIn(">{}: </tspan>".format(task), svg)
            self.assertIn(">withheld, not reproduced by the second run<", svg)
            self.assertEqual(len(re.findall(r">[^<]*× faster[^<]*</tspan>", svg)), 3)

    def test_the_code_size_chart_names_the_smaller_library(self):
        data = copy.deepcopy(C.size_data(SIZES))
        lv = data["levels"][0]
        lv["nope"], lv["cfe"] = 1_000_000, 3_000_000
        self.assertIn("NOPE adds 2.00 MB less", C.chart_size(data, "light"))
        lv["nope"], lv["cfe"] = 3_000_000, 1_000_000
        self.assertIn("CFE adds 2.00 MB less", C.chart_size(data, "light"))


    def test_the_code_size_chart_names_the_unity_version_of_its_data(self):
        data = copy.deepcopy(C.size_data(SIZES))
        self.assertIn(">Unity 6 IL2CPP, ", C.chart_size(data, "light"))
        data["short"] = C.unity_short("7000.0.0a23")
        self.assertIn(">Unity 7 (alpha) IL2CPP, ", C.chart_size(data, "light"))

    def test_a_link_lands_only_on_a_section_that_holds_the_charts_numbers(self):
        asyncs, size = copy.deepcopy(C.async_data(RUNS)), copy.deepcopy(C.size_data(SIZES))
        self.assertEqual(C.chart_links(asyncs, size)["async-mono"][0], "async-the-task-types-floors-2")
        asyncs["panels"][0]["ratios"][0][1]["ratio"] = 0.5
        with self.assertRaises(H.GateError):
            C.chart_links(asyncs, C.size_data(SIZES))
        size["levels"][0]["nope"] += 1
        with self.assertRaises(H.GateError):
            C.chart_links(C.async_data(RUNS), size)


class ReadmeTests(unittest.TestCase):
    """The four READMEs embed the charts and quote their numbers in text, which is not generated. A weak check of that
    text (CONTRIBUTING.md, "The README's charts and numbers"): each ratio they quote is on the page, and each run they
    link is a run of the charts. It does not know which runtime or scenario a sentence names."""
    READMES = ("README.md", "README-KR.md", "README-JP.md", "README-CN.md")

    def text(self, name):
        with open(os.path.join(H.REPO, name), encoding="utf-8") as fh:
            return fh.read()

    def test_every_readme_embeds_every_chart_centered_in_both_themes_and_widths(self):
        """The wide file from a 768 px viewport up, the 480 one below it (phones); the dark sources first, since the
        first matching source wins. No width on the img: each file shows at its own width, scaled down to the
        column."""
        for name in self.READMES:
            text = self.text(name)
            for chart in C.CHART_NAMES:
                d = "docs/benchmarks/charts/" + chart
                block = ('<p align="center">\n<a [^>]*><picture>\n'
                         '  <source media="\\(prefers-color-scheme: dark\\) and \\(min-width: 768px\\)" '
                         'srcset="{d}-dark-wide\\.svg">\n'
                         '  <source media="\\(prefers-color-scheme: dark\\)" srcset="{d}-dark\\.svg">\n'
                         '  <source media="\\(min-width: 768px\\)" srcset="{d}-light-wide\\.svg">\n'
                         '  <img src="{d}-light\\.svg" alt="[^"]+">\n'
                         '</picture></a><br>\n<sub>[^\n]+</sub>\n</p>\n').format(d=d)
                self.assertRegex(text, block, "{}: {}".format(name, chart))

    def test_every_chart_links_to_its_numbers_on_the_page_and_in_the_table_view(self):
        """The image, the caption's page link and its table link: charts.chart_links, which finds the page's section
        that holds the chart's numbers (#async-the-task-types-floors-2 is the Mono player's, not CoreCLR's)."""
        hrefs = C.readme_hrefs(C.chart_links(C.async_data(RUNS), C.size_data(SIZES)))
        for name in self.READMES:
            text = self.text(name)
            for chart in C.CHART_NAMES:
                page, table = hrefs[chart]
                m = re.search(r'<a [^>]*href="([^"]+)"[^>]*><picture>\n  <source [^\n]*charts/{}-dark-wide\.svg">'
                              r'(?:\n[^\n]*){{4}}\n<sub>([^\n]+)</sub>'.format(re.escape(chart)), text)
                self.assertIsNotNone(m, "{}: {}".format(name, chart))
                self.assertEqual(m.group(1), page, "{}: {}".format(name, chart))
                caption = re.findall(r'<a href="(docs/[^"]+)">', m.group(2))
                self.assertEqual(caption, [page, table], "{}: {}".format(name, chart))

    def test_every_ratio_or_speed_up_a_readme_quotes_is_on_the_page_or_drawn(self):
        """A ratio (0.35×) is the page's; a speed-up (2.9×, 2.9배, 2.9 倍) is one the charts draw (the table view's
        "At a glance"), so it was computed from the unrounded ratio."""
        with open(H.PAGE, encoding="utf-8") as fh:
            page = fh.read()
        table = C.chart_files()[os.path.join(C.CHARTS, "README.md")]
        for name in self.READMES:
            found = set(re.findall(r"(\d+\.\d+)\s?(?:×|배|倍)", self.text(name)))
            self.assertTrue(found, name)
            for n in sorted(found):
                self.assertTrue(n + "×" in page or n + "× faster" in table or "CFE " + n + "×" in table,
                                "{} quotes {}×, which neither the page nor the charts have".format(name, n))

    def test_every_run_a_readme_links_is_a_run_of_the_charts(self):
        table = C.chart_files()[os.path.join(C.CHARTS, "README.md")]
        for name in self.READMES:
            runs = set(re.findall(r"/actions/runs/(\d+)", self.text(name)))
            self.assertTrue(runs, name)
            for run in sorted(runs):
                self.assertIn(run, table, "{} links run {}, which no chart draws".format(name, run))


class CheckTests(unittest.TestCase):
    def test_check_reports_a_stale_a_missing_and_an_extra_file(self):
        with tempfile.TemporaryDirectory() as d:
            want = {os.path.join(d, "a-light.svg"): "<svg/>\n", os.path.join(d, "b-light.svg"): "<svg/>\n",
                    os.path.join(d, "README.md"): "# x\n"}
            quiet(H.write_files, want)
            self.assertEqual(C.stale(want, d), [])
            with open(os.path.join(d, "a-light.svg"), "w", encoding="utf-8") as fh:
                fh.write("<svg>old</svg>\n")
            os.remove(os.path.join(d, "b-light.svg"))
            with open(os.path.join(d, "old-dark.svg"), "w", encoding="utf-8") as fh:
                fh.write("<svg/>\n")
            got = C.stale(want, d)
            self.assertEqual(len(got), 3)
            self.assertTrue(got[0].endswith("a-light.svg"))
            self.assertTrue(got[1].endswith("b-light.svg"))
            self.assertTrue(got[2].endswith("old-dark.svg (not generated)"))

    def test_check_accepts_crlf_line_endings(self):
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "a-light.svg")
            with open(path, "w", encoding="utf-8", newline="\r\n") as fh:
                fh.write("<svg>\n</svg>\n")
            self.assertEqual(C.stale({path: "<svg>\n</svg>\n"}, d), [])

    def test_main_check_fails_on_a_stale_chart_and_writes_nothing(self):
        with tempfile.TemporaryDirectory() as d:
            with mock.patch.object(C, "CHARTS", d):
                self.assertEqual(quiet(C.main, ["--check"]), 1)
                self.assertEqual(os.listdir(d), [])
                self.assertEqual(quiet(C.main, []), 0)
                self.assertEqual(quiet(C.main, ["--check"]), 0)
                self.assertEqual(len(os.listdir(d)), 2 * len(C.WIDTHS) * len(C.CHART_NAMES) + 1)


class LayoutTests(unittest.TestCase):
    def test_wrap_keeps_every_line_within_the_width(self):
        text = " ".join(["Runs 48890424901 and 48895969474 of 2026-12-11."] * 6)
        lines = C.wrap(text, "foot")
        self.assertGreater(len(lines), 1)
        self.assertEqual(" ".join(lines), text)
        for line in lines:
            self.assertLessEqual(C.text_width(line, C.SIZE["foot"]) * C.WIDE_FONT, C.WIDTH - 2 * C.PAD)

    def test_text_width_grows_with_the_text_and_the_weight(self):
        self.assertGreater(C.text_width("W", 10), C.text_width("i", 10))
        self.assertGreater(C.text_width("NOPE", 10, True), C.text_width("NOPE", 10))
        self.assertAlmostEqual(C.text_width("ab", 20), 2 * C.text_width("ab", 10))

    def test_side_by_side_moves_a_long_note_to_its_own_line(self):
        self.assertTrue(C.side_by_side(".NET 8", "NOPE takes 0.73× CFE's time"))
        self.assertFalse(C.side_by_side("A very long runtime name with its version 8.0.34",
                                        "NOPE takes 0.35× CFE's time"))

    def test_one_long_note_moves_every_note_of_the_chart(self):
        short = (".NET 8", "NOPE takes 0.73× CFE's time")
        self.assertFalse(C.stacked([short, short]))
        self.assertTrue(C.stacked([short, ("A very long runtime name with its version 8.0.34", short[1])]))

    def test_a_long_title_wraps(self):
        svg = C.Svg("light", C.WIDTH, "A title far too long for one line of the chart, " * 2, "Subtitle",
                    "Lower is better")
        titles = [p for p in svg.parts if 'font-size="{}"'.format(C.SIZE["title"]) in p]
        self.assertGreater(len(titles), 1)

    def test_only_a_zero_is_drawn_as_the_zero_tick(self):
        svg = C.Svg("light", C.WIDTH, "t", "s", "Lower is better")
        self.assertEqual(svg.bar(0, 0, 0, "nope", "zero"), 2)
        self.assertEqual(svg.bar(0, 0, 0.4, "nope", "tiny"), C.MIN_BAR)
        self.assertEqual(svg.bar(0, 0, 50, "nope", "long"), 50)
        self.assertEqual([el.split(" ")[0] for el in svg.parts[-3:]], ["<rect", "<path", "<path"])

    def test_the_speed_up_comes_from_the_unrounded_ratio(self):
        self.assertEqual(C.speedup(0.3488132669485903), ("NOPE", "2.9×"))
        self.assertEqual(C.speedup(0.21250294611377873), ("NOPE", "4.7×"))  # 1 / 0.21 would give 4.8×
        self.assertEqual(C.speedup(0.2664195403332929), ("NOPE", "3.8×"))  # 1 / 0.27 would give 3.7×
        self.assertEqual(C.speedup(1.9900694370163778), ("CFE", "2.0×"))
        self.assertEqual(C.glance(0.3488), "2.9× faster than CFE (0.35× CFE's time)")
        self.assertEqual(C.glance(1.99), "CFE 2.0× faster (NOPE: 1.99× CFE's time)")
        self.assertEqual(C.glance(0.97), "As fast as CFE (0.97× CFE's time)")
        with self.assertRaises(H.GateError):
            C.speedup(0)

    def test_formats(self):
        self.assertEqual(C.fmt_ns(1739.2), "1,739 ns")
        self.assertEqual(C.fmt_ns(60.54), "60.5 ns")
        self.assertEqual(C.fmt_ns(1.234), "1.23 ns")
        self.assertEqual(C.fmt_b(6958), "6,958 B")
        self.assertEqual(C.fmt_size(3_268_008), "3.27 MB")
        self.assertEqual(C.fmt_size(132_592), "133 KB")
        self.assertEqual(C.sentence("enum error, IEquatable"), "Enum error, IEquatable")


if __name__ == "__main__":
    unittest.main()
