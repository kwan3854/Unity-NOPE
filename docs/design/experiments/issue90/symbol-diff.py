"""#90: groups the size difference between two symbol-sizes.sh listings.

Usage: python3 symbol-diff.py <before.tsv> <after.tsv>

Prints the net change of each group of #90's code, then the rest. Exception tables (GCC_except_table<n>) are
renumbered between builds, so only their net change means anything. A symbol whose change is larger than
OUTLIER bytes is shown on its own and left out of the totals: it is the last symbol before a gap between sections,
and its "size" moved with the gap (see symbol-sizes.sh).
"""
import collections
import re
import sys

OUTLIER = 4096
GROUPS = [
    ("Result<T, E>.ToString: bodies and adjustor thunks", r"Result_2_ToString_"),
    ("Maybe<T>.ToString: bodies and adjustor thunks", r"Maybe_1_ToString_"),
    ("Display (the shared text helpers)", r"^_Display_(Of|Success|Failure|Some)_"),
    ("Result<T, E>.Value: getter copies (the failing branch boxes the error)", r"Result_2_get_Value_"),
    ("ThrowHelper.ValueOfAFailedResult", r"_ThrowHelper_ValueOfAFailedResult_"),
    ("generic method, method spec and adjustor thunk tables", r"^_g_Il2Cpp(GenericMethod|MethodSpec|GenericAdjustor)"),
    ("exception tables (renumbered; net only)", r"^GCC_except_table"),
]


def load(path):
    sizes = collections.Counter()
    with open(path) as f:
        for line in f:
            name, size = line.rstrip("\n").split("\t")
            sizes[name] += int(size)
    return sizes


def main(before_path, after_path):
    before, after = load(before_path), load(after_path)
    totals, counts, rest, outliers = collections.Counter(), collections.Counter(), [], []
    for name in set(before) | set(after):
        delta = after[name] - before[name]
        if not delta:
            continue
        if abs(delta) > OUTLIER:
            outliers.append((delta, name))
            continue
        group = next((g for g, rx in GROUPS if re.search(rx, name)), None)
        if group is None:
            rest.append((delta, name))
        else:
            totals[group] += delta
            counts[group] += 1
    for group, _ in GROUPS:
        print("%+8d  %s (%d symbols)" % (totals[group], group, counts[group]))
    print("%+8d  everything else (%d symbols)" % (sum(d for d, _ in rest), len(rest)))
    print("%+8d  total" % (sum(totals.values()) + sum(d for d, _ in rest)))
    for delta, name in outliers:
        print("left out, gap between sections: %+d %s" % (delta, name))
    print("largest other changes:")
    for delta, name in sorted(rest, key=lambda r: -abs(r[0]))[:10]:
        print("  %+6d %s" % (delta, name[:110]))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
