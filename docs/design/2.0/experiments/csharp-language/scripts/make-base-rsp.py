#!/usr/bin/env python3
"""Usage: make-base-rsp.py <unity-version> <project-dir> <out.rsp>
Builds the compiler arguments Unity itself uses for an ordinary asmdef, minus output paths and sources, so that
csc-matrix.py can compile one probe file at a time with exactly Unity's references, defines and options.
  6000.x: from Library/Bee/artifacts/*/Boot.rsp (the Editor compile of Assets/Boot/Boot.asmdef)
  7000.x: from work-u7/csc-args-boot.json, written by u7-csc-args.sh (MSBuild design-time arguments)
References to assemblies of the default packages (Library/Bee/... UGUI, Library/PackageCache/...) are dropped: the
probes do not use them, and they disappear once gen-project.py reduces the manifest.
-unsafe is added because the probe asmdef sets allowUnsafeCode (Unity 7 already passes /unsafe+).
/noconfig (and /nostdlib for Bee) go on the command line, as Bee and MSBuild pass them; csc-matrix.py adds them."""
import glob, json, os, re, sys
ver, proj, out = sys.argv[1:4]
drop_prefixes = ('-out:', '/out:', '-refout:', '/refout:', '/errorlog:', '/additionalfile:', '-additionalfile:',
                 '/additionalfile', '/analyzerconfig:')
lines = []
if ver.startswith('6000'):
    rsp = glob.glob(os.path.join(proj, 'Library/Bee/artifacts/*/Boot.rsp'))[0]
    for l in open(rsp, encoding='utf-8-sig').read().splitlines():
        l = l.strip()
        if not l or l.startswith(drop_prefixes) or l.endswith('.cs"') or l.endswith('.cs'):
            continue
        if re.match(r'^-r:"?Library/', l) or '/Library/PackageCache/' in l:
            continue  # assemblies from the default packages (UGUI, analytics, ...): unused by the probes, gone once the manifest is reduced
        lines.append(l)
    lines.append('-unsafe')
else:
    d = json.load(open(os.path.join(proj, '..', 'csc-args-boot.json'), encoding='utf-8-sig'))
    for a in (i['Identity'] for i in d['Items']['CscCommandLineArgs']):
        if a.startswith(drop_prefixes) or a.endswith('.cs') or a == '/noconfig' or '/Library/PackageCache/' in a:
            continue
        lines.append(a)
open(out, 'w').write('\n'.join(lines) + '\n')
print(out, len(lines), 'args')
