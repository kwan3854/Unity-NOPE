#!/usr/bin/env python3
"""Summarise a ProbeEditor.Report output: analyzers per assembly (probe tags only) and generated types per assembly.
usage: summarize-report.py <report.txt> [assembly-prefixes,comma-separated]"""
import sys, collections
path = sys.argv[1]
prefixes = tuple(sys.argv[2].split(',')) if len(sys.argv) > 2 else ('App', 'Assembly-CSharp', 'Probe')
gen = collections.defaultdict(set)
for line in open(path, encoding='utf-8'):
    line = line.rstrip('\n')
    if line.startswith('#'):
        print(line)
    elif line.startswith('ASM'):
        f = line.split('\t')
        d = dict(x.split('=', 1) for x in f[2:] if '=' in x)
        an = d.get('analyzers', '')
        names = an.split(':', 1)[1].split(',') if ':' in an else []
        tags = sorted({n.replace('Probe.Analyzers.', '').replace('.dll', '') for n in names if n.startswith('Probe.Analyzers.')})
        others = sorted({n for n in names if n and not n.startswith('Probe.Analyzers.')})
        print('ASM %-24s probeAnalyzers=%s ruleset=%s additionalFiles=%s other=%d' % (f[1], ','.join(tags), d.get('ruleset'), d.get('additionalFiles'), len(others)))
    elif line.startswith('GEN'):
        f = line.split('\t')
        gen[f[1]].add(f[2])
for asm in sorted(gen):
    if asm.startswith(prefixes):
        print('GEN %-24s %s' % (asm, ' '.join(sorted(gen[asm]))))
others = sorted(a for a in gen if not a.startswith(prefixes))
print('GEN other assemblies with generated probe types: %d (e.g. %s)' % (len(others), ', '.join(others[:4])))
if others:
    print('GEN   tags in %s: %s' % (others[0], ' '.join(sorted(gen[others[0]]))))
