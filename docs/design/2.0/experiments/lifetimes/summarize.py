#!/usr/bin/env python3
"""Builds results/summary.md from the raw observation logs results/*.tsv.

usage: python3 summarize.py [results-dir]

Every log line is one observation: seq, ms, frame, thread id, main thread (1/0), isPlaying (1/0), domain id,
session, group, cell, event, detail. A probe group starts with a 'begin' line, the event under test sits between
'event-call' and 'event-returned', and (events a-c) the observation window closes with 'window-end'.
Editor logs hold four play sessions: s1 (domain reload on: matrix, then exit = event d), s2 (domain reload on,
observe only), s3 (domain reload off: matrix, then exit = event e), s4 (domain reload off, observe only).
"""
import csv
import glob
import os
import re
import sys
from collections import OrderedDict

HERE = os.path.dirname(os.path.abspath(__file__))
RESULTS = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "results")

KINDS = ["Coroutine", "AwNextFrame", "AwSeconds", "AwWebRequest", "AwLoadScene", "UtYield", "UtNextFrame", "UtDelay",
         "UtDelayImm", "UtWebRequest", "UtLoadScene", "TaskYield", "TaskDelay"]
KIND_TEXT = {
    "Coroutine": "coroutine `yield return null`",
    "AwNextFrame": "`Awaitable.NextFrameAsync(ct)`",
    "AwSeconds": "`Awaitable.WaitForSecondsAsync(0.25f, ct)`",
    "AwWebRequest": "`Awaitable.FromAsyncOperation(request.SendWebRequest(), ct)`",
    "AwLoadScene": "`Awaitable.FromAsyncOperation(LoadSceneAsync(additive), ct)`",
    "UtYield": "`UniTask.Yield(ct)`",
    "UtNextFrame": "`UniTask.NextFrame(ct)`",
    "UtDelay": "`UniTask.Delay(250, cancellationToken: ct)`",
    "UtDelayImm": "`UniTask.Delay(250, ct, cancelImmediately: true)`",
    "UtWebRequest": "`request.SendWebRequest().ToUniTask(cancellationToken: ct)`",
    "UtLoadScene": "`LoadSceneAsync(additive).ToUniTask(cancellationToken: ct)`",
    "TaskYield": "`Task.Yield()`",
    "TaskDelay": "`Task.Delay(250, ct)`",
}
LOOP_TEXT = dict(KIND_TEXT, AwSeconds="`Awaitable.WaitForSecondsAsync(0.05f, ct)`",
                 UtDelay="`UniTask.Delay(50, cancellationToken: ct)`", TaskDelay="`Task.Delay(50, ct)`")
LOOP_KINDS = ["Coroutine", "AwNextFrame", "AwSeconds", "UtYield", "UtDelay", "TaskYield", "TaskDelay"]
TOKS = ["None", "Destroy", "Exit"]
TOK_TEXT = {"None": "none", "Destroy": "destroy", "Exit": "exit"}

EVENTS = OrderedDict([
    ("a-destroy", "a. `Destroy(gameObject)` (deferred to the end of the frame)"),
    ("a2-destroyimmediate", "a2. `DestroyImmediate(gameObject)`"),
    ("b-deactivate", "b. `gameObject.SetActive(false)`"),
    ("c1-loadscene-single", "c1. scene replaced by `SceneManager.LoadScene(\"Empty\", LoadSceneMode.Single)`"),
    ("c2-unloadsceneasync", "c2. scene unloaded by `SceneManager.UnloadSceneAsync(scene)`"),
    ("d-exit-dr-on", "d. Editor leaves play mode, domain reload enabled"),
    ("e-exit-dr-off", "e. Editor leaves play mode, domain reload disabled"),
    ("f-quit", "f. player calls `Application.Quit()`"),
])

SHORT_EXC = {
    "System.OperationCanceledException": "OCE",
    "System.Threading.Tasks.TaskCanceledException": "TCE",
    "UnityEngine.MissingReferenceException": "MRE",
    "System.NullReferenceException": "NRE",
    "Cysharp.Threading.Tasks.UnityWebRequestException": "UWRE",
    "System.InvalidOperationException": "IOE",
    "UnityEngine.UnityException": "UnityException",
}


def short_exc(detail):
    t = detail.split(":")[0].strip()
    return SHORT_EXC.get(t, t)


def read(path):
    rows = []
    with open(path, newline="") as f:
        r = csv.reader(f, delimiter="\t", quoting=csv.QUOTE_NONE)
        header = next(r)
        for line in r:
            if len(line) < 12:
                line += [""] * (12 - len(line))
            d = dict(zip(header, line))
            d["seq"] = int(d["seq"])
            d["t"] = float(d["ms"])
            fr = d["frame"].lstrip("~")
            d["f"] = int(fr) if re.match(r"^-?\d+$", fr) else None
            rows.append(d)
    return rows


class Instance:
    def __init__(self, group, begin):
        self.group = group
        self.begin = begin
        self.session = begin["session"]
        self.lines = []
        self.call = self.ret = self.end = None


def instances(rows):
    """Splits a log into probe-group instances (a group runs once per play session)."""
    current = {}
    out = []
    for r in rows:
        g = r["group"]
        new = r["cell"] == "-" and r["event"] == "begin"
        if g.startswith("s-") and (g not in current or current[g].session[:2] != r["session"][:2]):
            new = True
        if new:
            inst = Instance(g, r)
            current[g] = inst
            out.append(inst)
        inst = current.get(g)
        if inst is None:
            continue
        inst.lines.append(r)
        if r["cell"] == "-":
            if r["event"] in ("event-call", "call") and inst.call is None:
                inst.call = r
            elif r["event"] in ("event-returned", "returned") and inst.ret is None:
                inst.ret = r
            elif r["event"] == "window-end" and inst.end is None:
                inst.end = r
    return out


def landmarks(rows):
    return [(r["seq"], r["detail"].split(" ")[0]) for r in rows
            if r["group"] == "editor" and r["event"] == "playModeStateChanged"]


def phase(inst, r, marks):
    if inst.call is None or r["seq"] < inst.call["seq"]:
        return "before the event"
    if inst.ret is not None and r["seq"] < inst.ret["seq"]:
        return "@call"
    g = inst.group
    if g.startswith(("d-", "e-")):
        state = "teardown" if r["playing"].lstrip("~") == "1" else "exiting"
        entered_edit = 0
        for seq, name in marks:
            if seq < inst.call["seq"] or seq > r["seq"]:
                continue
            if name == "EnteredEditMode":
                entered_edit += 1
                state = "edit" if entered_edit == 1 else "edit after next session"
            elif name == "EnteredPlayMode":
                state = "next play session"
            elif name == "ExitingPlayMode" and state == "next play session":
                state = "next session exit"
        if state == "teardown" and r["playing"].lstrip("~") == "0":
            state = "exiting"
        return state
    if g.startswith("f-"):
        return "after Quit()"
    if r["f"] is None or inst.call["f"] is None:
        return "?"
    n = r["f"] - inst.call["f"]
    if n <= 2:
        return "+%d" % n
    return "+%d f/%d ms" % (n, round(r["t"] - inst.call["t"]))


def collected_text(lines):
    c = next((r for r in lines if r["event"] == "collected"), None)
    if c is None:
        if any(r["group"] == "f-quit" for r in lines):
            return "process exited"
        return "not collected"
    if "domainUnload=True" in c["detail"]:
        return "freed by domain unload"
    if "shutdown=True" in c["detail"]:
        return "finalized at shutdown"
    return "collected"


def cell_outcome(inst, cell, marks):
    lines = [r for r in inst.lines if r["cell"] == cell]
    windowed = inst.group[:2] in ("a-", "a2", "b-", "c1", "c2")
    if windowed and inst.end is not None:
        lines = [r for r in lines if r["seq"] <= inst.end["seq"]]
    od = next((r for r in lines if r["event"] == "OnDestroy"), None)
    res = next((r for r in lines if r["event"] in ("resumed", "threw")), None)
    if res is None:
        if not any(r["event"] == "await-start" for r in lines):
            return "(not run)"
        return "never, " + collected_text(lines)
    ph = phase(inst, res, marks)
    where = ""
    if od is not None and (ph in ("@call", "+0", "teardown", "after Quit()")):
        where = " before OnDestroy" if res["seq"] < od["seq"] else " after OnDestroy"
    thread = "" if res["main"] == "1" else " on thread-pool"
    if res["event"] == "threw":
        return "**%s** %s%s%s" % (short_exc(res["detail"]), ph, where, thread)
    touch = next((r for r in lines if r["event"] in ("touch-ok", "touch-threw") and r["seq"] > res["seq"]), None)
    t = "" if touch is None else (", this ok" if touch["event"] == "touch-ok" else ", this **" + short_exc(touch["detail"]) + "**")
    m = re.search(r"request=(\w+)", res["detail"])
    extra = " (" + m.group(1) + ")" if m else ""
    return "resumes %s%s%s%s%s" % (ph, where, thread, extra, t)


def loop_outcome(inst, cell, marks):
    lines = [r for r in inst.lines if r["cell"] == cell]
    if not lines:
        return "(not run)"
    iters = [r for r in lines if r["event"] == "loop-iter" and inst.call is not None and r["seq"] > inst.call["seq"]]
    phases, maxi = [], 0
    for r in iters:
        p = phase(inst, r, marks)
        if p not in phases:
            phases.append(p)
        m = re.search(r"i=(\d+)", r["detail"])
        if m:
            maxi = max(maxi, int(m.group(1)))
    end = next((r for r in lines if r["event"] == "loop-threw"), None)
    s = ("runs in " + ", ".join(phases) + " (i>=%d)" % maxi) if phases else "no iteration after the event"
    if end is not None:
        exc = end["detail"].split(" ", 1)[1] if " " in end["detail"] else end["detail"]
        s += "; ends: **%s** %s" % (short_exc(exc), phase(inst, end, marks))
    else:
        s += "; never ends, " + collected_text(lines)
    return s


def load_targets():
    order = ["editor-6000", "editor-7000", "player-6000.0.85f2-il2cpp", "player-6000.0.85f2-mono",
             "player-7000.0.0a23-coreclr", "player-7000.0.0a23-il2cpp"]
    files = [p for p in glob.glob(os.path.join(RESULTS, "*.tsv"))]
    files.sort(key=lambda p: (next((i for i, o in enumerate(order) if os.path.basename(p).startswith(o)), 99),
                              os.path.basename(p)))
    return OrderedDict((os.path.basename(p)[:-4], read(p)) for p in files)


def label_of(name):
    p = name.split("-")
    ver = "U6" if p[1].startswith("6000") else "U7"
    run = p[-1]
    if p[0] == "editor":
        return "%s Editor %s" % (ver, run)
    return "%s %s player %s" % (ver, {"il2cpp": "IL2CPP", "mono": "Mono", "coreclr": "CoreCLR"}.get(p[2], p[2]), run)


def columns(targets, run="run2"):
    cols = []
    for name, rows in targets.items():
        if not name.endswith("-" + run):
            continue
        insts = instances(rows)
        marks = landmarks(rows)
        if name.startswith("editor"):
            for sess, label in (("s1", "DR on"), ("s3", "DR off")):
                cols.append((label_of(name) + " " + label, name, [i for i in insts if i.session.startswith(sess)], marks))
        else:
            cols.append((label_of(name), name, insts, marks))
    return cols


def md_table(header, rows):
    out = ["| " + " | ".join(header) + " |", "|" + "|".join(["---"] * len(header)) + "|"]
    out += ["| " + " | ".join(c.replace("|", "\\|") for c in r) + " |" for r in rows]
    return "\n".join(out)


def condensed(header_cols, rows):
    """Merges identical result columns: a column header lists every target that gave that result."""
    return header_cols, rows


def sequence(rows, start, stop, group, cells, extra_groups, limit=70):
    seq = []
    for r in rows:
        if r["seq"] < start or (stop is not None and r["seq"] > stop):
            continue
        g = r["group"]
        if g == group:
            if r["cell"] not in cells:
                continue
        elif g not in extra_groups:
            continue
        if r["event"] in ("Update", "begin", "gc-done", "window-end", "edit-tick", "step") or g == "console":
            continue
        name = r["event"]
        if g == "signal":
            name = r["cell"] + "." + r["event"]
        elif g == "editor":
            if r["event"] == "playModeStateChanged":
                name = "[" + r["detail"].split(" ")[0] + "]"
            elif r["event"] == "call":
                name = "CALL " + r["detail"].split(" ")[0]
            else:
                name = "editor:" + r["event"]
        if g == group and r["event"] in ("event-call", "call"):
            name = "CALL " + r["detail"].split(" ")[0]
        if g == group and r["event"] in ("event-returned", "returned"):
            name = "RETURN"
        if r["main"] != "1":
            name += "(thread-pool)"
        if r["playing"].lstrip("~") == "0" and g != "editor":
            name += "(isPlaying=false)"
        if not seq or seq[-1] != name:
            seq.append(name)
        if len(seq) >= limit:
            seq.append("...")
            break
    return " → ".join(seq)


def first(rows, **kw):
    for r in rows:
        if all(r.get(k) == v for k, v in kw.items()):
            return r
    return None


def main():
    targets = load_targets()
    cols = columns(targets)
    out = ["# Lifetimes: summary of the raw logs", "",
           "Generated by `summarize.py` from `results/*.tsv`; do not edit by hand. Machine: Apple M4 Max, macOS 26.4.1, "
           "loaded by other agents' Unity builds (frame counts and milliseconds are not benchmarks).", "",
           "Columns: `Editor ... DR on` = play session s1 of an Editor log (domain reload enabled), `DR off` = session s3 "
           "(domain reload disabled). Player columns are one process each: non-development macOS arm64 build, "
           "`-releaseCodeOptimization`, managed stripping Minimal, IL2CPP C++ configuration Release, run with "
           "`-batchmode -nographics`.", "",
           "Cell vocabulary: `resumes +N` = the continuation ran N frames after the frame of the event call "
           "(`+N f/X ms` when more than 2 frames); `@call` = synchronously inside the event call; `teardown` = after the "
           "exit call returned, while play-mode objects are being destroyed (`isPlaying` still true); `exiting` = same, "
           "`isPlaying` already false, before `EnteredEditMode`; `edit` = edit mode after leaving play mode; `next play "
           "session` = the following Enter Play Mode; `after Quit()` = after `Application.Quit()` returned. "
           "`before/after OnDestroy` = relative to the awaiting component's own `OnDestroy`. `this ok` / `this MRE` / "
           "`this NRE` = what reading `gameObject` on the next line did (MRE = `MissingReferenceException` in the "
           "Editor, NRE = `NullReferenceException` in non-development players). OCE / TCE / UWRE = "
           "`OperationCanceledException` / `TaskCanceledException` / UniTask `UnityWebRequestException` (connection "
           "refused, not a cancellation). `never, collected` = no continuation and the async state machine was garbage "
           "collected (a finalizer-logging sentinel held by the state machine ran); `never, not collected` = no "
           "continuation and still reachable at the end of the observation; `never, process exited` = no continuation before "
           "the player process ended (no finalizer ran). Token column: none, "
           "`destroyCancellationToken`, `Application.exitCancellationToken`.", ""]

    out.append("## Runtimes\n")
    rt = []
    for name, rows in targets.items():
        env = next((r["detail"] for r in rows if r["group"] == "env"), "")
        settings = next((r["detail"] for r in rows if r["event"] == "project-settings-before-driver"), "")
        rt.append([name, env.split(" plan=")[0], settings])
    out.append(md_table(["log", "runtime (logged by the probe)", "Enter Play Mode settings found in the project"], rt))
    out.append("")

    # ------------------------------------------------------------ matrix
    out.append("## Pending-await matrix\n")
    for ev, title in EVENTS.items():
        evcols = [(l, [i for i in insts if i.group == ev], m) for (l, name, insts, m) in cols]
        evcols = [(l, i[0], m) for (l, i, m) in evcols if i]
        if not evcols:
            continue
        out.append("### " + title + "\n")
        header = ["await", "token"] + [l for (l, _, _) in evcols]
        rows = []
        for k in KINDS:
            for t in TOKS:
                cell = "%s/%s" % (k, t)
                vals = [cell_outcome(inst, cell, m) for (_, inst, m) in evcols]
                if all(v == "(not run)" for v in vals):
                    continue
                rows.append([KIND_TEXT[k], TOK_TEXT[t]] + vals)
        if ev[:2] in ("d-", "e-", "f-"):
            for k in LOOP_KINDS:
                for t in TOKS:
                    cell = "loop:%s/%s" % (k, t)
                    vals = [loop_outcome(inst, cell, m) for (_, inst, m) in evcols]
                    if all(v == "(not run)" for v in vals):
                        continue
                    rows.append(["loop " + LOOP_TEXT[k], TOK_TEXT[t]] + vals)
        out.append(md_table(header, rows))
        out.append("")

    # ------------------------------------------------------------ callback order
    out.append("## Callback order\n")
    out.append("`OrderProbe` reads `destroyCancellationToken` in `Awake` and registers `dct-callback` on it; it also registers "
               "callbacks on UniTask `GetCancellationTokenOnDestroy()` of its GameObject (`ut-gameobject`), its Transform "
               "(`ut-transform`), itself typed as `Component` (`ut-component-typed`) and as `MonoBehaviour` "
               "(`ut-monobehaviour`). In d/e/f it also registers `exit-callback` on `Application.exitCancellationToken`. "
               "`CALL`/`RETURN` bracket the call under test; `exit-token.callback` and `Application.*` / `Conductor.*` are "
               "process-wide hooks; `[State]` = `EditorApplication.playModeStateChanged`.\n")
    for g in ["s-destroy", "s-destroyimmediate", "s-destroy-component", "s-never-active", "c1-loadscene-single",
              "c2-unloadsceneasync", "d-exit-dr-on", "e-exit-dr-off", "f-quit"]:
        out.append("### " + g + "\n")
        seen = set()
        for (label, name, insts, marks) in cols:
            inst = next((i for i in insts if i.group == g), None)
            if inst is None or inst.call is None:
                continue
            rows = targets[name]
            if g[:2] in ("d-", "e-", "f-"):
                # from the exit call to the first edit-mode tick (Editor) or the end of the log (player)
                stop = next((r["seq"] for r in rows if r["seq"] > inst.call["seq"] and r["group"] == "editor"
                             and r["event"] == "edit-mode"), None)
                s = sequence(rows, inst.call["seq"], stop, g, ("order", "-"), ("signal", "editor"))
            else:
                stop = inst.end["seq"] if inst.end is not None else None
                if stop is None:
                    nxt = next((r["seq"] for r in rows if r["seq"] > inst.call["seq"] and r["group"] != g
                                and r["group"] not in ("trace", "console", "signal")), None)
                    stop = nxt
                s = sequence(rows, inst.call["seq"], stop, g, ("order", "-"), ("trace",))
            out.append("- **%s**: %s" % (label, s))
        out.append("")

    # ------------------------------------------------------------ destroyCancellationToken edge cases
    out.append("## `destroyCancellationToken` edge cases\n")
    edge = []
    probes = [
        ("s-disable", "after-enabled-false", "`enabled = false` (2 frames later)"),
        ("s-disable", "after-SetActive-false", "`SetActive(false)` (2 frames later)"),
        ("s-access-after-destroy", None, "first access after `Destroy` completed"),
        ("s-access-in-ondestroy", "after", "first access inside `OnDestroy` (2 frames later)"),
        ("s-access-in-ondisable", "after", "first access inside `OnDisable` during `Destroy` (2 frames later)"),
        ("s-bg-first-access", None, "first access from a thread-pool thread"),
        ("s-never-active", "after", "GameObject never active: token read on main thread, then `Destroy` (0.5 s later)"),
    ]
    header = ["case"] + [l for (l, _, _, _) in cols]
    for g, ev, text in probes:
        vals = []
        for (label, name, insts, marks) in cols:
            inst = next((i for i in insts if i.group == g), None)
            if inst is None:
                vals.append("")
                continue
            if ev is None:
                r = next((r for r in inst.lines if r["event"] in ("access-ok", "access-threw")), None)
                vals.append("" if r is None else r["event"] + ": " + r["detail"][:120])
            else:
                r = next((r for r in inst.lines if r["event"] == ev), None)
                vals.append("" if r is None else r["detail"])
        edge.append([text] + vals)
    out.append(md_table(header, edge))
    out.append("")

    # ------------------------------------------------------------ exit token per session
    out.append("## `Application.exitCancellationToken` across sessions (Editor)\n")
    for name, rows in targets.items():
        if not name.startswith("editor"):
            continue
        out.append("- **%s**:" % label_of(name))
        for r in rows:
            if r["group"] == "boot" and r["event"] == "AfterSceneLoad":
                out.append("  - %s AfterSceneLoad: %s (domain %s)" % (r["session"], r["detail"], r["domain"]))
            if r["group"] == "editor" and r["event"] in ("edit-mode", "beforeAssemblyReload", "domain-loaded"):
                out.append("  - %s %s: %s (domain %s)" % (r["session"], r["event"], r["detail"], r["domain"]))
    out.append("")

    # ------------------------------------------------------------ Awaitable API
    out.append("## `Awaitable` API probes\n")
    out.append("Per case: the log events in order; `(thread-pool)` marks a line written off the main thread; `+N` is the "
               "frame offset from the `factory-call` line.\n")
    for (label, name, insts, marks) in cols:
        rows = [r for r in targets[name] if r["group"] == "api" and
                (not name.startswith("editor") or r["session"].startswith(label.endswith("DR on") and "s1" or "s3"))]
        if not rows:
            continue
        out.append("### " + label + "\n")
        cells = OrderedDict()
        for r in rows:
            cells.setdefault(r["cell"], []).append(r)
        tab = []
        for cell, lines in cells.items():
            f0 = lines[0]["f"]
            parts = []
            for r in lines:
                if r["event"] in ("factory-call", "await"):
                    continue
                p = r["event"]
                if r["event"] in ("threw", "factory-threw", "second-await-threw", "await-b-threw", "stale-await-a-threw"):
                    p += " " + short_exc(r["detail"])
                if r["event"] in ("b-created", "after-1s", "factory-returned"):
                    p += " " + r["detail"].split(" t=")[0]
                if r["f"] is not None and f0 is not None and r["f"] != f0:
                    p += " +%d" % (r["f"] - f0)
                if r["main"] != "1":
                    p += " (thread-pool)"
                parts.append(p)
            tab.append([cell, " → ".join(parts)])
        out.append(md_table(["case", "observed"], tab))
        out.append("")

    # ------------------------------------------------------------ uncaught
    out.append("## Uncaught exceptions by async return type\n")
    out.append("Each probe awaits `Awaitable.NextFrameAsync(ct)` (UniTask shapes: `UniTask.NextFrame(ct)`) and then writes "
               "`transform.position` without a try/catch; its GameObject is destroyed in the same frame. Probes run one at "
               "a time; the cell lists the Console messages (`Application.logMessageReceivedThreaded`) and "
               "`TaskScheduler.UnobservedTaskException` lines seen in that probe's 0.3 s window (after a forced GC).\n")
    header = ["shape", "token"] + [l for (l, _, _, _) in cols]
    tab = []
    shapes = ["async-void", "async-Awaitable", "async-Task", "async-UniTaskVoid", "async-UniTask-Forget"]
    for shape in shapes:
        for tok in ("None", "Destroy"):
            cell = shape + "/" + tok
            vals = []
            for (label, name, insts, marks) in cols:
                rows = targets[name]
                if name.startswith("editor"):
                    sess = "s1" if label.endswith("DR on") else "s3"
                    rows = [r for r in rows if r["session"].startswith(sess)]
                b = first(rows, group="u-uncaught", cell=cell, event="window-begin")
                e = first(rows, group="u-uncaught", cell=cell, event="window-end")
                if b is None:
                    vals.append("(not run)")
                    continue
                seen = []
                for r in rows:
                    if r["seq"] < b["seq"] or (e is not None and r["seq"] > e["seq"]):
                        continue
                    if r["group"] == "u-uncaught" and r["event"] == "resumed":
                        seen.append("resumed")
                    if r["group"] == "console":
                        seen.append("Console %s: `%s`" % (r["cell"], r["detail"][:90]))
                    if r["group"] == "signal" and r["cell"] == "TaskScheduler":
                        seen.append("UnobservedTaskException(%s)" % short_exc(r["detail"]))
                vals.append("; ".join(seen) if seen else "nothing")
            tab.append([shape, TOK_TEXT[tok]] + vals)
    out.append(md_table(header, tab))
    out.append("")

    # ------------------------------------------------------------ repeatability
    out.append("## Repeat runs\n")
    out.append("Every matrix cell of every `run3` log compared with `run2` of the same target and column. Differences "
               "in timing only (`+1` vs `+N f/X ms`) are ignored; `+0` / `@call` vs a later frame is a difference. The first harness iteration (`results/v1-three-sessions/`, a "
               "different session layout) is not compared.\n")
    def norm(v):  # keeps "same frame" (+0, @call) apart from "a later frame" (+1, +2, +N f/X ms)
        return re.sub(r"\+(\d+)( f/\d+ ms)?", lambda m: "+0" if m.group(1) == "0" else "+later", v)
    diffs = []
    base = {c[1]: c for c in columns(targets, "run2")}
    compared = []
    ncompared = 0
    per = {}
    for run in ("run3",):
        for (label, name, insts, marks) in columns(targets, run):
            ref_name = name.rsplit("-", 1)[0] + "-run2"
            ref = [c for c in columns(targets, "run2") if c[1] == ref_name and c[0].split(" run2")[-1] == label.split(" " + run)[-1]]
            if not ref:
                continue
            _, _, rinsts, rmarks = ref[0]
            compared.append(label)
            for ev in EVENTS:
                a = next((i for i in insts if i.group == ev), None)
                b = next((i for i in rinsts if i.group == ev), None)
                if a is None or b is None:
                    continue
                for k in KINDS:
                    for t in TOKS:
                        cell = "%s/%s" % (k, t)
                        va, vb = cell_outcome(a, cell, marks), cell_outcome(b, cell, rmarks)
                        ncompared += 1
                        per[label] = per.get(label, [0, 0])
                        per[label][0] += 1
                        if norm(va) != norm(vb):
                            per[label][1] += 1
                            diffs.append([label, ev, cell, vb, va])
    out.append("Compared (differing / compared cells): %s.\n" % (", ".join("%s %d/%d" % (l, per.get(l, [0, 0])[1], per.get(l, [0, 0])[0]) for l in compared) if compared else "nothing (no `run3` logs)"))
    out.append("%d of %d compared cells differ.\n" % (len(diffs), ncompared))
    if diffs:
        out.append(md_table(["run", "event", "cell", "run2", "this run"], diffs))
    out.append("")

    # ------------------------------------------------------------ player exit
    out.append("## Player process exit\n")
    for path in sorted(glob.glob(os.path.join(RESULTS, "player-*.exit.txt"))):
        out.append("- `%s`: %s" % (os.path.basename(path), open(path).read().strip()))
    out.append("")

    open(os.path.join(RESULTS, "summary.md"), "w").write("\n".join(out) + "\n")
    print("wrote", os.path.join(RESULTS, "summary.md"))


if __name__ == "__main__":
    main()
