#!/usr/bin/env python3
# Prints ASCII and UTF-16LE strings of a binary that match a regex (default: \.cs). usage: strings16.py <file> [regex]
import re, sys
data = open(sys.argv[1], 'rb').read()
pat = sys.argv[2] if len(sys.argv) > 2 else r'\.cs'
seen = set()
for m in re.finditer(rb'(?:[\x20-\x7e]\x00){6,}', data):
    s = m.group().decode('utf-16le')
    if re.search(pat, s) and s not in seen:
        seen.add(s); print('utf16:', s)
for m in re.finditer(rb'[\x20-\x7e]{6,}', data):
    s = m.group().decode('ascii')
    if re.search(pat, s) and s not in seen:
        seen.add(s); print('ascii:', s)
