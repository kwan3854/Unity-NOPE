#!/usr/bin/env python3
"""Download the NuGet packages under test, choose the lib/ asset a Unity player can load and resolve dependencies.

Usage: python3 fetch.py            (writes work/nuget, work/libs/<profile>/..., results/tfm.tsv, results/tfm.md)

Profiles
  unity6 : Unity 6000.x, API compatibility ".NET Standard 2.1" (the default; Mono BCL on Mono and IL2CPP).
           Loadable assets: netstandard2.1 > netstandard2.0 > netstandard1.x. net4x/net5+ are NOT loadable.
  unity7 : Unity 7000.0.0a23, .NET 10 profile (CoreCLR BCL on CoreCLR and IL2CPP).
           Loadable assets: net10.0 > ... > net5.0 > netcoreapp3.x > netstandard2.1 > netstandard2.0.
The choice imitates NuGet's nearest-framework rule for those two consumers. Dependencies come from the nuspec
dependency group NuGet would pick for the same consumer; packages whose assemblies the platform already ships
(Unity 6: the netstandard 2.1 facades; Unity 7: the .NET 10 shared framework and Unity's BCL extensions) are skipped,
everything else is downloaded at the lowest version the range allows (NuGet's rule) and deduplicated by assembly name
(highest version wins) into work/libs/<profile>/_deps.
"""
import io, json, os, re, shutil, sys, urllib.request, zipfile
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
WORK = os.path.join(HERE, "work")
NUGET = os.path.join(WORK, "nuget")
LIBS = os.path.join(WORK, "libs")
RESULTS = os.path.join(HERE, "results")
U6 = "/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents"
U7 = "/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents"

# key, package id, version selector
LIBRARIES = [
    ("CFE", "CSharpFunctionalExtensions", "3.7.0"),
    ("LangExt4", "LanguageExt.Core", "latest:4.4."),
    ("LangExt5", "LanguageExt.Core", "latest-pre:5.0.0-beta"),
    ("OneOf", "OneOf", "latest"),
    ("ErrorOr", "ErrorOr", "latest"),
    ("FluentResults", "FluentResults", "latest"),
    ("Ardalis", "Ardalis.Result", "latest"),
    ("DotNext", "DotNext", "latest"),
    ("Optional", "Optional", "latest"),
    # Extra: the last DotNext with a netstandard2.1 asset, i.e. what a Unity 6 user can still install.
    # Only staged for Unity 6 (on Unity 7 both would be called DotNext.dll).
    ("DotNext3", "DotNext", "3.3.1", ("unity6",)),
]

PROFILES = {
    "unity6": ["netstandard2.1", "netstandard2.0", "netstandard1.6", "netstandard1.5", "netstandard1.4",
               "netstandard1.3", "netstandard1.2", "netstandard1.1", "netstandard1.0"],
    "unity7": ["net10.0", "net9.0", "net8.0", "net7.0", "net6.0", "net5.0", "netcoreapp3.1", "netcoreapp3.0",
               "netstandard2.1", "netstandard2.0", "netstandard1.6", "netstandard1.3", "netstandard1.0"],
}

ALIASES = {".netstandard2.0": "netstandard2.0", ".netstandard2.1": "netstandard2.1", "netstandard20": "netstandard2.0"}


def norm_tfm(t):
    t = t.lower()
    if t in ALIASES:
        return ALIASES[t]
    m = re.match(r"^\.?netstandard(\d)\.(\d)$", t)
    if m:
        return "netstandard%s.%s" % m.groups()
    m = re.match(r"^\.?netcoreapp(\d)\.(\d)$", t)
    if m:
        return "netcoreapp%s.%s" % m.groups()
    m = re.match(r"^net(\d+)\.(\d)(-.*)?$", t)
    if m:
        return "net%s.%s" % (m.group(1), m.group(2))
    m = re.match(r"^\.netframework(\d)\.(\d)(\.\d)?$", t)
    if m:
        return "net" + m.group(1) + m.group(2) + (m.group(3) or "").replace(".", "")
    return t


def platform_assemblies():
    u6 = set()
    shim = os.path.join(U6, "NetStandard/compat/2.1.0/shims/netstandard")
    if os.path.isdir(shim):
        u6 = {f[:-4] for f in os.listdir(shim) if f.endswith(".dll")}
    u6 |= {"netstandard", "mscorlib", "System", "System.Core"}
    u7 = set()
    ref = os.path.join(U7, "Resources/Scripting/DotNetSdk/packs/Microsoft.NETCore.App.Ref")
    if os.path.isdir(ref):
        v = sorted(os.listdir(ref))[-1]
        d = os.path.join(ref, v, "ref/net10.0")
        u7 = {f[:-4] for f in os.listdir(d) if f.endswith(".dll")}
    ext = os.path.join(U7, "Resources/Scripting/BCLExtensions/AllAssemblies.net10.0.txt")
    if os.path.isfile(ext):
        u7 |= {l.strip()[:-4] for l in open(ext) if l.strip().endswith(".dll")}
    return {"unity6": u6, "unity7": u7}


ALWAYS_SKIP = {"netstandard.library", "microsoft.netcore.platforms", "microsoft.netcore.targets"}


def versions(pid):
    with urllib.request.urlopen("https://api.nuget.org/v3-flatcontainer/%s/index.json" % pid.lower()) as r:
        return json.load(r)["versions"]


def pick_version(pid, sel):
    if not sel.startswith("latest"):
        return sel
    vs = versions(pid)
    if sel == "latest":
        return [v for v in vs if "-" not in v][-1]
    kind, prefix = sel.split(":", 1)
    if kind == "latest":
        return [v for v in vs if v.startswith(prefix) and "-" not in v][-1]
    cand = [v for v in vs if v.startswith(prefix)]
    def key(v):
        return [int(x) if x.isdigit() else x for x in re.split(r"(\d+)", v)]
    return sorted(cand, key=key)[-1]


def fetch(pid, ver):
    d = os.path.join(NUGET, pid.lower(), ver.lower())
    if not os.path.isdir(d):
        url = "https://api.nuget.org/v3-flatcontainer/%s/%s/%s.%s.nupkg" % (pid.lower(), ver.lower(), pid.lower(), ver.lower())
        print("download", url, file=sys.stderr)
        with urllib.request.urlopen(url) as r:
            data = r.read()
        os.makedirs(d)
        zipfile.ZipFile(io.BytesIO(data)).extractall(d)
    return d


def nuspec(d):
    f = [x for x in os.listdir(d) if x.endswith(".nuspec")][0]
    root = ET.parse(os.path.join(d, f)).getroot()
    ns = {"n": root.tag.split("}")[0].strip("{")}
    groups = {}
    deps = root.find("n:metadata/n:dependencies", ns)
    if deps is not None:
        gs = deps.findall("n:group", ns)
        if not gs:
            groups[""] = [(x.get("id"), x.get("version")) for x in deps.findall("n:dependency", ns)]
        for g in gs:
            tfm = norm_tfm(g.get("targetFramework") or "")
            groups[tfm] = [(x.get("id"), x.get("version")) for x in g.findall("n:dependency", ns)]
    return groups


def lib_tfms(d):
    lib = os.path.join(d, "lib")
    if not os.path.isdir(lib):
        return {}
    out = {}
    for t in os.listdir(lib):
        dlls = [f for f in os.listdir(os.path.join(lib, t)) if f.endswith(".dll")]
        if dlls:
            out[norm_tfm(t)] = (os.path.join(lib, t), dlls)
    return out


def choose(order, available):
    for t in order:
        if t in available:
            return t
    return None


def lower_bound(rng):
    rng = rng.strip()
    if rng[0] in "[(":
        return rng[1:].split(",")[0].strip(" ])") or None
    return rng


def resolve(profile, order, plat, groups, seen, out):
    tfm = choose(order, groups) if groups else None
    deps = groups.get(tfm, groups.get("", [])) if groups else []
    for pid, rng in deps:
        if pid.lower() in ALWAYS_SKIP:
            continue
        ver = lower_bound(rng)
        d = fetch(pid, ver)
        libs = lib_tfms(d)
        t = choose(order, libs)
        dlls = libs[t][1] if t else []
        provided = dlls and all(x[:-4] in plat for x in dlls)
        key = (pid.lower(), ver)
        if key in seen:
            continue
        seen.add(key)
        out.append({"id": pid, "version": ver, "tfm": t, "dlls": dlls, "dir": libs[t][0] if t else None,
                    "provided_by_platform": bool(provided)})
        if not provided:
            resolve(profile, order, plat, nuspec(d), seen, out)


def main():
    plat = platform_assemblies()
    os.makedirs(RESULTS, exist_ok=True)
    rows = []
    manifest = {p: {} for p in PROFILES}
    for p in PROFILES:
        shutil.rmtree(os.path.join(LIBS, p), ignore_errors=True)
        os.makedirs(os.path.join(LIBS, p, "_deps"))
    for lib in LIBRARIES:
        key, pid, sel = lib[:3]
        only = lib[3] if len(lib) > 3 else tuple(PROFILES)
        ver = pick_version(pid, sel)
        d = fetch(pid, ver)
        libs = lib_tfms(d)
        groups = nuspec(d)
        row = {"key": key, "id": pid, "version": ver, "lib_tfms": sorted(libs)}
        for p, order in PROFILES.items():
            t = choose(order, libs) if p in only else None
            entry = {"package": pid, "version": ver, "tfm": t, "dlls": [], "deps": []}
            if t:
                dest = os.path.join(LIBS, p, key)
                os.makedirs(dest)
                for f in libs[t][1]:
                    shutil.copy(os.path.join(libs[t][0], f), dest)
                entry["dlls"] = libs[t][1]
                deps = []
                resolve(p, order, plat[p], groups, set(), deps)
                for dep in deps:
                    entry["deps"].append({k: dep[k] for k in ("id", "version", "tfm", "dlls", "provided_by_platform")})
                    if dep["provided_by_platform"] or not dep["tfm"]:
                        continue
                    for f in dep["dlls"]:
                        target = os.path.join(LIBS, p, "_deps", f)
                        prev = manifest[p].get("_deps", {}).get(f)
                        if prev is None or vkey(dep["version"]) > vkey(prev):
                            shutil.copy(os.path.join(dep["dir"], f), target)
                            manifest[p].setdefault("_deps", {})[f] = dep["version"]
            manifest[p][key] = entry
            row[p] = entry
        rows.append(row)
    with open(os.path.join(LIBS, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=2)
    write_tables(rows)


def vkey(v):
    return [int(x) if x.isdigit() else -1 for x in re.split(r"[.\-]", v)]


def dep_text(entry):
    parts = []
    for d in entry["deps"]:
        s = "%s %s" % (d["id"], d["version"])
        if d["provided_by_platform"]:
            s += " (in platform)"
        elif not d["tfm"]:
            s += " (no loadable asset)"
        parts.append(s)
    return ", ".join(parts) if parts else "none"


def cell(r, p):
    if r[p]["tfm"]:
        return r[p]["tfm"]
    lib = [l for l in LIBRARIES if l[0] == r["key"]][0]
    if len(lib) > 3 and p not in lib[3]:
        return "not staged"
    return "**none loadable**"


def write_tables(rows):
    with open(os.path.join(RESULTS, "tfm.tsv"), "w") as f:
        f.write("key\tpackage\tversion\tlib_tfms\tunity6_asset\tunity6_deps\tunity7_asset\tunity7_deps\n")
        for r in rows:
            f.write("\t".join([r["key"], r["id"], r["version"], " ".join(r["lib_tfms"]),
                               cell(r, "unity6"), dep_text(r["unity6"]),
                               cell(r, "unity7"), dep_text(r["unity7"])]) + "\n")
    with open(os.path.join(RESULTS, "tfm.md"), "w") as f:
        f.write("| Library | Package | lib/ TFMs in the .nupkg | Unity 6 asset (deps) | Unity 7 asset (deps) |\n")
        f.write("|---|---|---|---|---|\n")
        for r in rows:
            f.write("| %s | %s %s | %s | %s (%s) | %s (%s) |\n" % (
                r["key"], r["id"], r["version"], ", ".join(r["lib_tfms"]),
                cell(r, "unity6"), dep_text(r["unity6"]), cell(r, "unity7"), dep_text(r["unity7"])))
    print(open(os.path.join(RESULTS, "tfm.md")).read())


if __name__ == "__main__":
    main()
