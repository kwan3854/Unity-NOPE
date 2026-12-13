#!/usr/bin/env python3
"""Stages MemoryPack NuGet binaries into the Unity coexistence project (#88).

In Unity, MemoryPack ships in two parts: the UPM package `com.cysharp.memorypack` (the Unity layer, pinned in
dotnet/tests/NOPE.Coexistence/Unity/Packages/manifest.json) and the NuGet binaries `MemoryPack.Core.dll`,
`MemoryPack.Generator.dll` (Roslyn source generator), and `System.Collections.Immutable.dll` (installed via
NuGetForUnity in user projects; `System.Runtime.CompilerServices.Unsafe.dll` is already provided by `org.nuget.r3`).

Before Unity opens the coexistence project, this script verifies the pinned version and content hashes against
dotnet/Directory.Packages.props and dotnet/src/NOPE.MemoryPack.Plain/packages.lock.json, and copies the three
DLLs from a locked NuGet restore (--packages) into Assets/Plugins/MemoryPack/ with deterministic .meta files
(including the `RoslynAnalyzer` label on MemoryPack.Generator.dll).

Usage: prepare_memorypack_unity.py --packages NUGET_PACKAGES [--root REPO]
       [--project dotnet/tests/NOPE.Coexistence/Unity]
       prepare_memorypack_unity.py --clean [--root REPO] [--project ...]
Standard library only.
"""
import argparse
import json
import os
import shutil
import sys
import xml.etree.ElementTree as ET

PROJECT = "dotnet/tests/NOPE.Coexistence/Unity"
PACKAGES_PROPS = "dotnet/Directory.Packages.props"
LOCK_FILE = "dotnet/src/NOPE.MemoryPack.Plain/packages.lock.json"
MANIFEST_REL = "Packages/manifest.json"
MEMORYPACK_UPM = "com.cysharp.memorypack"
TFM = ".NETStandard,Version=v2.1"

# (NuGet package id, relative path inside package folder, output filename, is_analyzer, guid)
ASSETS = (
    ("MemoryPack.Core", "lib/netstandard2.1/MemoryPack.Core.dll", "MemoryPack.Core.dll", False,
     "c1b7f23a98d44f0ca2f35b4c1d9e0a11"),
    ("System.Collections.Immutable", "lib/netstandard2.0/System.Collections.Immutable.dll",
     "System.Collections.Immutable.dll", False, "d4e8a31b76c24e1db3a46c5d2e8f1b22"),
    ("MemoryPack.Generator", "analyzers/dotnet/cs/MemoryPack.Generator.dll", "MemoryPack.Generator.dll", True,
     "e7f9b42c65b14d2ec4b57d6e3f7a2c33"),
)

PLUGINS_META_GUID = "a2c5d81e43a94b0fa1d23e4f5a6b7c88"
MEMORYPACK_DIR_META_GUID = "b3d6e92f54b04c1eb2e34f5a6b7c8d99"

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

RUNTIME_DLL_META = """fileFormatVersion: 2
guid: {guid}
PluginImporter:
  externalObjects: {{}}
  serializedVersion: 2
  iconMap: {{}}
  executionOrder: {{}}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 0
  platformData:
  - first:
      Any: 
    second:
      enabled: 1
      settings: {{}}
  - first:
      Editor: Editor
    second:
      enabled: 0
      settings:
        DefaultValueInitialized: true
  - first:
      Standalone: Linux64
    second:
      enabled: 0
      settings: {{}}
  - first:
      Standalone: OSXUniversal
    second:
      enabled: 0
      settings: {{}}
  - first:
      Standalone: Win
    second:
      enabled: 0
      settings: {{}}
  - first:
      Standalone: Win64
    second:
      enabled: 0
      settings: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

ANALYZER_DLL_META = """fileFormatVersion: 2
guid: {guid}
labels:
- RoslynAnalyzer
PluginImporter:
  externalObjects: {{}}
  serializedVersion: 2
  iconMap: {{}}
  executionOrder: {{}}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 0
  platformData:
  - first:
      : Any
    second:
      enabled: 0
      settings:
        Exclude Editor: 1
        Exclude Linux64: 1
        Exclude OSXUniversal: 1
        Exclude Win: 1
        Exclude Win64: 1
  - first:
      Any: 
    second:
      enabled: 0
      settings: {{}}
  - first:
      Editor: Editor
    second:
      enabled: 0
      settings:
        DefaultValueInitialized: true
  - first:
      Standalone: Linux64
    second:
      enabled: 0
      settings:
        CPU: None
  - first:
      Standalone: OSXUniversal
    second:
      enabled: 0
      settings:
        CPU: None
  - first:
      Standalone: Win
    second:
      enabled: 0
      settings:
        CPU: None
  - first:
      Standalone: Win64
    second:
      enabled: 0
      settings:
        CPU: None
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


class Problem(Exception):
    """The Unity project cannot be prepared; the message explains why."""


def read_json(root, rel):
    try:
        with open(os.path.join(root, rel), encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError) as e:
        raise Problem("{}: cannot read: {}".format(rel, e))


def pinned_memorypack_version(root):
    try:
        tree = ET.parse(os.path.join(root, PACKAGES_PROPS))
    except (OSError, ET.ParseError) as e:
        raise Problem("{}: cannot read: {}".format(PACKAGES_PROPS, e))
    for elem in tree.iter():
        if elem.tag.endswith("PackageVersion") and elem.get("Include") == "MemoryPack":
            ver = elem.get("Version")
            if ver:
                return ver
    raise Problem("{}: no PackageVersion for MemoryPack".format(PACKAGES_PROPS))


def locked_packages(root):
    """Returns {package_id: (version, content_hash)} from LOCK_FILE's netstandard2.1 graph."""
    version = pinned_memorypack_version(root)
    data = read_json(root, LOCK_FILE)
    deps = data.get("dependencies", {}).get(TFM)
    if not isinstance(deps, dict):
        raise Problem("{}: missing target framework '{}'".format(LOCK_FILE, TFM))
    mp = deps.get("MemoryPack")
    if not mp or mp.get("resolved") != version:
        raise Problem("{} pins MemoryPack {}, but {} resolves {}".format(
            PACKAGES_PROPS, version, LOCK_FILE, mp.get("resolved") if mp else None))
    result = {}
    for pkg_id, _, _, _, _ in ASSETS:
        entry = deps.get(pkg_id)
        if not entry or not entry.get("resolved") or not entry.get("contentHash"):
            raise Problem("{}: missing resolved version or contentHash for {}".format(LOCK_FILE, pkg_id))
        result[pkg_id] = (entry["resolved"], entry["contentHash"])
    return version, result


def read_verified_asset(packages_dir, pkg_id, version, content_hash, rel_asset):
    folder = os.path.join(packages_dir, pkg_id.lower(), version.lower())
    meta_path = os.path.join(folder, ".nupkg.metadata")
    asset_path = os.path.join(folder, *rel_asset.split("/"))
    try:
        with open(meta_path, encoding="utf-8") as f:
            restored = json.load(f).get("contentHash")
        with open(asset_path, "rb") as f:
            data = f.read()
    except (OSError, ValueError) as e:
        raise Problem("{} {} is not restored in {} (run `dotnet restore dotnet/src/NOPE.MemoryPack.Plain/"
                      "NOPE.MemoryPack.Plain.csproj --locked-mode` with NUGET_PACKAGES set): {}".format(
                          pkg_id, version, packages_dir, e))
    if restored != content_hash:
        raise Problem("{} {} in {} has contentHash {}, expected {} (from {})".format(
            pkg_id, version, packages_dir, restored, content_hash, LOCK_FILE))
    return data


def clean(root, project_rel):
    plugins = os.path.join(root, project_rel, "Assets", "Plugins")
    mp_dir = os.path.join(plugins, "MemoryPack")
    for path in (mp_dir, mp_dir + ".meta"):
        if os.path.isdir(path):
            shutil.rmtree(path)
        elif os.path.exists(path):
            os.remove(path)
    if os.path.isdir(plugins) and not os.listdir(plugins):
        os.rmdir(plugins)
        plugins_meta = plugins + ".meta"
        if os.path.exists(plugins_meta):
            os.remove(plugins_meta)


def prepare(root, project_rel, packages_dir):
    notes = []
    mp_version, pkgs = locked_packages(root)
    manifest = read_json(root, os.path.join(project_rel, MANIFEST_REL))
    upm_ver = manifest.get("dependencies", {}).get(MEMORYPACK_UPM)
    if upm_ver != mp_version:
        raise Problem("{}/{}: {} is {}, expected {} (from {})".format(
            project_rel, MANIFEST_REL, MEMORYPACK_UPM, upm_ver, mp_version, PACKAGES_PROPS))

    clean(root, project_rel)
    plugins = os.path.join(root, project_rel, "Assets", "Plugins")
    mp_dir = os.path.join(plugins, "MemoryPack")
    os.makedirs(mp_dir, exist_ok=True)

    plugins_meta = plugins + ".meta"
    if not os.path.exists(plugins_meta):
        with open(plugins_meta, "w", encoding="utf-8", newline="\n") as f:
            f.write(FOLDER_META.format(guid=PLUGINS_META_GUID))
    with open(mp_dir + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(FOLDER_META.format(guid=MEMORYPACK_DIR_META_GUID))

    for pkg_id, rel_asset, out_name, is_analyzer, guid in ASSETS:
        version, content_hash = pkgs[pkg_id]
        blob = read_verified_asset(packages_dir, pkg_id, version, content_hash, rel_asset)
        out_path = os.path.join(mp_dir, out_name)
        with open(out_path, "wb") as f:
            f.write(blob)
        template = ANALYZER_DLL_META if is_analyzer else RUNTIME_DLL_META
        with open(out_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
            f.write(template.format(guid=guid))
        notes.append("{} {} ({} bytes, {}) -> {}/Assets/Plugins/MemoryPack/{}".format(
            pkg_id, version, len(blob), "RoslynAnalyzer" if is_analyzer else "Plugin", project_rel, out_name))
    return notes


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--root", default=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")))
    parser.add_argument("--project", default=PROJECT)
    parser.add_argument("--packages", help="NuGet packages folder of a locked restore (NUGET_PACKAGES)")
    parser.add_argument("--clean", action="store_true", help="Remove staged Assets/Plugins/MemoryPack files")
    args = parser.parse_args(argv)
    annotate = os.environ.get("GITHUB_ACTIONS") == "true"
    try:
        if args.clean:
            clean(args.root, args.project)
            print("memorypack unity plugins: cleaned")
            return 0
        if not args.packages:
            raise Problem("--packages is required unless --clean is passed")
        notes = prepare(args.root, args.project, args.packages)
    except Problem as e:
        print(("::error title=MemoryPack Unity setup::" if annotate else "error: ") + str(e))
        return 1
    for note in notes:
        print(note)
    print("memorypack unity plugins: ready")
    return 0


if __name__ == "__main__":
    sys.exit(main())
