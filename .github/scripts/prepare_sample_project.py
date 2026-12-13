#!/usr/bin/env python3
"""Prepares the Unity project that compiles the CSharpFunctionalExtensions interop sample (#216).

The sample (Packages/Unity-NOPE/Samples~/CSharpFunctionalExtensionsInterop) is compiled by .NET CI in
dotnet/migration, which proves the C#; the Unity job of .github/workflows/unity-samples.yml proves its asmdef in
the project dotnet/migration/Unity. Before Unity opens that project, this script sets it up as a user's project
would be:

  - The sample is copied to Assets/Samples/<package displayName>/<package version>/<sample displayName>/, where the
    Package Manager imports it (the "samples" entry of package.json whose path is the sample's folder).
  - CSharpFunctionalExtensions.dll, the netstandard2.0 asset of the version dotnet/migration pins, goes to
    Assets/Plugins. The version is CfeVersion in dotnet/migration/Directory.Packages.props, and every lock file of
    dotnet/migration must resolve that version with one content hash. The DLL comes from the NuGet packages folder
    (--packages) of a locked restore of a dotnet/migration project (`dotnet restore --locked-mode`, which fails
    with NU1403 when the package does not have the content hash of the lock file); its .nupkg.metadata must carry
    that content hash. (The hash is NuGet's, of the package without its repository signature: not the SHA-512 of
    the file nuget.org serves, so this script does not download the package itself.) When
    dotnet/benchmarks/HeadToHead/catalogue.json pins the same version, the DLL's SHA-256 must equal its
    dll_sha256 of netstandard2.0 (and the content hashes must agree); a catalogue at another version is reported.
  - The project's UniTask must be the version of the main project (Packages/manifest.json).
  - --config unitask keeps the project as committed: UniTask in its manifest and NOPE_UNITASK in its scripting
    defines, both checked. --config plain removes both and checks that they are gone.

Usage: prepare_sample_project.py --config unitask|plain --packages NUGET_PACKAGES [--root REPO]
       [--project dotnet/migration/Unity]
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
SAMPLE_PATH = "Samples~/CSharpFunctionalExtensionsInterop"
PROJECT = "dotnet/migration/Unity"
MIGRATION_PROPS = "dotnet/migration/Directory.Packages.props"
MIGRATION_LOCKS = "dotnet/migration/*/packages.lock.json"
CATALOGUE = "dotnet/benchmarks/HeadToHead/catalogue.json"
MAIN_MANIFEST = "Packages/manifest.json"
CFE = "CSharpFunctionalExtensions"
CFE_ASSET = "lib/netstandard2.0/" + CFE + ".dll"
UNITASK = "com.cysharp.unitask"
DEFINE = "NOPE_UNITASK"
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


def sample_destination(root, project):
    package = read_json(root, PACKAGE + "/package.json")
    samples = [s for s in package.get("samples", []) if s.get("path") == SAMPLE_PATH]
    if len(samples) != 1 or not samples[0].get("displayName"):
        raise Problem("{}/package.json: one samples entry with the path {} and a displayName expected".format(PACKAGE, SAMPLE_PATH))
    parts = (package.get("displayName"), package.get("version"), samples[0]["displayName"])
    if not all(parts) or any("/" in p or p.startswith(".") for p in parts):
        raise Problem("{}/package.json: displayName, version and the sample's displayName make no folder: {}".format(PACKAGE, parts))
    return os.path.join(project, "Assets", "Samples", *parts)


def scripting_defines(text):
    """(match of the scriptingDefineSymbols block, {build target: [defines]}) of ProjectSettings.asset."""
    m = DEFINES_RE.search(text)
    if not m:
        raise Problem("ProjectSettings.asset: no scriptingDefineSymbols block")
    lines = [re.match(r"    ([^\s:]+):(.*)$", line).groups() for line in m.group(1).splitlines()]
    return m, {target: [d.strip() for d in value.split(";") if d.strip()] for target, value in lines}


def set_defines(text, config):
    """ProjectSettings.asset with NOPE_UNITASK kept (unitask, checked) or removed (plain, checked)."""
    m, defines = scripting_defines(text)
    if config == "unitask":
        if DEFINE not in defines.get("Standalone", []):
            raise Problem("ProjectSettings.asset: the Standalone scripting defines lack {} ({})".format(DEFINE, defines))
        return text
    kept = [(target, [d for d in ds if d != DEFINE]) for target, ds in defines.items()]
    block = "".join("    {}: {}\n".format(target, ";".join(ds)) for target, ds in kept if ds)
    head = "  scriptingDefineSymbols:\n" if block else "  scriptingDefineSymbols: {}\n"
    text = text[:m.start()] + head + block + text[m.end():]
    if any(DEFINE in ds for ds in scripting_defines(text)[1].values()):
        raise Problem("ProjectSettings.asset: {} is still defined".format(DEFINE))
    return text


def prepare(root, project_rel, config, packages):
    """Prepares the project; returns notes on what was done. Raises Problem."""
    notes = []
    project = os.path.join(root, project_rel)
    manifest_path = os.path.join(project, "Packages", "manifest.json")
    settings_path = os.path.join(project, "ProjectSettings", "ProjectSettings.asset")
    manifest = read_json(root, os.path.join(project_rel, "Packages", "manifest.json"))
    main_unitask = read_json(root, MAIN_MANIFEST).get("dependencies", {}).get(UNITASK)
    unitask = manifest.get("dependencies", {}).get(UNITASK)
    if unitask != main_unitask:
        raise Problem("{}/Packages/manifest.json has {} {}, the main project ({}) {}".format(
            project_rel, UNITASK, unitask, MAIN_MANIFEST, main_unitask))
    with open(settings_path, encoding="utf-8") as f:
        settings = f.read()
    new_settings = set_defines(settings, config)

    version, dll = cfe_dll(root, packages, notes)
    plugins = os.path.join(project, "Assets", "Plugins")
    os.makedirs(plugins, exist_ok=True)
    with open(os.path.join(plugins, CFE + ".dll"), "wb") as f:
        f.write(dll)
    notes.append("{} {} ({} bytes) -> {}/Assets/Plugins".format(CFE_ASSET, version, len(dll), project_rel))

    destination = sample_destination(root, project)
    if os.path.exists(destination):
        shutil.rmtree(destination)
    shutil.copytree(os.path.join(root, PACKAGE, SAMPLE_PATH), destination)
    notes.append("{}/{} -> {}".format(PACKAGE, SAMPLE_PATH, os.path.relpath(destination, root).replace(os.sep, "/")))

    if config == "plain":
        del manifest["dependencies"][UNITASK]
        with open(manifest_path, "w", encoding="utf-8") as f:
            json.dump(manifest, f, indent=2)
            f.write("\n")
        with open(settings_path, "w", encoding="utf-8", newline="\n") as f:
            f.write(new_settings)
        notes.append("plain: {} removed from the manifest, {} from the scripting defines".format(UNITASK, DEFINE))
    else:
        notes.append("unitask: {} {} and {} as committed".format(UNITASK, unitask, DEFINE))
    return notes


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--root", default=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")))
    parser.add_argument("--project", default=PROJECT)
    parser.add_argument("--config", required=True, choices=("unitask", "plain"))
    parser.add_argument("--packages", required=True, help="the NuGet packages folder of a locked restore (NUGET_PACKAGES)")
    args = parser.parse_args(argv)
    annotate = os.environ.get("GITHUB_ACTIONS") == "true"
    try:
        notes = prepare(args.root, args.project, args.config, args.packages)
    except Problem as e:
        print(("::error title=Sample project::" if annotate else "error: ") + str(e))
        return 1
    for note in notes:
        print(note)
    print("sample project ({}): ready".format(args.config))
    return 0


if __name__ == "__main__":
    sys.exit(main())
