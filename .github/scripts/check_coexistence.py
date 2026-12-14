#!/usr/bin/env python3
"""Source checks of the coexistence smoke test (#109, dotnet/tests/NOPE.Coexistence/README.md).

The IL checks (every public type and extension family used, foreign calls bound the same with and without NOPE's
namespaces) are in dotnet/tools/ApiCoverage (--coexistence). This script checks what the IL cannot show:

  - Aliases. The smoke sources use only the aliases the user documentation gives (README*.md and
    Packages/Unity-NOPE/Documentation~/**/*.md: every `using X = Y;` line there), and AllNamespaces.cs declares
    every one of them. The documents must agree with each other: one name, one target.
  - Namespaces. AllNamespaces.cs imports every namespace of NOPE's public types (dotnet/api/*/PublicAPI.*.txt);
    ForeignCallsWithoutNope.cs imports none of them and declares no alias.
  - Versions. The library versions are pinned: R3 and MessagePipe in dotnet/Directory.Packages.props equal those
    of the coexistence Unity manifest (both vehicles test one version), UniTask there equals the main project's
    (Packages/manifest.json), and every library of the manifest is an exact version. A bump edits these files
    together, in one pull request.

Run from anywhere: python3 .github/scripts/check_coexistence.py [--root REPO]. Exit code 0 when every check passes,
1 otherwise (each problem printed as a GitHub annotation on CI).
"""
import argparse
import glob
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

SMOKE = "dotnet/tests/NOPE.Coexistence"
UNITY = SMOKE + "/Unity"
ALL_NAMESPACES = UNITY + "/Assets/Coexistence/AllNamespaces.cs"
WITHOUT_NOPE = UNITY + "/Assets/Coexistence/ForeignCallsWithoutNope.cs"
COEXISTENCE_MANIFEST = UNITY + "/Packages/manifest.json"
MAIN_MANIFEST = "Packages/manifest.json"
PACKAGES_PROPS = "dotnet/Directory.Packages.props"
R3_ASMDEF = "Packages/Unity-NOPE/Integrations/R3/NOPE.R3.asmdef"
R3_FLOOR_PROPS = "dotnet/src/NOPE.R3.Floor/Directory.Packages.props"
R3_FLOOR_LOCK = "dotnet/src/NOPE.R3.Floor/packages.lock.json"
MEMORYPACK_ASMDEF = "Packages/Unity-NOPE/Integrations/MemoryPack/NOPE.MemoryPack.asmdef"
MEMORYPACK_FLOOR_PROPS = "dotnet/src/NOPE.MemoryPack.Floor/Directory.Packages.props"
MEMORYPACK_FLOOR_LOCK = "dotnet/src/NOPE.MemoryPack.Floor/packages.lock.json"
DOC_GLOBS = ("README*.md", "Packages/Unity-NOPE/Documentation~/**/*.md")
API_GLOB = "dotnet/api/*/PublicAPI.*.txt"

# The NuGet package of .NET and the Unity packages of the same library, which must carry one version.
SAME_VERSION = {
    "R3": ("org.nuget.r3", "com.cysharp.r3"),
    "MessagePipe": ("com.cysharp.messagepipe", "com.cysharp.messagepipe.vcontainer"),
    "MemoryPack": ("com.cysharp.memorypack",),
}
UNITASK = "com.cysharp.unitask"
# The libraries of the smoke test in the coexistence manifest: each must be an exact version.
LIBRARIES = (UNITASK, "org.nuget.r3", "com.cysharp.r3", "jp.hadashikick.vcontainer",
             "com.cysharp.messagepipe", "com.cysharp.messagepipe.vcontainer",
             "com.cysharp.memorypack")
EXACT_VERSION = re.compile(r"^\d+\.\d+\.\d+$")

ALIAS = re.compile(r"^\s*(?:>\s*)*using\s+(?!static\b)(\w+)\s*=\s*([\w.]+(?:<[^;]*>)?)\s*;")
USING = re.compile(r"^\s*using\s+(?!static\b)([\w.]+)\s*;")


def read(root, path):
    with open(os.path.join(root, path), encoding="utf-8") as f:
        return f.read()


def code_lines(text):
    """The lines of C# source without // comments (a check must not be satisfied by a commented-out line)."""
    return [line.split("//", 1)[0] for line in text.splitlines()]


def documented_aliases(root):
    """{name: target} from the user documentation, and the problems (no alias, or one name with two targets)."""
    found = {}
    problems = []
    paths = sorted({p for pattern in DOC_GLOBS for p in glob.glob(os.path.join(root, pattern), recursive=True)})
    for path in paths:
        with open(path, encoding="utf-8") as f:
            for number, line in enumerate(f, 1):
                match = ALIAS.match(line)
                if not match:
                    continue
                name, target = match.groups()
                where = "{}:{}".format(os.path.relpath(path, root).replace(os.sep, "/"), number)
                found.setdefault(name, {}).setdefault(target, where)
    aliases = {}
    for name, targets in sorted(found.items()):
        if len(targets) > 1:
            problems.append("the documentation gives two targets for the alias {}: {}".format(
                name, ", ".join("{} ({})".format(t, w) for t, w in sorted(targets.items()))))
        aliases[name] = sorted(targets)[0]
    if not aliases:
        problems.append("no `using X = Y;` alias in " + " or ".join(DOC_GLOBS)
                        + ": the R3 aliases of the documentation have moved; update DOC_GLOBS")
    return aliases, problems


def nope_namespaces(root):
    """The namespaces of the public types listed in dotnet/api (a type line has no '(', no ' -> ' and no '=')."""
    namespaces = set()
    for path in glob.glob(os.path.join(root, API_GLOB)):
        with open(path, encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if not line or line.startswith("#") or line.startswith("*REMOVED*"):
                    continue
                if "(" in line or " -> " in line or "=" in line or " " in line.split("<", 1)[0]:
                    continue
                name = line.split("<", 1)[0]
                if "." in name:
                    namespaces.add(name.rsplit(".", 1)[0])
    return namespaces


def smoke_sources(root):
    paths = []
    for pattern in (SMOKE + "/**/*.cs", "dotnet/tests/NOPE.Coexistence.Awaitable/**/*.cs"):
        for path in glob.glob(os.path.join(root, pattern), recursive=True):
            rel = os.path.relpath(path, root).replace(os.sep, "/")
            if "/bin/" in rel or "/obj/" in rel or "/Library/" in rel or "/Temp/" in rel:
                continue
            paths.append(rel)
    return sorted(paths)


def check_aliases(root, aliases):
    problems = []
    for rel in smoke_sources(root):
        for number, line in enumerate(code_lines(read(root, rel)), 1):
            match = ALIAS.match(line)
            if match and aliases.get(match.group(1)) != match.group(2):
                problems.append("{}:{}: alias `using {} = {};` is not one the documentation gives ({})".format(
                    rel, number, match.group(1), match.group(2),
                    ", ".join("{} = {}".format(n, t) for n, t in sorted(aliases.items())) or "none"))
    declared = {m.group(1): m.group(2) for m in map(ALIAS.match, code_lines(read(root, ALL_NAMESPACES))) if m}
    for name, target in sorted(aliases.items()):
        if declared.get(name) != target:
            problems.append("{}: does not declare the documented alias `using {} = {};`".format(ALL_NAMESPACES, name, target))
    return problems


def check_namespaces(root, namespaces):
    problems = []
    if not namespaces:
        return ["no public type found in " + API_GLOB]
    imported = {m.group(1) for m in map(USING.match, code_lines(read(root, ALL_NAMESPACES))) if m}
    for namespace in sorted(namespaces - imported):
        problems.append("{}: does not import NOPE's namespace {}".format(ALL_NAMESPACES, namespace))
    for number, line in enumerate(code_lines(read(root, WITHOUT_NOPE)), 1):
        match = USING.match(line)
        if match and match.group(1) in namespaces:
            problems.append("{}:{}: imports NOPE's namespace {}: the file is the twin without it".format(
                WITHOUT_NOPE, number, match.group(1)))
        if ALIAS.match(line):
            problems.append("{}:{}: declares an alias: the file is the twin without NOPE's namespaces and aliases".format(
                WITHOUT_NOPE, number))
    return problems


def central_versions(root):
    tree = ET.fromstring(read(root, PACKAGES_PROPS))
    return {e.get("Include"): e.get("Version") for e in tree.iter() if e.tag.endswith("PackageVersion")}


def check_versions(root):
    problems = []
    nuget = central_versions(root)
    coexistence = json.loads(read(root, COEXISTENCE_MANIFEST)).get("dependencies", {})
    main = json.loads(read(root, MAIN_MANIFEST)).get("dependencies", {})
    for package in LIBRARIES:
        version = coexistence.get(package)
        if version is None:
            problems.append("{}: no {}".format(COEXISTENCE_MANIFEST, package))
        elif not EXACT_VERSION.match(version):
            problems.append("{}: {} is \"{}\", not an exact version (x.y.z)".format(COEXISTENCE_MANIFEST, package, version))
    for library, packages in sorted(SAME_VERSION.items()):
        if library not in nuget:
            problems.append("{}: no PackageVersion for {}".format(PACKAGES_PROPS, library))
            continue
        for package in packages:
            if package in coexistence and coexistence[package] != nuget[library]:
                problems.append("{} is {} in {} but {} is {} in {}: both vehicles must test one version".format(
                    library, nuget[library], PACKAGES_PROPS, package, coexistence[package], COEXISTENCE_MANIFEST))
    if UNITASK in coexistence and coexistence.get(UNITASK) != main.get(UNITASK):
        problems.append("{} is {} in {} but {} in {}: the smoke test runs the UniTask of NOPE's own tests".format(
            UNITASK, coexistence.get(UNITASK), COEXISTENCE_MANIFEST, main.get(UNITASK), MAIN_MANIFEST))
    return problems


def check_r3_floor(root):
    """The R3 floor in NOPE.R3.asmdef must equal the pinned NuGet version compiled by NOPE.R3.Floor (#88)."""
    problems = []
    try:
        asmdef = json.loads(read(root, R3_ASMDEF))
    except (OSError, ValueError) as e:
        return ["{}: cannot read: {}".format(R3_ASMDEF, e)]
    defines = [d for d in asmdef.get("versionDefines", []) if d.get("name") == "com.cysharp.r3"]
    if len(defines) != 1:
        return ["{}: expected one versionDefines entry for com.cysharp.r3 (found {})".format(R3_ASMDEF, len(defines))]
    floor = defines[0].get("expression", "")
    if not EXACT_VERSION.match(floor):
        return ["{}: com.cysharp.r3 expression is {!r}, not an exact version (x.y.z)".format(R3_ASMDEF, floor)]

    try:
        tree = ET.fromstring(read(root, R3_FLOOR_PROPS))
    except (OSError, ET.ParseError) as e:
        return ["{}: cannot read: {}".format(R3_FLOOR_PROPS, e)]
    props_versions = [
        e.get("Version")
        for e in tree.iter()
        if e.tag.endswith("PackageVersion") and (e.get("Update") == "R3" or e.get("Include") == "R3")
    ]
    if props_versions != [floor]:
        problems.append(
            "{}: R3 floor is {!r}, expected {} to match {}".format(R3_FLOOR_PROPS, props_versions, floor, R3_ASMDEF)
        )

    try:
        lock = json.loads(read(root, R3_FLOOR_LOCK))
    except (OSError, ValueError) as e:
        problems.append("{}: cannot read: {}".format(R3_FLOOR_LOCK, e))
        return problems
    resolved = sorted({
        (entry.get("resolved"), bool(entry.get("contentHash")))
        for deps in lock.get("dependencies", {}).values()
        for name, entry in deps.items()
        if name == "R3"
    })
    if resolved != [(floor, True)]:
        problems.append(
            "{}: resolves R3 as {!r}, expected {} with a contentHash to match {}".format(
                R3_FLOOR_LOCK, resolved, floor, R3_ASMDEF
            )
        )
    return problems


def check_memorypack_floor(root):
    """The MemoryPack floor in NOPE.MemoryPack.asmdef must equal the pinned NuGet version compiled by NOPE.MemoryPack.Floor (#88)."""
    problems = []
    try:
        asmdef = json.loads(read(root, MEMORYPACK_ASMDEF))
    except (OSError, ValueError) as e:
        return ["{}: cannot read: {}".format(MEMORYPACK_ASMDEF, e)]
    defines = [d for d in asmdef.get("versionDefines", []) if d.get("name") == "com.cysharp.memorypack"]
    if len(defines) != 1:
        return ["{}: expected one versionDefines entry for com.cysharp.memorypack (found {})".format(
            MEMORYPACK_ASMDEF, len(defines))]
    floor = defines[0].get("expression", "")
    if not EXACT_VERSION.match(floor):
        return ["{}: com.cysharp.memorypack expression is {!r}, not an exact version (x.y.z)".format(
            MEMORYPACK_ASMDEF, floor)]

    try:
        tree = ET.fromstring(read(root, MEMORYPACK_FLOOR_PROPS))
    except (OSError, ET.ParseError) as e:
        return ["{}: cannot read: {}".format(MEMORYPACK_FLOOR_PROPS, e)]
    props_versions = [
        e.get("Version")
        for e in tree.iter()
        if e.tag.endswith("PackageVersion") and (e.get("Update") == "MemoryPack" or e.get("Include") == "MemoryPack")
    ]
    if props_versions != [floor]:
        problems.append(
            "{}: MemoryPack floor is {!r}, expected {} to match {}".format(
                MEMORYPACK_FLOOR_PROPS, props_versions, floor, MEMORYPACK_ASMDEF
            )
        )

    try:
        lock = json.loads(read(root, MEMORYPACK_FLOOR_LOCK))
    except (OSError, ValueError) as e:
        problems.append("{}: cannot read: {}".format(MEMORYPACK_FLOOR_LOCK, e))
        return problems
    resolved = sorted({
        (entry.get("resolved"), bool(entry.get("contentHash")))
        for deps in lock.get("dependencies", {}).values()
        for name, entry in deps.items()
        if name == "MemoryPack"
    })
    if resolved != [(floor, True)]:
        problems.append(
            "{}: resolves MemoryPack as {!r}, expected {} with a contentHash to match {}".format(
                MEMORYPACK_FLOOR_LOCK, resolved, floor, MEMORYPACK_ASMDEF
            )
        )
    return problems


def check(root):
    aliases, problems = documented_aliases(root)
    problems += check_aliases(root, aliases)
    problems += check_namespaces(root, nope_namespaces(root))
    problems += check_versions(root)
    problems += check_r3_floor(root)
    problems += check_memorypack_floor(root)
    return problems, aliases


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--root", default=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")))
    args = parser.parse_args(argv)
    problems, aliases = check(args.root)
    annotate = os.environ.get("GITHUB_ACTIONS") == "true"
    for problem in problems:
        print(("::error title=Coexistence sources::" if annotate else "error: ") + problem)
    print("coexistence sources: documented aliases {}; {}".format(
        ", ".join("{} = {}".format(n, t) for n, t in sorted(aliases.items())) or "none",
        "OK" if not problems else "FAILED ({} problem(s))".format(len(problems))))
    return 0 if not problems else 1


if __name__ == "__main__":
    sys.exit(main())
