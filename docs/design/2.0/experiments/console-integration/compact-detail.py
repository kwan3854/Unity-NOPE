#!/usr/bin/env python3
"""Shrinks an Editor probe detail file (results/editor-<label>-detail.txt, > 200 kB) to a compact derivative.

usage: python3 -I compact-detail.py <full-detail.txt> <compact-out.txt> <repo-root>

Kept per case: the case header, call/creation site, the stored LogEntry fields, the raw message and both detail-pane
renderings, logMessageReceived arguments, the double-click and link-click records.
Removed: stack lines below the call site that belong to the probe harness (Probe.EditorSide.*, EditorApplication
update loop), the strip-flag-on rendering when it equals the strip-flag-off one, and the logMessageReceived stack
trace when it equals the stack part of the stored message. Paths: the repository root becomes <REPO>, Unity's
build-machine source root (/Users/bokken/build/output/unity/unity) becomes <UNITY_SRC>.
"""
import re
import sys

HARNESS = re.compile(r"Probe\.EditorSide\.|UnityEditor\.EditorApplication[:.]Internal_CallUpdateFunctions")


def sanitize(text, repo):
    text = text.replace(repo, "<REPO>")
    return text.replace("/Users/bokken/build/output/unity/unity", "<UNITY_SRC>")


def squeeze(block):
    """Replace harness frames in an indented block with one marker line."""
    out, dropped = [], 0
    for line in block:
        if HARNESS.search(line):
            dropped += 1
            continue
        out.append(line)
    if dropped:
        out.append("    ... %d probe-harness frame(s) below omitted" % dropped)
    return out


def main():
    src, dst, repo = sys.argv[1], sys.argv[2], sys.argv[3].rstrip("/")
    lines = sanitize(open(src, encoding="utf-8").read(), repo).split("\n")
    out = ["# compact derivative of %s (full file kept in work/, git-ignored); see compact-detail.py" %
           src.split("/")[-1]]
    i, raw_stack, prev_display = 0, None, None
    while i < len(lines):
        line = lines[i]
        if line.endswith(":") and (line.startswith("entry.message") or line.startswith("displayed in the detail pane")):
            block = []
            i += 1
            while i < len(lines) and lines[i].startswith("    "):
                block.append(lines[i])
                i += 1
            if line.startswith("entry.message"):
                raw_stack = [b.strip() for b in block if b.strip()]
                prev_display = None
                out.append(line)
                out.extend(squeeze(block))
            elif "strip flag off" in line:
                prev_display = block
                out.append(line)
                out.extend(squeeze(block))
            else:  # strip flag on
                if block == prev_display:
                    out.append(line[:-1] + ": same as strip flag off")
                else:
                    out.append(line)
                    out.extend(squeeze(block))
            continue
        if line.startswith("logMessageReceived stackTrace: "):
            frames = [f.strip() for f in line[len("logMessageReceived stackTrace: "):].split("\\n") if f.strip()]
            if raw_stack is not None and frames and all(f in raw_stack for f in frames):
                out.append("logMessageReceived stackTrace: (= stack part of the stored message)")
            else:
                kept = [f for f in frames if not HARNESS.search(f)]
                out.append("logMessageReceived stackTrace: " + "\\n".join(kept) +
                           ("\\n... probe-harness frames omitted" if len(kept) < len(frames) else ""))
            i += 1
            continue
        out.append(line)
        i += 1
    with open(dst, "w", encoding="utf-8") as f:
        f.write("\n".join(out))
    print("wrote %s" % dst)


if __name__ == "__main__":
    main()
