#!/usr/bin/env python3
"""Runs one benchmark process until its output is not disturbed by other load on the machine.

usage: python3 tools/clean_run.py <output-file> [--append] [--no-sizes] [--block <name>] -- <command> [args...]
       python3 tools/clean_run.py <output-file> --calibrate <n> -- <command> [args...]

The command must print MiniHarness RESULT lines. Interference from other processes only ever adds time, and it
shows in two ways, which give the two checks:

  speed   MiniHarness measures a fixed integer loop (the calibration case) next to the scenarios. A run is too
          slow when the median of that loop is more than SPEED times the fastest round of the loop ever seen on
          the same runtime (kept in calibration-reference.json next to the output file). The runtime is the
          part of the label before the first "-": the loop is the same code in "coreclr-mixed" and
          "coreclr-isolated", so a reference learned in one holds for the other.
  spread  The 75th percentile, over the cases of the run, of median/min must be at most SPREAD.

A run that fails a check is repeated, up to ATTEMPTS times; if none passes, the one that misses the checks by the
least is kept (the larger of its two figures, each divided by its limit). The choice never looks at how fast a
scenario ran, only at how much its rounds scatter. The kept output is written unchanged, followed by a comment
line with both figures and the number of attempts. Before each attempt the script waits for the CPU to be mostly
idle.

--calibrate n runs the command n times only to learn the reference speed (use a filter that matches no scenario,
so that only the calibration loop runs) and writes no table.

With AUDIT_RESUME=1 a batch can be run again to redo only what was disturbed. A run already in the output file
(the whole file, or with --append the run whose RESULT lines name the scenario given by --block) is left alone if
it passes both checks. Otherwise the command runs again, and the new run replaces the old one only if it misses
the checks by less.

Environment: AUDIT_ATTEMPTS (default 6), AUDIT_SPEED (1.04), AUDIT_SPREAD (1.06), AUDIT_IDLE (required idle
percentage, default 75, 0 disables the wait), AUDIT_IDLE_WAIT (seconds to wait for it per attempt, default 60),
AUDIT_DEADLINE (epoch seconds; after it there are no more waits and no more retries, so a batch always ends),
AUDIT_RESUME (see above).
"""
import json
import os
import re
import subprocess
import sys
import time

ATTEMPTS = int(os.environ.get("AUDIT_ATTEMPTS", "6"))
SPEED = float(os.environ.get("AUDIT_SPEED", "1.04"))
SPREAD = float(os.environ.get("AUDIT_SPREAD", "1.06"))
IDLE = float(os.environ.get("AUDIT_IDLE", "75"))
IDLE_WAIT = float(os.environ.get("AUDIT_IDLE_WAIT", "60"))
DEADLINE = float(os.environ.get("AUDIT_DEADLINE", "0"))
RESUME = os.environ.get("AUDIT_RESUME", "") not in ("", "0")
CALIBRATION = "calibration: xorshift loop"


def idle_percent():
    """CPU idle over one second, from top (macOS) or /proc/stat (Linux). None if neither is available."""
    try:
        if sys.platform == "darwin":
            out = subprocess.run(["top", "-l", "2", "-n", "0", "-s", "1"], capture_output=True, text=True).stdout
            found = re.findall(r"([\d.]+)% idle", out)
            return float(found[-1]) if found else None

        def snap():
            with open("/proc/stat") as f:
                v = [float(x) for x in f.readline().split()[1:]]
            return v[3] + v[4], sum(v)
        i0, t0 = snap()
        time.sleep(1)
        i1, t1 = snap()
        return 100.0 * (i1 - i0) / max(1.0, t1 - t0)
    except Exception:
        return None


def past_deadline():
    return DEADLINE > 0 and time.time() > DEADLINE


def wait_for_idle():
    if IDLE <= 0 or past_deadline():
        return
    deadline = time.time() + IDLE_WAIT
    while time.time() < deadline:
        idle = idle_percent()
        if idle is None or idle >= IDLE:
            return
        time.sleep(2)


def measure(text):
    """Returns (runtime, calibration median, calibration min, spread score) of one run."""
    label, cal_median, cal_min, ratios = None, None, None, []
    for line in text.splitlines():
        p = line.split("\t")
        if len(p) != 9 or p[0] != "RESULT":
            continue
        median, minimum = float(p[4]), float(p[5])
        if p[2] == CALIBRATION:
            label, cal_median, cal_min = p[1].split("-")[0], median, minimum
        elif minimum > 0:
            ratios.append(median / minimum)
    ratios.sort()
    spread = ratios[min(len(ratios) - 1, int(len(ratios) * 0.75))] if ratios else 1.0
    return label, cal_median, cal_min, spread


def split_runs(text):
    """The runs stored in an output file: each ends with its "# clean_run:" line."""
    runs, lines = [], []
    for line in text.splitlines(True):
        lines.append(line)
        if line.startswith("# clean_run:"):
            runs.append("".join(lines))
            lines = []
    if lines:
        runs.append("".join(lines))
    return runs


def names(run):
    return {p[2] for p in (line.split("\t") for line in run.splitlines()) if len(p) == 9 and p[0] == "RESULT"}


def main():
    args = sys.argv[1:]
    out_path = args.pop(0)
    append = no_sizes = False
    calibrate = 0
    block = None
    while args and args[0] != "--":
        flag = args.pop(0)
        append, no_sizes = append or flag == "--append", no_sizes or flag == "--no-sizes"
        if flag == "--calibrate":
            calibrate = int(args.pop(0))
        if flag == "--block":
            block = args.pop(0)
    assert args and args[0] == "--", __doc__
    command = args[1:]
    ref_path = os.path.join(os.path.dirname(os.path.abspath(out_path)), "calibration-reference.json")
    refs = {}
    if os.path.exists(ref_path):
        with open(ref_path) as f:
            for key, ns in json.load(f).items():
                refs[key.split("-")[0]] = min(ns, refs.get(key.split("-")[0], float("inf")))

    def learn(label, cal_min):
        if label is not None and cal_min and cal_min < refs.get(label, float("inf")):
            refs[label] = cal_min
            with open(ref_path, "w") as f:
                json.dump(refs, f, indent=1, sort_keys=True)

    def miss(label, cal_median, spread):
        """How far a run is from passing: at most 1 when it passes both checks."""
        return max(cal_median / (SPEED * (refs.get(label, cal_median) or 1.0)), spread / SPREAD)

    if calibrate:
        for _ in range(calibrate):
            wait_for_idle()
            label, _median, cal_min, _spread = measure(subprocess.run(command, capture_output=True, text=True).stdout)
            learn(label, cal_min)
        sys.stderr.write("calibration %s: %s ns per iteration\n" % (label, refs.get(label)))
        return

    runs, old, best = [], None, None
    if RESUME and os.path.exists(out_path):
        with open(out_path, encoding="utf-8") as f:
            runs = split_runs(f.read())
        old = next((i for i, run in enumerate(runs) if not append or block in names(run)), None)
    if old is not None:
        label, cal_median, _cal_min, spread = measure(runs[old])
        if cal_median is not None and runs[old].rstrip().splitlines()[-1].startswith("# clean_run:"):
            if miss(label, cal_median, spread) <= 1:
                sys.stderr.write("%s kept: %s\n" % (os.path.basename(out_path), block or "whole file"))
                return
            best = (cal_median, spread, None, label)  # None: the run that is already in the file
    for attempt in range(1, ATTEMPTS + 1):
        wait_for_idle()
        text = subprocess.run(command, capture_output=True, text=True).stdout
        if no_sizes:
            text = "".join(line for line in text.splitlines(True) if not line.startswith("SIZE"))
        label, cal_median, cal_min, spread = measure(text)
        learn(label, cal_min)
        if cal_median is None:  # a harness without the calibration case: spread is all there is
            cal_median = 0.0
        if best is None or miss(label, cal_median, spread) < miss(best[3], best[0], best[1]):
            best = (cal_median, spread, text, label)
        if miss(label, cal_median, spread) <= 1 or past_deadline():
            break
    cal_median, spread, text, label = best
    if text is None:
        sys.stderr.write("%s not improved: %s\n" % (os.path.basename(out_path), block or "whole file"))
        return
    reference = refs.get(label, cal_median) or 1.0
    note = "# clean_run: calibration loop %.3f ns (fastest seen %.3f, x%.3f), spread %.3f, attempts %d" % (
        cal_median, reference, cal_median / reference, spread, attempt)
    if old is not None:
        runs[old] = text + note + "\n"
        with open(out_path, "w", encoding="utf-8") as f:
            f.write("".join(runs))
    else:
        with open(out_path, "a" if append else "w", encoding="utf-8") as f:
            f.write(text)
            f.write(note + "\n")
    sys.stderr.write("%s %s\n" % (os.path.basename(out_path), note[2:]))


if __name__ == "__main__":
    main()
