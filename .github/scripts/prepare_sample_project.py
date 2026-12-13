#!/usr/bin/env python3
"""Prepares the Unity project that compiles the package's samples (#216, #108, #88, #295).

The jobs of .github/workflows/unity-samples.yml compile every sample of the package (Packages/Unity-NOPE/Samples~)
from its asmdef in the project dotnet/migration/Unity; .NET CI also compiles the CSharpFunctionalExtensions interop
sample in dotnet/migration. Before Unity opens that project, this script sets it up as a user's project would be:

  - Every sample that package.json lists under "samples" is copied to
    Assets/Samples/<package displayName>/<package version>/<sample displayName>/, where the Package Manager imports
    it. Each entry needs a displayName of its own and a path that is a folder of Samples~, and every folder of
    Samples~ needs an entry; Assets/Samples is emptied first.
  - CSharpFunctionalExtensions.dll, the netstandard2.0 asset of the version dotnet/migration pins, goes to
    Assets/Plugins. The version is CfeVersion in dotnet/migration/Directory.Packages.props, and every lock file of
    dotnet/migration must resolve that version with one content hash. The DLL comes from the NuGet packages folder
    (--packages) of a locked restore of a dotnet/migration project (`dotnet restore --locked-mode`, which fails
    with NU1403 when the package does not have the content hash of the lock file); its .nupkg.metadata must carry
    that content hash. (The hash is NuGet's, of the package without its repository signature: not the SHA-512 of
    the file nuget.org serves, so this script does not download the package itself.) When
    dotnet/benchmarks/HeadToHead/catalogue.json pins the same version, the DLL's SHA-256 must equal its
    dll_sha256 of netstandard2.0 (and the content hashes must agree); a catalogue at another version is reported.
  - The project's UniTask and VContainer versions must match the main project (Packages/manifest.json), and its
    MessagePipe version must match the coexistence project (dotnet/tests/NOPE.Coexistence/Unity/Packages/manifest.json).
  - The samples' floors: every version define that a sample's asmdef sets from VContainer or MessagePipe needs a
    minimum version as its expression (an empty one accepts versions the sample does not compile with, #290), one
    per package across the samples, and the asmdefs of the project's checks (Assets/SampleChecks) must name the
    same one, so that SampleAssemblyTests expects what the samples promise.
  - --config picks the packages and defines (CONFIGS below). unitask keeps the project as committed: UniTask,
    VContainer and MessagePipe in its manifest and NOPE_UNITASK in its scripting defines, all checked. The others
    rewrite the manifest (a package they do not name is removed) and set NOPE_UNITASK or NOPE_AWAITABLE as they
    say, on the Standalone target, and check it: plain installs nothing optional (every define-constrained sample
    compiles to nothing), awaitable installs VContainer at its floor without UniTask and defines NOPE_AWAITABLE,
    floors installs MessagePipe at its floor and VContainer below its floor, with UniTask and NOPE_UNITASK.
  - --resolved, after Unity opened the project, checks that Packages/packages-lock.json resolved each optional
    package at the version of the manifest, or not at all, so that a configuration cannot pass on other versions.

Usage: prepare_sample_project.py --config unitask|plain|awaitable|floors --packages NUGET_PACKAGES [--root REPO]
       [--project dotnet/migration/Unity]
       prepare_sample_project.py --resolved [--root REPO] [--project dotnet/migration/Unity]
Exit code 0 when the project is ready, 1 otherwise (each problem printed as a GitHub annotation on CI).
Standard library only.
"""
import argparse
import glob
import hashlib
import json
import os
import re
import shutil
import sys

PACKAGE = "Packages/Unity-NOPE"
SAMPLES = "Samples~"
CFE_SAMPLE = SAMPLES + "/CSharpFunctionalExtensionsInterop"  # the sample that needs CSharpFunctionalExtensions.dll
PROJECT = "dotnet/migration/Unity"
MIGRATION_PROPS = "dotnet/migration/Directory.Packages.props"
MIGRATION_LOCKS = "dotnet/migration/*/packages.lock.json"
CATALOGUE = "dotnet/benchmarks/HeadToHead/catalogue.json"
MAIN_MANIFEST = "Packages/manifest.json"
COEXISTENCE_MANIFEST = "dotnet/tests/NOPE.Coexistence/Unity/Packages/manifest.json"
CFE = "CSharpFunctionalExtensions"
CFE_ASSET = "lib/netstandard2.0/" + CFE + ".dll"
UNITASK = "com.cysharp.unitask"
VCONTAINER = "jp.hadashikick.vcontainer"
MESSAGEPIPE = "com.cysharp.messagepipe"
OPTIONAL_PACKAGES = (UNITASK, VCONTAINER, MESSAGEPIPE)
FLOORED_PACKAGES = (VCONTAINER, MESSAGEPIPE)  # the samples need a minimum version of these (#290)
DEFINE = "NOPE_UNITASK"
AWAITABLE = "NOPE_AWAITABLE"
MANAGED_DEFINES = (DEFINE, AWAITABLE)
VERSION_RE = re.compile(r"^\d+\.\d+(?:\.\d+)?$")

# --config: {package: version} and the Standalone defines. A version is COMMITTED (the project's manifest, which must
# match the reference manifests), FLOOR (the minimum the samples' version defines accept) or a version below that
# floor, checked to be below it. A package a configuration does not name is removed from the manifest.
COMMITTED, FLOOR = "committed", "floor"
CONFIGS = {
    # As committed: every sample compiles and runs.
    "unitask": ({UNITASK: COMMITTED, VCONTAINER: COMMITTED, MESSAGEPIPE: COMMITTED}, (DEFINE,)),
    # Nothing optional: only Basics and the interop sample compile.
    "plain": ({}, ()),
    # The VContainer sample at its floor, its UniTask reference dropped, next to NOPE's Awaitable overloads (#295).
    "awaitable": ({VCONTAINER: FLOOR}, (AWAITABLE,)),
    # The MessagePipe sample at its floor; the VContainer sample below its floor compiles to nothing (#295).
    "floors": ({UNITASK: COMMITTED, MESSAGEPIPE: FLOOR, VCONTAINER: "1.6.0"}, (DEFINE,)),
}
DEFINES_RE = re.compile(r"^  scriptingDefineSymbols:(?: \{\})?\n((?:    [^\s:]+:.*\n)*)", re.M)


class Problem(Exception):
    """The project cannot be prepared; the message says why."""


def read_json(root, rel):
    try:
        with open(os.path.join(root, rel), encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError) as e:
        raise Problem("{}: cannot read: {}".format(rel, e))


def pinned_cfe(root):
    """(version, content hash) of CFE as dotnet/migration pins it."""
    try:
        with open(os.path.join(root, MIGRATION_PROPS), encoding="utf-8") as f:
            m = re.search(r"<CfeVersion>\s*([^<\s]+)\s*</CfeVersion>", f.read())
    except OSError as e:
        raise Problem("{}: cannot read: {}".format(MIGRATION_PROPS, e))
    if not m:
        raise Problem("{}: no <CfeVersion>".format(MIGRATION_PROPS))
    version = m.group(1)
    found = {}
    for path in sorted(glob.glob(os.path.join(root, MIGRATION_LOCKS))):
        rel = os.path.relpath(path, root).replace(os.sep, "/")
        for deps in read_json(root, rel).get("dependencies", {}).values():
            entry = deps.get(CFE)
            if entry:
                found.setdefault((entry.get("resolved"), entry.get("contentHash")), []).append(rel)
    if not found:
        raise Problem("no lock file matching {} resolves {}".format(MIGRATION_LOCKS, CFE))
    if len(found) > 1:
        raise Problem("the lock files of dotnet/migration disagree on {}: {}".format(CFE, "; ".join(
            "{} {} in {}".format(v, h, ", ".join(sorted(set(files)))) for (v, h), files in sorted(found.items()))))
    (resolved, content_hash), = found
    if resolved != version or not content_hash:
        raise Problem("{} pins {} {}, but the lock files resolve {} (restore with force-evaluate, as the file says)".format(
            MIGRATION_PROPS, CFE, version, resolved))
    return version, content_hash


def cfe_dll(root, packages, notes):
    """The bytes of the pinned netstandard2.0 DLL, from the NuGet packages folder of a locked restore."""
    version, content_hash = pinned_cfe(root)
    folder = os.path.join(packages, CFE.lower(), version.lower())
    try:
        with open(os.path.join(folder, ".nupkg.metadata"), encoding="utf-8") as f:
            restored = json.load(f).get("contentHash")
        with open(os.path.join(folder, CFE_ASSET), "rb") as f:
            dll = f.read()
    except (OSError, ValueError) as e:
        raise Problem("{} {} is not restored in {} (run `dotnet restore --locked-mode` of a dotnet/migration project "
                      "with NUGET_PACKAGES set to it): {}".format(CFE, version, packages, e))
    if restored != content_hash:
        raise Problem("{} {} in {} has the content hash {}, not {} as the lock files of dotnet/migration pin".format(
            CFE, version, packages, restored, content_hash))
    sha256 = hashlib.sha256(dll).hexdigest()
    cfe = read_json(root, CATALOGUE).get("cfe", {})
    if cfe.get("version") != version:
        notes.append("{} pins {} {}, not {}: no SHA-256 to compare the DLL with (it is {})".format(
            CATALOGUE, CFE, cfe.get("version"), version, sha256))
    else:
        pinned = cfe.get("dll_sha256", {}).get("netstandard2.0")
        if pinned != sha256:
            raise Problem("{} {} {} has the SHA-256 {}, but {} pins {}".format(CFE, version, CFE_ASSET, sha256, CATALOGUE, pinned))
        if cfe.get("content_hash") not in (None, content_hash):
            raise Problem("{} pins the content hash {} for {} {}, the lock files {}".format(
                CATALOGUE, cfe.get("content_hash"), CFE, version, content_hash))
        notes.append("{} {}: content hash as the lock files pin, {} SHA-256 {} as {} pins".format(
            CFE, version, CFE_ASSET, sha256, CATALOGUE))
    return version, dll


def sample_destinations(root, project):
    """[(path of the sample in the package, folder the Package Manager imports it to)], in package.json's order."""
    package = read_json(root, PACKAGE + "/package.json")
    samples = package.get("samples")
    if not isinstance(samples, list) or not samples:
        raise Problem("{}/package.json lists no samples".format(PACKAGE))
    base = os.path.join(root, PACKAGE, SAMPLES)
    folders = sorted(d for d in os.listdir(base) if os.path.isdir(os.path.join(base, d))) if os.path.isdir(base) else []
    paths = [s.get("path") if isinstance(s, dict) else None for s in samples]
    names = [s.get("displayName") if isinstance(s, dict) else None for s in samples]
    for path in paths:
        folder = path[len(SAMPLES) + 1:] if isinstance(path, str) and path.startswith(SAMPLES + "/") else None
        if folder not in folders:
            raise Problem("{}/package.json: the sample path {} is not a folder of {}/{}".format(
                PACKAGE, json.dumps(path), PACKAGE, SAMPLES))
    unlisted = [d for d in folders if SAMPLES + "/" + d not in paths]
    if unlisted:
        raise Problem("{}/package.json lists no sample for {} (a folder of {} that no one can import)".format(
            PACKAGE, ", ".join(SAMPLES + "/" + d for d in unlisted), SAMPLES))
    result = []
    for path, name in zip(paths, names):
        parts = (package.get("displayName"), package.get("version"), name)
        if not all(isinstance(p, str) and p for p in parts) or any("/" in p or p.startswith(".") for p in parts):
            raise Problem("{}/package.json: displayName, version and the sample's displayName make no folder: {}".format(
                PACKAGE, parts))
        result.append((path, os.path.join(project, "Assets", "Samples", *parts)))
    if len(set(paths)) != len(paths) or len(set(names)) != len(names):
        raise Problem("{}/package.json: two samples share a path or a displayName".format(PACKAGE))
    return result


def version_key(version):
    return tuple(int(part) for part in version.split("."))


def asmdef_floors(root, pattern):
    """{package: {expression: [asmdef]}} of the version defines on FLOORED_PACKAGES in the asmdefs under pattern."""
    found = {}
    for path in sorted(glob.glob(os.path.join(root, pattern), recursive=True)):
        rel = os.path.relpath(path, root).replace(os.sep, "/")
        for entry in read_json(root, rel).get("versionDefines", []):
            if entry.get("name") in FLOORED_PACKAGES:
                found.setdefault(entry["name"], {}).setdefault(entry.get("expression", ""), []).append(rel)
    return found


def sample_floors(root, project_rel):
    """{package: minimum version} that the samples' version defines accept, checked against the project's checks."""
    floors = {}
    for package, expressions in asmdef_floors(root, os.path.join(PACKAGE, SAMPLES, "*", "*.asmdef")).items():
        bad = [e for e in expressions if not VERSION_RE.match(e)]
        if bad:
            raise Problem("{} in {}: a sample's version define on {} needs a minimum version as its expression (an empty "
                          "one accepts versions the sample does not compile with)".format(
                              json.dumps(bad[0]), ", ".join(expressions[bad[0]]), package))
        if len(expressions) > 1:
            raise Problem("the samples disagree on the minimum {}: {}".format(package, "; ".join(
                "{} in {}".format(e, ", ".join(files)) for e, files in sorted(expressions.items()))))
        floors[package] = next(iter(expressions))
    checks = asmdef_floors(root, os.path.join(project_rel, "Assets", "SampleChecks", "**", "*.asmdef"))
    for package, expressions in sorted(checks.items()):
        for expression, files in sorted(expressions.items()):
            if expression != floors.get(package):
                raise Problem("{} sets its define from {} {}, the samples from {}: SampleAssemblyTests would expect "
                              "another floor".format(", ".join(files), package, json.dumps(expression),
                                                     json.dumps(floors.get(package))))
    return floors


def config_versions(config, committed, floors):
    """{package: version} that the configuration installs, from the committed manifest and the samples' floors."""
    versions = {}
    for pkg, wanted in CONFIGS[config][0].items():
        if wanted == COMMITTED:
            versions[pkg] = committed[pkg]
        elif pkg not in floors:
            raise Problem("--config {} sets {} by its floor, but no sample has a version define on it".format(config, pkg))
        elif wanted == FLOOR:
            versions[pkg] = floors[pkg]
        elif version_key(wanted) < version_key(floors[pkg]):
            versions[pkg] = wanted
        else:
            raise Problem("--config {} installs {} {} to be below the samples' floor, which is {}".format(
                config, pkg, wanted, floors[pkg]))
    return versions


def scripting_defines(text):
    """(match of the scriptingDefineSymbols block, {build target: [defines]}) of ProjectSettings.asset."""
    m = DEFINES_RE.search(text)
    if not m:
        raise Problem("ProjectSettings.asset: no scriptingDefineSymbols block")
    lines = [re.match(r"    ([^\s:]+):(.*)$", line).groups() for line in m.group(1).splitlines()]
    return m, {target: [d.strip() for d in value.split(";") if d.strip()] for target, value in lines}


def set_defines(text, config):
    """ProjectSettings.asset as committed (unitask, NOPE_UNITASK checked), or with NOPE_UNITASK and NOPE_AWAITABLE
    removed from every build target and the configuration's own added to Standalone (checked)."""
    m, defines = scripting_defines(text)
    if config == "unitask":
        if DEFINE not in defines.get("Standalone", []):
            raise Problem("ProjectSettings.asset: the Standalone scripting defines lack {} ({})".format(DEFINE, defines))
        return text
    wanted = list(CONFIGS[config][1])
    kept = [(target, [d for d in ds if d not in MANAGED_DEFINES] + (wanted if target == "Standalone" else []))
            for target, ds in defines.items()]
    if wanted and "Standalone" not in defines:
        kept.append(("Standalone", wanted))
    block = "".join("    {}: {}\n".format(target, ";".join(ds)) for target, ds in kept if ds)
    head = "  scriptingDefineSymbols:\n" if block else "  scriptingDefineSymbols: {}\n"
    text = text[:m.start()] + head + block + text[m.end():]
    found = {target: [d for d in ds if d in MANAGED_DEFINES] for target, ds in scripting_defines(text)[1].items()}
    if found.get("Standalone", []) != wanted or any(ds for target, ds in found.items() if target != "Standalone"):
        raise Problem("ProjectSettings.asset: the defines are {}, not {} on Standalone only".format(found, wanted))
    return text


def prepare(root, project_rel, config, packages):
    """Prepares the project; returns notes on what was done. Raises Problem."""
    notes = []
    project = os.path.join(root, project_rel)
    manifest_path = os.path.join(project, "Packages", "manifest.json")
    settings_path = os.path.join(project, "ProjectSettings", "ProjectSettings.asset")
    manifest = read_json(root, os.path.join(project_rel, "Packages", "manifest.json"))
    main_deps = read_json(root, MAIN_MANIFEST).get("dependencies", {})
    coexistence_deps = read_json(root, COEXISTENCE_MANIFEST).get("dependencies", {})
    project_deps = manifest.get("dependencies", {})
    expected_versions = (
        (UNITASK, main_deps.get(UNITASK), MAIN_MANIFEST),
        (VCONTAINER, main_deps.get(VCONTAINER), MAIN_MANIFEST),
        (MESSAGEPIPE, coexistence_deps.get(MESSAGEPIPE), COEXISTENCE_MANIFEST),
    )
    for pkg, expected, source_manifest in expected_versions:
        actual = project_deps.get(pkg)
        if not expected or actual != expected:
            raise Problem("{}/Packages/manifest.json has {} {}, {} has {}".format(
                project_rel, pkg, actual, source_manifest, expected))
    versions = config_versions(config, project_deps, sample_floors(root, project_rel))
    with open(settings_path, encoding="utf-8") as f:
        settings = f.read()
    new_settings = set_defines(settings, config)

    version, dll = cfe_dll(root, packages, notes)
    plugins = os.path.join(project, "Assets", "Plugins")
    os.makedirs(plugins, exist_ok=True)
    with open(os.path.join(plugins, CFE + ".dll"), "wb") as f:
        f.write(dll)
    notes.append("{} {} ({} bytes) -> {}/Assets/Plugins".format(CFE_ASSET, version, len(dll), project_rel))

    destinations = sample_destinations(root, project)
    if CFE_SAMPLE not in (path for path, _ in destinations):
        raise Problem("{}/package.json lists no sample {}, the one this project needs {} for".format(PACKAGE, CFE_SAMPLE, CFE))
    shutil.rmtree(os.path.join(project, "Assets", "Samples"), ignore_errors=True)
    for path, destination in destinations:
        shutil.copytree(os.path.join(root, PACKAGE, path), destination)
        notes.append("{}/{} -> {}".format(PACKAGE, path, os.path.relpath(destination, root).replace(os.sep, "/")))

    installed = ", ".join("{} {}".format(pkg, versions[pkg]) for pkg in OPTIONAL_PACKAGES if pkg in versions) or "nothing optional"
    defined = " and ".join(CONFIGS[config][1]) or "no NOPE define"
    if config == "unitask":
        notes.append("unitask: {}, {} as committed".format(installed, defined))
        return notes
    for pkg in OPTIONAL_PACKAGES:
        if pkg in versions:
            manifest["dependencies"][pkg] = versions[pkg]
        else:
            del manifest["dependencies"][pkg]
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
        f.write("\n")
    with open(settings_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(new_settings)
    notes.append("{}: {}, {} (Standalone)".format(config, installed, defined))
    return notes


def check_resolved(root, project_rel):
    """After Unity opened the project: each optional package resolved at the manifest's version, or absent from both."""
    manifest = read_json(root, os.path.join(project_rel, "Packages", "manifest.json")).get("dependencies", {})
    lock = read_json(root, os.path.join(project_rel, "Packages", "packages-lock.json")).get("dependencies", {})
    notes, problems = [], []
    for pkg in OPTIONAL_PACKAGES:
        wanted, resolved = manifest.get(pkg), (lock.get(pkg) or {}).get("version")
        if wanted != resolved:
            problems.append("{} {} in the manifest, {} in packages-lock.json".format(pkg, wanted, resolved))
        notes.append("{}: {}".format(pkg, resolved or "not installed"))
    if problems:
        raise Problem("Unity did not resolve the configuration's packages: " + "; ".join(problems))
    return notes


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--root", default=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")))
    parser.add_argument("--project", default=PROJECT)
    parser.add_argument("--config", choices=tuple(CONFIGS))
    parser.add_argument("--packages", help="the NuGet packages folder of a locked restore (NUGET_PACKAGES)")
    parser.add_argument("--resolved", action="store_true", help="check the packages Unity resolved, after its run")
    args = parser.parse_args(argv)
    if not args.resolved and not (args.config and args.packages):
        parser.error("--config and --packages are required (or --resolved)")
    annotate = os.environ.get("GITHUB_ACTIONS") == "true"
    try:
        if args.resolved:
            notes = check_resolved(args.root, args.project)
        else:
            notes = prepare(args.root, args.project, args.config, args.packages)
    except Problem as e:
        print(("::error title=Sample project::" if annotate else "error: ") + str(e))
        return 1
    for note in notes:
        print(note)
    print("sample project: packages resolved as configured" if args.resolved
          else "sample project ({}): ready".format(args.config))
    return 0


if __name__ == "__main__":
    sys.exit(main())
