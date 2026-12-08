#!/usr/bin/env python3
"""Usage: csc-matrix.py <unity-version> <base.rsp> <out.tsv> <logdir>
Compiles every features/*.cs (one file at a time, together with features/_Polyfills.cs) with the C# compiler that the
given Unity version bundles and the base arguments Unity itself uses (make-base-rsp.py). Variants:
  default : Unity's own -langversion
  raised  : -langversion:preview (the highest value the bundled compiler accepts)
  nopoly  : raised, without _Polyfills.cs (shows which features need a polyfill type)
  feature : raised + InterceptorsNamespaces=LangProbe.Intercept (interceptor probes only)
The working directory is features/, and file names are passed relative to it, as Unity 7's MSBuild does."""
import concurrent.futures as cf, os, re, subprocess, sys
ver, base_rsp, out_tsv, logdir = sys.argv[1:5]
HERE = os.path.dirname(os.path.abspath(__file__)); FEAT = os.path.join(HERE, '..', 'features')
APP = f'/Applications/Unity/Hub/Editor/{ver}/Unity.app/Contents'
if ver.startswith('6000.0'):
    DOTNET, CSC = f'{APP}/NetCoreRuntime/dotnet', f'{APP}/DotNetSdkRoslyn/csc.dll'
elif ver.startswith('6000'):
    DOTNET, CSC = f'{APP}/Resources/Scripting/NetCoreRuntime/dotnet', f'{APP}/Resources/Scripting/DotNetSdkRoslyn/csc.dll'
else:
    DOTNET = f'{APP}/Resources/Scripting/DotNetSdk/dotnet'
    CSC = f'{APP}/Resources/Scripting/DotNetSdk/sdk/10.0.303/Roslyn/bincore/csc.dll'
logdir = os.path.abspath(logdir); os.makedirs(logdir, exist_ok=True)
base_rsp = os.path.abspath(base_rsp)
feats = sorted(f for f in os.listdir(FEAT) if f.endswith('.cs') and not f.startswith('_'))

def meta(f):
    head = open(os.path.join(FEAT, f), encoding='utf-8').readline()
    m = re.match(r'//\s*lang=([\d.]+)\s*\|(.*)', head)
    parts = [p.strip() for p in m.group(2).split('|')]
    return m.group(1), [p for p in parts[:-1]], parts[-1]

def compile_one(f, variant):
    stem = f[:-3]
    args = [DOTNET, 'exec', CSC, '/nostdlib', '/noconfig', '-nologo', '@' + base_rsp]
    if variant in ('raised', 'nopoly', 'feature'):
        args.append('-langversion:preview')
    if variant == 'feature':
        args.append('-features:InterceptorsNamespaces=LangProbe.Intercept;Unity.Burst.Interceptors')
    args.append(f'-out:{os.path.join(logdir, stem + "." + variant + ".dll")}')
    args.append(f)
    if variant != 'nopoly':
        args.append('_Polyfills.cs')
    p = subprocess.run(args, cwd=FEAT, capture_output=True, text=True, env=dict(os.environ, DOTNET_CLI_UI_LANGUAGE='en'))
    out = p.stdout + p.stderr
    open(os.path.join(logdir, f'{stem}.{variant}.log'), 'w').write(' '.join(args[6:]) + '\n' + out)
    errs = [l for l in out.splitlines() if ': error ' in l]
    warns = [l for l in out.splitlines() if ': warning ' in l]
    if p.returncode == 0 and not errs:
        return 'ok', len(warns), ''
    first = errs[0] if errs else out.strip().splitlines()[-1]
    first = re.sub(r'^.*?: error ', '', first)
    return 'error', len(warns), first

jobs = {}
with cf.ThreadPoolExecutor(max_workers=6) as ex:
    for f in feats:
        variants = ['default', 'raised', 'nopoly'] + (['feature'] if 'interceptors' in f else [])
        for v in variants:
            jobs[(f, v)] = ex.submit(compile_one, f, v)
rows = ['feature\tlang\ttags\tdefault\traised\tnopoly\tfeature_flag\twarnings_raised\tdefault_error\traised_error\tnopoly_error\tfeature_error']
for f in feats:
    lang, tags, desc = meta(f)
    r = {v: jobs[(f, v)].result() for v in ('default', 'raised', 'nopoly', 'feature') if (f, v) in jobs}
    g = lambda v, i: r[v][i] if v in r else '-'
    rows.append('\t'.join([f[:-3], lang, ','.join(tags) or '-', g('default', 0), g('raised', 0), g('nopoly', 0), g('feature', 0),
                           str(g('raised', 1)), g('default', 2), g('raised', 2), g('nopoly', 2), g('feature', 2)]))
open(out_tsv, 'w').write('\n'.join(rows) + '\n')
print(out_tsv, len(feats), 'features')
