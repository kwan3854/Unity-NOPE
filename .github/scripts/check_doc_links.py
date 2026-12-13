#!/usr/bin/env python3
"""The relative links of the READMEs and the guides resolve (#232).

For every Markdown file it checks (DOCS, or the files given), every link that is not a URL must name a file or folder
of the repository, and every anchor (#...) must name a heading or an id of the page it points to, as GitHub renders
them. It reads Markdown links and images, reference definitions, and the href, src and srcset of HTML tags; text in
code blocks and code spans is not a link. URLs (http:, https:, mailto:) are not fetched.

It also checks that each README keeps the anchors in doc-anchors.json: links from outside the repository (the
analyzers' help links, release notes, issues) point at them, and the README of #232 keeps each old section's anchor
as a heading or an <a id> next to the guide that now holds the section. An anchor must be unique in its page.

GitHub's anchor of a heading: the heading's text, lower case, without its Markdown (emphasis, code spans, links,
escapes, HTML tags), with every character removed that is not a letter, a mark, a decimal digit, a connector, a
space or a hyphen, then each space a hyphen; a repeated anchor gets -1, -2, ... An <a id="x"> or <a name="x"> is the
anchor x (GitHub prefixes it with user-content-, and a link to #x still reaches it).

Usage: check_doc_links.py [FILE ...]
Tests: python3 .github/scripts/test_check_doc_links.py. Standard library only.
"""
import glob
import json
import os
import re
import sys
import unicodedata
import urllib.parse

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
ANCHORS_FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "doc-anchors.json")
# The documentation a reader reaches from the README: the READMEs, the guides (shipped in the package), the table view
# of the README's charts, and the contributors' guide that tells how to regenerate them.
DOCS = ("README.md", "README-KR.md", "README-JP.md", "README-CN.md", "CONTRIBUTING.md",
        "Packages/Unity-NOPE/Documentation~/**/*.md", "docs/benchmarks/charts/README.md")

FENCE = re.compile(r"^\s*(?:>\s*)*(?:[-*+]\s+|\d+[.)]\s+)?\s*(`{3,}|~{3,})")
CODE_SPAN = re.compile(r"(`+)(?:(?!\1).)+?\1")
INLINE = re.compile(r"!?\[(?:[^\[\]]|\[[^\[\]]*\])*\]\(\s*<?([^()\s<>]*(?:\([^()\s]*\)[^()\s<>]*)*)>?(?:\s+(?:\"[^\"]*\"|'[^']*'))?\s*\)")
REFERENCE = re.compile(r"^\s{0,3}\[[^\]]+\]:\s*<?(\S+?)>?(?:\s|$)")
ATTRIBUTE = re.compile(r"\b(href|src|srcset)\s*=\s*\"([^\"]*)\"", re.I)
EXPLICIT_ID = re.compile(r"<[a-z][^>]*?\b(?:id|name)\s*=\s*\"([^\"]+)\"", re.I)
HEADING = re.compile(r"^ {0,3}(#{1,6})[ \t]+(.*?)(?:[ \t]+#+)?[ \t]*$")
SCHEME = re.compile(r"^[A-Za-z][A-Za-z0-9+.-]*:")
LINE_ANCHOR = re.compile(r"^L\d+(?:C\d+)?(?:-L\d+(?:C\d+)?)?$")


def slug(text):
    """GitHub's anchor of a heading's text."""
    spans = []

    def keep_span(m):
        spans.append(m.group(0).strip("`").strip())
        return "\0{}\0".format(len(spans) - 1)
    t = CODE_SPAN.sub(keep_span, text)
    # An escaped character is text, never Markdown: keep - and _, drop the rest (the slug drops them anyway).
    t = re.sub(r"\\([!-/:-@\[-`{-~])", lambda m: m.group(1) if m.group(1) in "-_" else "", t)
    t = re.sub(r"!?\[([^\]]*)\]\([^)]*\)", r"\1", t)  # [text](url) -> text
    t = re.sub(r"<[^>\s][^>]*>", "", t)  # HTML tags
    t = re.sub(r"(\*+)(\S(?:.*?\S)?)\1", r"\2", t)  # *emphasis*
    t = re.sub(r"(?<!\w)(_+)(\S(?:.*?\S)?)\1(?!\w)", r"\2", t)  # _emphasis_, not snake_case
    t = re.sub("\0(\\d+)\0", lambda m: spans[int(m.group(1))], t)
    t = t.strip().lower()
    keep = []
    for ch in t:
        cat = unicodedata.category(ch)
        if cat[0] in "LM" or cat in ("Nd", "Nl", "Pc") or ch in "- ":
            keep.append(ch)
    return "".join(keep).replace(" ", "-")


def strip_code(lines, spans=True):
    """The lines with fenced code blocks blanked and (with spans) code spans removed; line numbers kept."""
    out, fence = [], None
    for line in lines:
        m = FENCE.match(line)
        if fence is None and m:
            fence = m.group(1)[0] * 3
            out.append("")
            continue
        if fence is not None:
            if m and m.group(1).startswith(fence):
                fence = None
            out.append("")
            continue
        out.append(CODE_SPAN.sub("", line) if spans else line)
    return out


ANCHORS = {}  # path -> anchors(path), read once per run


def anchors(path):
    """{anchor: count} of a Markdown file: its headings (with GitHub's -1, -2) and its explicit ids."""
    if path in ANCHORS:
        return ANCHORS[path]
    with open(path, encoding="utf-8") as fh:
        lines = strip_code(fh.read().splitlines(), spans=False)
    seen, out = {}, {}
    for line in lines:
        m = HEADING.match(line)
        if m:
            base = slug(m.group(2))
            n = seen.get(base, 0)
            seen[base] = n + 1
            a = base if n == 0 else "{}-{}".format(base, n)
            out[a] = out.get(a, 0) + 1
        for m in EXPLICIT_ID.finditer(line):
            out[m.group(1)] = out.get(m.group(1), 0) + 1
    ANCHORS[path] = out
    return out


def links(path):
    """(line number, target) of every link of a Markdown file outside code."""
    with open(path, encoding="utf-8") as fh:
        lines = strip_code(fh.read().splitlines())
    out = []
    for i, line in enumerate(lines, 1):
        for m in INLINE.finditer(line):
            out.append((i, m.group(1)))
        m = REFERENCE.match(line)
        if m:
            out.append((i, m.group(1)))
        for m in ATTRIBUTE.finditer(line):
            if m.group(1).lower() == "srcset":
                out += [(i, part.strip().split()[0]) for part in m.group(2).split(",") if part.strip()]
            else:
                out.append((i, m.group(2)))
    return out


def rel(path):
    return os.path.relpath(path, REPO).replace(os.sep, "/")


def check_file(path):
    """Problems of one Markdown file: 'file:line: message'."""
    problems = []
    for line, target in links(path):
        if not target or SCHEME.match(target) or target.startswith("//"):
            continue
        where = "{}:{}".format(rel(path), line)
        file_part, _, fragment = target.partition("#")
        file_part = urllib.parse.unquote(file_part)
        if file_part.startswith("/"):
            dest = os.path.join(REPO, file_part.lstrip("/"))
        elif file_part:
            dest = os.path.normpath(os.path.join(os.path.dirname(path), file_part))
        else:
            dest = path
        if not os.path.exists(dest):
            problems.append("{}: {} names no file of the repository".format(where, target))
            continue
        if not os.path.abspath(dest).startswith(REPO + os.sep) and os.path.abspath(dest) != REPO:
            problems.append("{}: {} leaves the repository".format(where, target))
            continue
        if not fragment:
            continue
        fragment = urllib.parse.unquote(fragment)
        if dest.endswith(".md") and os.path.isfile(dest):
            if fragment not in anchors(dest):
                problems.append("{}: {} names no heading or id of {}".format(where, target, rel(dest)))
        elif not LINE_ANCHOR.match(fragment):
            problems.append("{}: {} has an anchor, but {} is not a Markdown file".format(where, target, rel(dest)))
    for a, n in sorted(anchors(path).items()):
        if n > 1:
            problems.append("{}: the anchor #{} is defined {} times".format(rel(path), a, n))
    return problems


def required(path, spec):
    """Problems of the anchors doc-anchors.json requires of a file."""
    have = anchors(path)
    return ["{}: the anchor #{} is gone; {}".format(rel(path), a, spec.get("why", "doc-anchors.json requires it"))
            for a in spec["anchors"] if a not in have]


def doc_files():
    out = []
    for pattern in DOCS:
        out += sorted(glob.glob(os.path.join(REPO, pattern), recursive=True))
    return out


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    files = [os.path.abspath(f) for f in argv] or doc_files()
    problems = []
    for f in files:
        problems += check_file(f)
    with open(ANCHORS_FILE, encoding="utf-8") as fh:
        specs = json.load(fh)
    for name, spec in specs.items():
        if name.startswith("_"):
            continue
        path = os.path.join(REPO, name)
        if not argv or path in files:
            problems += required(path, spec)
    for p in problems:
        print("::error title=Documentation links::" + p)
    print("{} file(s), {} problem(s)".format(len(files), len(problems)))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
