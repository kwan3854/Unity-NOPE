#!/usr/bin/env python3
"""Shrink a collect_diagnostics() file: lines for the probe's own sources stay verbatim; diagnostics reported inside
Unity's own packages (Library/PackageCache/com.unity.*) are reduced to one count per package and diagnostic ID.
usage: compact-diagnostics.py <in> <out>"""
import sys, re, collections
src, dst = sys.argv[1], sys.argv[2]
agg = collections.Counter()
with open(src, encoding='utf-8', errors='replace') as f, open(dst, 'w', encoding='utf-8') as out:
    for line in f:
        m = re.match(r'Library/PackageCache/(com\.unity\.[^@/]+)[^:]*: (warning|error) ([A-Z]+[0-9A-Z]*)', line)
        if m:
            agg[(m.group(1), m.group(2), m.group(3))] += 1
        else:
            out.write(line)
    out.write('# diagnostics inside Unity packages (Library/PackageCache/com.unity.*), count per package and ID:\n')
    for (pkg, sev, code), n in sorted(agg.items()):
        out.write('PKGDIAG\t%s\t%s\t%s\t%d\n' % (pkg, sev, code, n))
