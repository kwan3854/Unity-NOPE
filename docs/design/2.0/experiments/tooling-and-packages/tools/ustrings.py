#!/usr/bin/env python3
"""Print UTF-16LE and ASCII strings (min length 6) from a binary, like `strings -el` on GNU binutils.
usage: ustrings.py <file> [regex]"""
import re, sys
data = open(sys.argv[1], 'rb').read()
pat = re.compile(sys.argv[2]) if len(sys.argv) > 2 else None
seen = set()
for m in re.finditer(rb'(?:[\x20-\x7e]\x00){6,}', data):
    s = m.group().decode('utf-16le')
    if s not in seen and (pat is None or pat.search(s)):
        seen.add(s); print(s)
for m in re.finditer(rb'[\x20-\x7e]{6,}', data):
    s = m.group().decode('ascii')
    if s not in seen and (pat is None or pat.search(s)):
        seen.add(s); print(s)
