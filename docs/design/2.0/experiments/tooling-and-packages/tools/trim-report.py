#!/usr/bin/env python3
"""Keep a ProbeEditor.Report / player report small enough to commit: header lines and ASM rows unchanged; GEN rows of the
probe's own assemblies kept, but only the first GEN row per assembly keeps its full Info() string (the rest repeat the same
build_property keys and are cut after 'additionalFiles'); every other assembly is reduced to the list of generated type names.
usage: trim-report.py <in> <out>"""
import sys, collections
src, dst = sys.argv[1], sys.argv[2]
own = ('App', 'Assembly-CSharp', 'Probe', 'U7Statics')
others = collections.defaultdict(list)
seen = set()
with open(src, encoding='utf-8') as f, open(dst, 'w', encoding='utf-8') as out:
    for line in f:
        if line.startswith(('GEN\t', 'DIRECT\t')):
            parts = line.rstrip('\n').split('\t')
            if not parts[1].startswith(own):
                others[parts[1]].append(parts[2]); continue
            if parts[1] in seen and len(parts) > 3:
                cut = parts[3].find(';globalKeys=')
                if cut > 0:
                    parts[3] = parts[3][:cut] + ';globalKeys=(cut, see first row of this assembly)'
                line = '\t'.join(parts) + '\n'
            seen.add(parts[1])
        out.write(line)
    out.write('# other assemblies that received generated probe types (type names only; %d assemblies)\n' % len(others))
    for asm in sorted(others):
        out.write('GENNAMES\t%s\t%s\n' % (asm, ' '.join(sorted(others[asm]))))
