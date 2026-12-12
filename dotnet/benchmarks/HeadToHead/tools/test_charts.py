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

    def test_every_chart_exists_in_both_themes(self):
        names = {os.path.basename(p) for p in C.chart_files()}
        for chart in C.CHART_NAMES:
            for theme in ("light", "dark"):
                self.assertIn("{}-{}.svg".format(chart, theme), names)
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
            theme = "dark" if path.endswith("-dark.svg") else "light"
            used = set(re.findall(r'(?:fill|stroke)="(#[0-9a-f]{6})"', text))
            self.assertTrue(used, path)
            self.assertLessEqual(used, set(C.THEMES[theme].values()), path)

    def test_the_accent_marks_nope_and_nothing_else(self):
        for path, text in C.chart_files().items():
            if not path.endswith(".svg"):
                continue
            c = C.THEMES["dark" if path.endswith("-dark.svg") else "light"]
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
        """Measured with the Helvetica widths the layout uses, widened by WIDE_FONT for the wider sans of a viewer."""
        for path, text in C.chart_files().items():
            if not path.endswith(".svg"):
                continue
            root = ET.fromstring(text)
            width = float(root.get("width"))
            for el in root.iter(SVG + "text"):
                w = C.text_width(el.text or "", float(el.get("font-size")), el.get("font-weight") == "600")
                x = float(el.get("x"))
                anchor = el.get("text-anchor", "start")
                left, right = (x - w, x) if anchor == "end" else (x, x + w)
                self.assertGreaterEqual(left, 0, "{}: {!r}".format(path, el.text))
                self.assertLessEqual(right, width, "{}: {!r}".format(path, el.text))

    def test_the_table_view_carries_every_charted_ratio(self):
        table = C.chart_files()[os.path.join(C.CHARTS, "README.md")]
        for d in C.time_data(RUNS):
            self.assertIn(C.fmt_x(d["ratio"]) + " (reproduced)" if d["confirmed"] else "withheld: " + d["why"], table)


class PublicationRuleTests(unittest.TestCase):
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

    def test_no_ci_player_series_stops_the_async_chart(self):
        runs = {n: v for n, v in RUNS.items() if not C.is_player(v[0])}
        with self.assertRaises(H.GateError):
            C.async_data(runs)

    def test_a_withheld_async_ratio_reads_withheld(self):
        data = copy.deepcopy(C.async_data(RUNS))
        task, c = data["panels"][0]["ratios"][0]
        c.update(confirmed=False, why="not reproduced by the second run")
        svg = C.chart_async(data, "dark")
        self.assertIn("withheld on " + task, svg)

    def test_the_code_size_chart_names_the_smaller_library(self):
        data = copy.deepcopy(C.size_data(SIZES))
        lv = data["levels"][0]
        lv["nope"], lv["cfe"] = 1_000_000, 3_000_000
        self.assertIn("NOPE adds 2.00 MB less", C.chart_size(data, "light"))
        lv["nope"], lv["cfe"] = 3_000_000, 1_000_000
        self.assertIn("CFE adds 2.00 MB less", C.chart_size(data, "light"))


class ReadmeTests(unittest.TestCase):
    """The four READMEs embed the charts and quote their numbers in text, which is not generated. A weak check of that
    text (CONTRIBUTING.md, "The README's charts and numbers"): each ratio they quote is on the page, and each run they
    link is a run of the charts. It does not know which runtime or scenario a sentence names."""
    READMES = ("README.md", "README-KR.md", "README-JP.md", "README-CN.md")

    def text(self, name):
        with open(os.path.join(H.REPO, name), encoding="utf-8") as fh:
            return fh.read()

    def test_every_readme_embeds_every_chart_in_both_themes(self):
        for name in self.READMES:
            text = self.text(name)
            for chart in C.CHART_NAMES:
                self.assertIn('srcset="docs/benchmarks/charts/{}-dark.svg"'.format(chart), text, name)
                self.assertIn('src="docs/benchmarks/charts/{}-light.svg"'.format(chart), text, name)

    def test_every_readme_shows_the_charts_at_their_own_width(self):
        """A smaller width would shrink the labels further on a phone; a larger one would blur nothing but waste room."""
        for name in self.READMES:
            widths = re.findall(r'<img src="docs/benchmarks/charts/[^"]+" width="(\d+)"', self.text(name))
            self.assertEqual(len(widths), len(C.CHART_NAMES), name)
            self.assertEqual(set(widths), {str(C.WIDTH)}, name)

    def test_every_ratio_a_readme_quotes_is_on_the_page(self):
        with open(H.PAGE, encoding="utf-8") as fh:
            page = fh.read()
        for name in self.READMES:
            ratios = set(re.findall(r"\d+\.\d+×", self.text(name)))
            self.assertTrue(ratios, name)
            for r in sorted(ratios):
                self.assertIn(r, page, "{} quotes {}, which the page does not have".format(name, r))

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
                self.assertEqual(len(os.listdir(d)), 2 * len(C.CHART_NAMES) + 1)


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
        svg = C.Svg("light", "A title far too long for one line of the chart, " * 2, "Subtitle", "Lower is better")
        titles = [p for p in svg.parts if 'font-size="{}"'.format(C.SIZE["title"]) in p]
        self.assertGreater(len(titles), 1)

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
