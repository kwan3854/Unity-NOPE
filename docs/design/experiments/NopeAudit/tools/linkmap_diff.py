#!/usr/bin/env python3
"""Compares two linker maps (ld -map) of GameAssembly and says where the added native code went.

usage: python3 tools/linkmap_diff.py <base.map> <new.map> [--top N]

unity/code-size.sh writes one map per build (link-NN.map). Only symbols inside the "il2cpp" section, which holds
the code compiled from C#, are counted. A symbol counts as added when its name is not in the base map. The groups
below are name patterns of IL2CPP's generated functions; the first match wins.
"""
import re
import sys

GROUPS = [
    ("async state machines (MoveNext, SetStateMachine) and builder methods instantiated for them", r"U3Ed"),
    ("UniTask method builder, per result type", r"AsyncUniTaskMethodBuilder_1_|AsyncUniTaskVoidMethodBuilder_"),
    ("UniTask runner AsyncUniTask<TStateMachine, T>", r"AsyncUniTask_[12]_"),
    ("class library generics, per new value type (Task<T>, ValueTask<T>, builders, comparers, tuples, collections)",
     r"^_?(Task|TaskFactory|TaskAwaiter|ConfiguredTaskAwaitable|ConfiguredTaskAwaiter|ValueTask|ValueTaskAwaiter|"
     r"ConfiguredValueTaskAwaitable|ConfiguredValueTaskAwaiter|ValueTaskSourceAsTask|AsyncTaskMethodBuilder|"
     r"AsyncValueTaskMethodBuilder|AsyncTaskCache|ContinuationTaskFromResultTask|ContinuationResultTaskFromResultTask|"
     r"EqualityComparer|ObjectEqualityComparer|GenericEqualityComparer|Comparer|ObjectComparer|GenericComparer|"
     r"ValueTuple|Tuple|Array|List|ArraySortHelper|EmptyInternalEnumerator|InternalEnumerator|Enumerator|Enumerable|"
     r"WhereSelect[A-Za-z]*Iterator|Iterator|Dictionary|Nullable|Comparison|Predicate)(_\d+)?_"
     r"|^__Z\d+(Task|ValueTask|EqualityComparer|Comparer)_"),
    ("other UniTask generic types, per result type", r"UniTask|Awaiter_|ExceptionResultSource|CanceledResultSource|IsCanceledSource|MemoizeSource"),
    ("Awaitable builder and types", r"Awaitable"),
    ("NOPE and prototype: methods of Result, Maybe and their extension classes", r"^_?(Result|Maybe|Unit)[A-Za-z]*_"),
    ("delegates (Func/Action instantiations)", r"^_?(Func|Action)_\d+_"),
    ("scenario and harness code, lambda holder classes", r"^_?(Scenarios|U3CU3Ec|Probes|PlayerRunner|MiniHarness|AllCases|World)"),
]


def load(path):
    lo = hi = None
    symbols = {}
    section = None
    with open(path, encoding="utf-8", errors="replace") as f:
        for line in f:
            if line.startswith("# "):
                section = line.strip()
                continue
            if not line.startswith("0x"):
                continue
            p = line.rstrip("\n").split("\t")
            if section == "# Address\tSize    \tSegment\tSection" or (len(p) == 4 and p[2].startswith("__")):
                if len(p) == 4 and p[3] == "il2cpp":
                    lo = int(p[0], 16)
                    hi = lo + int(p[1], 16)
                continue
            if len(p) < 3 or lo is None:
                continue
            address, size = int(p[0], 16), int(p[1], 16)
            if not (lo <= address < hi):
                continue
            name = p[2].split("] ", 1)[-1]
            symbols[name] = symbols.get(name, 0) + size
    return symbols


def group_of(name):
    for title, pattern in GROUPS:
        if re.search(pattern, name):
            return title
    return "everything else"


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    top = int(sys.argv[sys.argv.index("--top") + 1]) if "--top" in sys.argv else 0
    if top:
        args = args[:2]
    base, new = load(args[0]), load(args[1])
    added = {n: s for n, s in new.items() if n not in base}
    removed = {n: s for n, s in base.items() if n not in new}
    changed = sum(new[n] - base[n] for n in new if n in base)
    totals, counts = {}, {}
    for n, s in added.items():
        g = group_of(n)
        totals[g] = totals.get(g, 0) + s
        counts[g] = counts.get(g, 0) + 1
    print("group\tfunctions added\tbytes added")
    for g in sorted(totals, key=lambda g: -totals[g]):
        print("%s\t%d\t%d" % (g, counts[g], totals[g]))
    print("total added\t%d\t%d" % (len(added), sum(added.values())))
    print("removed\t%d\t%d" % (len(removed), -sum(removed.values())))
    print("size change of functions present in both\t\t%d" % changed)
    print("net\t\t%d" % (sum(new.values()) - sum(base.values())))
    if top:
        print()
        for n in sorted(added, key=lambda n: -added[n])[:top]:
            print("%d\t%s\t%s" % (added[n], group_of(n), n[:150]))


if __name__ == "__main__":
    main()
