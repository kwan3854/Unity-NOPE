#!/usr/bin/env python3
"""The analyzer DLLs in the package are the build output of their sources, and nothing else (#146, #305).

Unity does not build an analyzer: it hands Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.dll to the
C# compiler as it is, and NOPE.Analyzers.CodeFixes.dll, the code fixes next to it, to the IDE (through the
project files; the compiler gets it too and finds nothing in it). A committed binary can go stale when its
sources change, and nobody can review its bytes. So the builds of dotnet/src/NOPE.Analyzers and
dotnet/src/NOPE.Analyzers.CodeFixes are deterministic (pinned compiler, no PDB, no generated attributes; see
the project files), and this script

  - builds the projects in Release (or, with --no-build, takes the output of a build the caller ran) and
    compares each output with the committed DLL, byte for byte;
  - checks each DLL's .meta, because the import settings are what makes Unity treat the file as an analyzer
    and keep it out of every player: label RoslynAnalyzer, "Any Platform" off, Editor off, no platform on.
    Unity's own view of the same settings is tested in Assets/Tests/AnalyzerProbe/Editor;
  - walks the whole package and fails on every other binary, and on every other .meta that makes Unity
    treat a file as a plugin or as an analyzer. The byte comparison says nothing about a third DLL: Unity
    hands every DLL with the label RoslynAnalyzer to the compiler of the user's project, and loads every
    other managed DLL. So the DLLs above are the only binaries the package may hold
    (`release.py package-check` runs the same walk over the tracked files).

Usage: check_analyzer_binary.py              build, compare, check the .meta files
       check_analyzer_binary.py --no-build   compare with the output of an earlier `dotnet build -c Release`
       check_analyzer_binary.py --write      build, then copy the outputs over the committed DLLs
                                             (after a change to their sources; commit the DLLs with the change)
Standard library only.
"""
import argparse
import hashlib
import os
import re
import shutil
import subprocess
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PACKAGE = os.path.join("Packages", "Unity-NOPE")
LABEL = "RoslynAnalyzer"


class Binary:
    """One DLL of the package and the project it is built from."""

    def __init__(self, name):
        self.name = name
        # Relative to the package, with forward slashes.
        self.allowed = "Runtime/Analyzers/{}.dll".format(name)
        self.committed = os.path.join(PACKAGE, *self.allowed.split("/"))
        self.source = "dotnet/src/{}".format(name)
        self.project = os.path.join("dotnet", "src", name, name + ".csproj")
        self.built = os.path.join("dotnet", "src", name, "bin", "Release", "netstandard2.0", name + ".dll")


# The binaries of the package. Everything below treats their paths, and their .meta files, as the allowlist.
# The code fixes reference the analyzers, so their project builds both.
ANALYZERS = Binary("NOPE.Analyzers")
CODE_FIXES = Binary("NOPE.Analyzers.CodeFixes")
BINARIES = (ANALYZERS, CODE_FIXES)
ALLOWED = tuple(binary.allowed for binary in BINARIES)
ALLOWED_SHOWN = " and ".join(ALLOWED)

# What Unity, a compiler or an operating system loads as code. A file is a binary by its name or by its first bytes.
BINARY_EXTENSIONS = (".dll", ".exe", ".winmd", ".netmodule", ".so", ".dylib", ".bundle", ".a", ".lib", ".o", ".obj",
                     ".aar", ".jar", ".wasm")
BINARY_SIGNATURES = (
    (b"MZ", "a Windows or .NET executable (MZ)"),
    (b"\x7fELF", "an ELF binary"),
    (b"\xfe\xed\xfa\xce", "a Mach-O binary"),
    (b"\xfe\xed\xfa\xcf", "a Mach-O binary"),
    (b"\xce\xfa\xed\xfe", "a Mach-O binary"),
    (b"\xcf\xfa\xed\xfe", "a Mach-O binary"),
    (b"\xca\xfe\xba\xbe", "a universal Mach-O binary or a Java class"),
    (b"\xbe\xba\xfe\xca", "a universal Mach-O binary"),
    (b"\xca\xfe\xba\xbf", "a universal Mach-O binary (64-bit header, FAT_MAGIC_64)"),
    (b"\xbf\xba\xfe\xca", "a universal Mach-O binary (64-bit header, FAT_MAGIC_64)"),
    (b"\x00asm", "a WebAssembly module"),
)


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def compare(built, committed, binary=ANALYZERS):
    """Problems (messages) when the two byte strings differ; [] when they are equal."""
    if built == committed:
        return []
    first = next((i for i, (a, b) in enumerate(zip(built, committed)) if a != b), min(len(built), len(committed)))
    return ["the committed {} is not the build output of its sources:\n"
            "  committed: {} bytes, sha256 {}\n"
            "  built:     {} bytes, sha256 {}\n"
            "  first difference at byte {}\n"
            "Run `python3 .github/scripts/check_analyzer_binary.py --write` and commit the DLL together with "
            "the change to {}. If the sources did not change, the build is no longer "
            "deterministic: find out what changed (SDK, pinned packages) before committing anything.".format(
                binary.allowed, len(committed), sha256(committed), len(built), sha256(built), first, binary.source)]


def platform_blocks(meta):
    """[(platform line, enabled value or None)] for every entry of platformData in a PluginImporter .meta."""
    blocks = []
    lines = meta.splitlines()
    for i, line in enumerate(lines):
        if not re.match(r"^\s*-\s*first:\s*$", line):
            continue
        name = lines[i + 1].strip() if i + 1 < len(lines) else ""
        enabled = None
        for follow in lines[i + 2:]:
            if re.match(r"^\s*-\s*first:\s*$", follow):
                break
            m = re.match(r"^\s*enabled:\s*(\S+)\s*$", follow)
            if m:
                enabled = m.group(1)
                break
        blocks.append((name, enabled))
    return blocks


def meta_problems(meta):
    """Problems of a DLL's .meta text: what Unity needs to treat the file as an analyzer and nothing else."""
    problems = []
    if not re.search(r"^guid:\s*[0-9a-f]{32}\s*$", meta, re.M):
        problems.append("no guid")
    if not re.search(r"^PluginImporter:\s*$", meta, re.M):
        problems.append("not a PluginImporter .meta")
    labels = re.search(r"^labels:\s*\n((?:-\s*.*\n)+)", meta, re.M)
    names = [l[1:].strip() for l in labels.group(1).splitlines()] if labels else []
    if LABEL not in names:
        problems.append("the asset label {} is missing (labels: {}); without it Unity does not pass the DLL to the "
                        "compiler".format(LABEL, names or "none"))
    blocks = platform_blocks(meta)
    by_name = {}
    for name, enabled in blocks:
        by_name.setdefault(name, []).append(enabled)
    for setting, why in (("isPreloaded", "Unity would load the DLL when the Editor starts"),
                         ("validateReferences", "Unity would try to resolve Microsoft.CodeAnalysis, which no project has")):
        if not re.search(r"^\s*{}:\s*0\s*$".format(setting), meta, re.M):
            problems.append("'{}: 0' is missing; with it on, {}".format(setting, why))
    for required in ("Any:", "Editor: Editor"):
        if by_name.get(required) != ["0"]:
            problems.append("platformData must hold exactly one '{}' entry with 'enabled: 0' (found: {}); a DLL without "
                            "it is imported as a plugin for that platform".format(required, by_name.get(required, "none")))
    for name, enabled in blocks:
        if enabled != "0":
            problems.append("platform entry '{}' has enabled: {}; the analyzer must not be part of any platform".format(
                name, enabled))
    return problems


# The importer of a plugin, in any YAML spelling of the key: "PluginImporter:" with its settings below it (as
# Unity writes it), "PluginImporter: {...}" with them on the same line, or the key quoted. The check of the
# analyzer's own .meta (meta_problems) keeps to Unity's spelling: there it accepts, here it refuses.
PLUGIN_IMPORTER = re.compile(r"""^[ \t]*(?:PluginImporter|"PluginImporter"|'PluginImporter')[ \t]*:""", re.M)

# The label as a word of its own, in any case and in any YAML spelling that keeps the word in the file:
# "- RoslynAnalyzer", "  - RoslynAnalyzer", "- 'RoslynAnalyzer'", "labels: [Other, RoslynAnalyzer]".
LABEL_WORD = re.compile(r"(?<![A-Za-z0-9_]){}(?![A-Za-z0-9_])".format(LABEL), re.I)


# The key labels, also quoted: a YAML reader sees the same key in "labels" and 'labels'.
LABELS_KEY = re.compile(r"""^(\s*)(?:labels|"labels"|'labels')\s*:(.*)$""")


class _Scalars:
    """The scalars of a YAML value, fed line by line, each as it is written (quotes and escapes kept).

    It reads block sequences ("- A", also "- - A") and flow sequences ("[A, [B]]") nested at any depth and
    over several lines, and leaves out comments: a '#' at the start of a line or after a space, outside a
    quoted string. A quote opens a string only at the start of a scalar, as in YAML ("don't" is plain), also
    after an anchor or a tag ('&a "x"', '!!str "x"'). Inside single quotes, '' is a quote of the string (#271).
    """

    def __init__(self):
        self.items = []
        self.current = ""
        self.quote = None
        self.depth = 0

    def open(self):
        """True inside a flow sequence or a quoted string: the value goes on, whatever the next line's indent."""
        return self.quote is not None or self.depth > 0

    def feed(self, line):
        i = 0
        while i < len(line):
            ch = line[i]
            if self.quote:
                self.current += ch
                if self.quote == '"' and ch == "\\" and i + 1 < len(line):
                    self.current += line[i + 1]
                    i += 2
                    continue
                if self.quote == "'" and ch == "'" and line[i + 1:i + 2] == "'":
                    self.current += "'"
                    i += 2
                    continue
                if ch == self.quote:
                    self.quote = None
            elif ch == "#" and (i == 0 or line[i - 1] in " \t"):
                break
            elif ch in "'\"" and self._at_start():
                self.quote = ch
                self.current += ch
            elif ch in "[],":
                self.depth = max(0, self.depth + {"[": 1, "]": -1}.get(ch, 0))
                self.end()
            elif ch == "-" and not self.current.strip() and line[i + 1:i + 2] in ("", " ", "\t"):
                self.end()
            else:
                self.current += ch
            i += 1
        if self.open():
            self.current += " "
        else:
            self.end()

    def _at_start(self):
        """True at the start of a scalar: nothing written yet but its anchor and its tag."""
        return all(word[0] in "&!" for word in self.current.split())

    def end(self):
        if self.current.strip():
            self.items.append(self.current.strip())
        self.current = ""


def declared_labels(meta):
    """The labels a .meta declares, each as it is written.

    Block style (indented or not, nested), flow style (on the line of the key or below it, over several lines,
    nested), and both after a comment on the line of the key. The value ends at the first line, outside a flow
    sequence and a quoted string, that is indented less than the key, or as much and is not a "- " item.
    """
    labels = []
    lines = meta.splitlines()
    for i, line in enumerate(lines):
        m = LABELS_KEY.match(line)
        if not m:
            continue
        indent = len(m.group(1))
        scalars = _Scalars()
        scalars.feed(m.group(2))
        for follow in lines[i + 1:]:
            if not scalars.open():
                stripped = follow.strip()
                if not stripped or stripped.startswith("#"):
                    continue
                depth = len(follow) - len(follow.lstrip())
                if depth < indent or (depth == indent and not re.match(r"-(\s|$)", stripped)):
                    break
            scalars.feed(follow)
        # A flow sequence or a quoted string left open at the end of the file still holds what was read (#271).
        scalars.end()
        labels += scalars.items
    return labels


def stray_label_problem(meta):
    """Why a .meta other than the analyzer's is refused for a label; None when its labels are harmless."""
    if LABEL_WORD.search(meta):
        return "carries the label {}".format(LABEL)
    for label in declared_labels(meta):
        # A double-quoted YAML string can spell the word without holding it ("Roslyn\x41nalyzer").
        if "\\" in label:
            return "carries the label {}, written with an escape, which may spell {}".format(label, LABEL)
        # An alias stands for a value written elsewhere in the file, which this check does not follow.
        if label.startswith("*"):
            return "carries the label {}, an alias of a value written elsewhere, which may spell {}".format(label, LABEL)
    return None


def binary_kind(rel, head):
    """Why a file of the package is a binary (its name, or its first bytes `head`); None when it is not one."""
    extension = os.path.splitext(rel)[1].lower()
    if extension in BINARY_EXTENSIONS:
        return "the extension {}".format(extension)
    for signature, what in BINARY_SIGNATURES:
        if head.startswith(signature):
            return "its first bytes are those of {}".format(what)
    return None


def package_files(package_dir):
    """Every file under the package, relative to it, with forward slashes."""
    found = []
    for root, _dirs, names in os.walk(package_dir):
        for name in names:
            found.append(os.path.relpath(os.path.join(root, name), package_dir).replace(os.sep, "/"))
    return sorted(found)


def stray_problems(package_dir, rels):
    """Problems for every file of the package that Unity would load as code, other than the allowlisted DLLs.

    `rels` are paths relative to the package, with forward slashes. A problem is: a binary; a .meta with the
    label RoslynAnalyzer (Unity hands the file next to it to the compiler); a PluginImporter .meta (Unity
    imports the file next to it as a plugin, and a source file as a native plugin).
    """
    problems = []
    for rel in sorted(rels):
        if rel in ALLOWED or rel in tuple(allowed + ".meta" for allowed in ALLOWED):
            continue
        path = os.path.join(package_dir, *rel.split("/"))
        shown = "{}/{}".format(PACKAGE.replace(os.sep, "/"), rel)
        if rel.lower().endswith(".meta"):
            with open(path, encoding="utf-8", errors="replace") as fh:
                meta = fh.read()
            if PLUGIN_IMPORTER.search(meta):
                problems.append("{} is a PluginImporter .meta: Unity imports the file next to it as a plugin. The only "
                                "plugins of the package are {}".format(shown, ALLOWED_SHOWN))
            label = stray_label_problem(meta)
            if label:
                problems.append("{} {}: Unity hands the file next to it to the C# compiler of every "
                                "project that installs the package. The only files of the package with that label "
                                "are {}".format(shown, label, ALLOWED_SHOWN))
            continue
        with open(path, "rb") as fh:
            head = fh.read(4)
        kind = binary_kind(rel, head)
        if kind:
            problems.append("{} is a binary ({}). The only binaries the package may hold are {}: CI rebuilds them "
                            "from their sources under dotnet/src and compares the bytes, and nobody can review "
                            "another one".format(shown, kind, ALLOWED_SHOWN))
    return problems


def build(repo):
    cmd = ["dotnet", "build", os.path.join(repo, CODE_FIXES.project), "-c", "Release", "--nologo"]
    print("+ " + " ".join(cmd), flush=True)
    return subprocess.call(cmd)


def binary_problems(repo, binary, write):
    """Problems of one committed DLL and its .meta against the build output; (problems, what the build made)."""
    built_path = os.path.join(repo, binary.built)
    committed_path = os.path.join(repo, binary.committed)
    if not os.path.isfile(built_path):
        return ["no build output at {}; run without --no-build, or build dotnet/NOPE.sln in Release first".format(
            binary.built)], None
    with open(built_path, "rb") as fh:
        built = fh.read()

    if write:
        os.makedirs(os.path.dirname(committed_path), exist_ok=True)
        shutil.copyfile(built_path, committed_path)
        print("wrote {} ({} bytes, sha256 {})".format(binary.committed, len(built), sha256(built)))

    problems = []
    if not os.path.isfile(committed_path):
        problems.append("{} does not exist; run with --write".format(binary.committed))
    else:
        with open(committed_path, "rb") as fh:
            problems += compare(built, fh.read(), binary)
    meta_path = committed_path + ".meta"
    if not os.path.isfile(meta_path):
        problems.append("{}.meta does not exist".format(binary.committed))
    else:
        with open(meta_path, encoding="utf-8") as fh:
            problems += ["{}.meta: {}".format(binary.committed, p) for p in meta_problems(fh.read())]
    return problems, built


def main(argv=None, repo=REPO):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--no-build", action="store_true", help="compare with an existing Release build output")
    parser.add_argument("--write", action="store_true", help="copy the build outputs over the committed DLLs")
    args = parser.parse_args(argv)

    if not args.no_build:
        code = build(repo)
        if code != 0:
            print("error: the analyzer projects do not build (exit code {})".format(code), file=sys.stderr)
            return 1

    problems = []
    made = []
    for binary in BINARIES:
        found, built = binary_problems(repo, binary, args.write)
        problems += found
        if built is not None:
            made.append("{} is the build output of {} ({} bytes, sha256 {})".format(
                binary.committed, binary.source, len(built), sha256(built)))
    package_dir = os.path.join(repo, PACKAGE)
    problems += stray_problems(package_dir, package_files(package_dir))

    for problem in problems:
        print("error: " + problem, file=sys.stderr)
    if problems:
        return 1
    for line in made:
        print("ok: " + line)
    print("ok: each .meta labels its DLL {} and enables no platform; the package holds no other binary, plugin or "
          "analyzer".format(LABEL))
    return 0


if __name__ == "__main__":
    sys.exit(main())
