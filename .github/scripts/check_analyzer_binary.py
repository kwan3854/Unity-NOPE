#!/usr/bin/env python3
"""The analyzer DLL in the package is the build output of dotnet/src/NOPE.Analyzers, and nothing else (#146).

Unity does not build the analyzer: it hands Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.dll to the
C# compiler as it is. A committed binary can go stale when its sources change, and nobody can review its
bytes. So the build of dotnet/src/NOPE.Analyzers is deterministic (pinned compiler, no PDB, no generated
attributes; see the project file), and this script

  - builds the project in Release (or, with --no-build, takes the output of a build the caller ran) and
    compares the output with the committed DLL, byte for byte;
  - checks the DLL's .meta, because the import settings are what makes Unity treat the file as an analyzer
    and keep it out of every player: label RoslynAnalyzer, "Any Platform" off, Editor off, no platform on.
    Unity's own view of the same settings is tested in Assets/Tests/AnalyzerProbe/Editor.

Usage: check_analyzer_binary.py              build, compare, check the .meta
       check_analyzer_binary.py --no-build   compare with the output of an earlier `dotnet build -c Release`
       check_analyzer_binary.py --write      build, then copy the output over the committed DLL
                                             (after a change to the analyzer; commit the DLL with the change)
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
PROJECT = os.path.join("dotnet", "src", "NOPE.Analyzers", "NOPE.Analyzers.csproj")
BUILT = os.path.join("dotnet", "src", "NOPE.Analyzers", "bin", "Release", "netstandard2.0", "NOPE.Analyzers.dll")
COMMITTED = os.path.join("Packages", "Unity-NOPE", "Runtime", "Analyzers", "NOPE.Analyzers.dll")
LABEL = "RoslynAnalyzer"


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def compare(built, committed):
    """Problems (messages) when the two byte strings differ; [] when they are equal."""
    if built == committed:
        return []
    first = next((i for i, (a, b) in enumerate(zip(built, committed)) if a != b), min(len(built), len(committed)))
    return ["the committed analyzer DLL is not the build output of its sources:\n"
            "  committed: {} bytes, sha256 {}\n"
            "  built:     {} bytes, sha256 {}\n"
            "  first difference at byte {}\n"
            "Run `python3 .github/scripts/check_analyzer_binary.py --write` and commit the DLL together with "
            "the change to dotnet/src/NOPE.Analyzers. If the sources did not change, the build is no longer "
            "deterministic: find out what changed (SDK, pinned packages) before committing anything.".format(
                len(committed), sha256(committed), len(built), sha256(built), first)]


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
    """Problems of the DLL's .meta text: what Unity needs to treat the file as an analyzer and nothing else."""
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
    for required in ("Any:", "Editor: Editor"):
        if by_name.get(required) != ["0"]:
            problems.append("platformData must hold exactly one '{}' entry with 'enabled: 0' (found: {}); a DLL without "
                            "it is imported as a plugin for that platform".format(required, by_name.get(required, "none")))
    for name, enabled in blocks:
        if enabled != "0":
            problems.append("platform entry '{}' has enabled: {}; the analyzer must not be part of any platform".format(
                name, enabled))
    return problems


def build(repo):
    cmd = ["dotnet", "build", os.path.join(repo, PROJECT), "-c", "Release", "--nologo"]
    print("+ " + " ".join(cmd), flush=True)
    return subprocess.call(cmd)


def main(argv=None, repo=REPO):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--no-build", action="store_true", help="compare with an existing Release build output")
    parser.add_argument("--write", action="store_true", help="copy the build output over the committed DLL")
    args = parser.parse_args(argv)

    built_path = os.path.join(repo, BUILT)
    committed_path = os.path.join(repo, COMMITTED)
    if not args.no_build:
        code = build(repo)
        if code != 0:
            print("error: the analyzer project does not build (exit code {})".format(code), file=sys.stderr)
            return 1
    if not os.path.isfile(built_path):
        print("error: no build output at {}; run without --no-build, or build dotnet/NOPE.sln in Release first".format(
            BUILT), file=sys.stderr)
        return 1
    with open(built_path, "rb") as fh:
        built = fh.read()

    if args.write:
        os.makedirs(os.path.dirname(committed_path), exist_ok=True)
        shutil.copyfile(built_path, committed_path)
        print("wrote {} ({} bytes, sha256 {})".format(COMMITTED, len(built), sha256(built)))

    problems = []
    if not os.path.isfile(committed_path):
        problems.append("{} does not exist; run with --write".format(COMMITTED))
    else:
        with open(committed_path, "rb") as fh:
            problems += compare(built, fh.read())
    meta_path = committed_path + ".meta"
    if not os.path.isfile(meta_path):
        problems.append("{}.meta does not exist".format(COMMITTED))
    else:
        with open(meta_path, encoding="utf-8") as fh:
            problems += ["{}.meta: {}".format(COMMITTED, p) for p in meta_problems(fh.read())]

    for problem in problems:
        print("error: " + problem, file=sys.stderr)
    if problems:
        return 1
    print("ok: {} is the build output of dotnet/src/NOPE.Analyzers ({} bytes, sha256 {}); the .meta labels it {} and "
          "enables no platform".format(COMMITTED, len(built), sha256(built), LABEL))
    return 0


if __name__ == "__main__":
    sys.exit(main())
