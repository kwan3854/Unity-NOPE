#!/usr/bin/env python3
"""The analyzers of the package, checked in the compiler output of a Unity run (#146).

Unity brings its own C# compiler, and each Unity version brings another one. Whether that compiler loads
Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.dll, hands it to the right assemblies and prints its
diagnostics can only be seen in a Unity log. Assets/Tests/AnalyzerProbe holds assemblies that exist to be
compiled for that: each line that must be reported carries a marker, and this script compares the markers
with the diagnostics in the logs of one Unity job.

Markers (at the end of a line of a probe source, the whole comment):
    // expect NOPE001     the compiler must print a warning NOPE001 for this line
    // silent NOPE001     the analyzer reports this line at a severity the compiler does not print as a
                          warning (Info: a ruleset or a .globalconfig next to the asmdef lowered the
                          rule, or turned one of NOPE002 to NOPE008 on at its own severity); a warning or an error for it fails
A line without a marker must get no NOPE warning or error at all: nothing is ignored there, the place is
silenced with a pragma or an attribute, or the rule is off (NOPE002 to NOPE008 are off until a project names them).
The .NET analyzer tests read the same markers (dotnet/tests/NOPE.Analyzers.Tests/ProbeSourceTests.cs), so
both sides mean the same lines.

A probe assembly is a folder with an .asmdef. Its defineConstraints decide whether the Unity version
compiles it: UNITY_<major>_<minor>_OR_NEWER is evaluated against --unity-version, UNITY_INCLUDE_TESTS is
true in the Editor, anything else fails (the script cannot know it). Markers of an assembly that is not
compiled are not expected, and a diagnostic for it fails.

A probe source may leave lines out with `#if SYMBOL` or `#if !SYMBOL`, `#else` and `#endif` (#84: the
Awaitable overloads exist only with NOPE_AWAITABLE, the UniTask ones only with NOPE_UNITASK). A marker
in a part the compiler leaves out is not expected. SYMBOL is UNITY_<major>_<minor>_OR_NEWER, evaluated
against --unity-version, or NOPE_UNITASK or NOPE_AWAITABLE, defined when the scripting define symbols
of the Standalone target in --project-settings name it (the line the Awaitable jobs rewrite); anything
else fails.

`check` fails when
  - an expected warning is missing (the analyzer did not load, did not reach the assembly, or did not report);
  - a NOPE warning or error is printed for a line that does not expect one (a silent line, an unmarked
    line, an assembly the analyzer must not reach);
  - any error is printed for a probe source (the probe must compile);
  - a log says that the compiler could not load or run the analyzer (CS8032, CS8033, CS8034, CS8040,
    CS9057, CS9067, AD0001 next to its name);
  - there is no log, or the probe has no expected line at all.

The compiler itself (review of PR #154). A probe assembly cannot show an error: one compile error ends
the Unity run. Assets/Tests/AnalyzerProbe/Editor/CompilerSeverityTests.cs therefore starts the editor's
own compiler outside Unity's compilation, once per severity setup, and writes what happened to the log:
    [NOPE compiler probe] compiler | 4.3.1-3.22526.13 (41a5af9d) | DotNetSdkRoslyn/csc.dll | NetCoreRuntime/dotnet
    [NOPE compiler probe] setup | every analyzer = error; NOPE001 = suggestion in the .globalconfig | nothing | exit 0
`check` puts these lines in the summary: which Roslyn this Unity version compiles with, and what it prints
for an ignored result under each setup. With --compiler-probe required (the jobs that run the EditMode
tests) it fails when the logs name no compiler or record no setup. Whether an outcome is the documented
one is the test's business, not this script's.

`stamp` appends a comment with a run id to every probe source. The Unity jobs restore Library/ from a
cache; an assembly whose sources did not change is not compiled again and prints nothing. The stamp is
the last line of the file, so no marker moves.

Usage: check_analyzer_probe.py stamp --id <run id> [--probe Assets/Tests/AnalyzerProbe]
       check_analyzer_probe.py check --unity-version 6000.0.85f2 --logs TestResults/ci-mono-6000.0.85f2
                                     [--probe Assets/Tests/AnalyzerProbe] [--summary "$GITHUB_STEP_SUMMARY"]
                                     [--compiler-probe required] [--project-settings ProjectSettings/ProjectSettings.asset]
--logs takes folders (every *.log in them) and files. Standard library only.
"""
import argparse
import glob
import json
import os
import re
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DEFAULT_PROBE = os.path.join("Assets", "Tests", "AnalyzerProbe")
UNITY_ROOT = "Assets/Tests/AnalyzerProbe/"

MARKER = re.compile(r"//\s*(expect|silent)((?:\s+NOPE\d{3})+)\s*$")
STAMP = re.compile(r"^// probe-stamp .*$")
DIAGNOSTIC = re.compile(
    r"(Assets[/\\]Tests[/\\]AnalyzerProbe[/\\][^():*?\"<>|\r\n]+?\.cs)\((\d+),(\d+)\):\s*(warning|error|info|hidden)\s+([A-Za-z]+\d+)\s*:")
LOAD_FAILURE = re.compile(r"\b(CS8032|CS8033|CS8034|CS8040|CS9057|CS9067|AD0001)\b")
ANALYZER_NAMES = ("NOPE.Analyzers", "IgnoredResultAnalyzer", "SwallowedCancellationAnalyzer")
COMPILER_PROBE = re.compile(r"\[NOPE compiler probe\] (compiler|compilation|setup) \| (.*?)\s*$")
NO_RESULTS_LOG = re.compile(r"\.no-results-\d+\.log$")
VERSION_DEFINE = re.compile(r"^UNITY_(\d+)_(\d+)_OR_NEWER$")
DIRECTIVE = re.compile(r"^\s*#\s*(if|elif|else|endif)\b(.*)$")
CONDITION = re.compile(r"^(!?)\s*([A-Za-z_][A-Za-z0-9_]*)$")
FLAVOR_DEFINES = ("NOPE_UNITASK", "NOPE_AWAITABLE")


def unity_version(text):
    """(major, minor) of a Unity version such as 6000.0.85f2, 2022.3.62f2 or 7000.0.0a23."""
    m = re.match(r"^(\d+)\.(\d+)\.", text)
    if not m:
        raise ValueError("not a Unity version: {!r}".format(text))
    return int(m.group(1)), int(m.group(2))


def constraint_met(constraint, version):
    """True / False for a define constraint this script can evaluate; ValueError for one it cannot."""
    negated = constraint.startswith("!")
    name = constraint[1:] if negated else constraint
    m = VERSION_DEFINE.match(name)
    if m:
        value = (int(m.group(1)), int(m.group(2))) <= version
    elif name == "UNITY_INCLUDE_TESTS":
        value = True
    else:
        raise ValueError("define constraint {!r} cannot be evaluated here; the probe may use only "
                         "UNITY_<major>_<minor>_OR_NEWER and UNITY_INCLUDE_TESTS".format(constraint))
    return value != negated


class Assembly:
    def __init__(self, folder, name, active):
        self.folder = folder      # folder name under the probe root
        self.name = name          # assembly name of the asmdef
        self.active = active      # compiled by this Unity version
        self.expect = set()       # (unity path, line, id): must be printed as a warning
        self.silent = set()       # (unity path, line, id): must not be printed as a warning or an error


def symbol_defined(symbol, version, defines):
    """True / False for the symbol of an #if in a probe source; ValueError for one this script cannot know."""
    m = VERSION_DEFINE.match(symbol)
    if m and version is not None:
        return (int(m.group(1)), int(m.group(2))) <= version
    if symbol in FLAVOR_DEFINES:
        return symbol in defines
    raise ValueError("#if {} cannot be evaluated here; a probe source may test only UNITY_<major>_<minor>_OR_NEWER, "
                     "{}".format(symbol, " and ".join(FLAVOR_DEFINES)))


def read_markers(path, version=None, defines=frozenset()):
    """[(line number, kind, id)] of one source file, without the lines an #if leaves out for this Unity (major, minor)
    and these scripting defines. Raises ValueError for a directive it cannot evaluate."""
    found = []
    taken = []  # one entry per open #if: whether the part the line is in is compiled
    with open(path, encoding="utf-8-sig") as fh:
        for number, line in enumerate(fh.read().splitlines(), 1):
            d = DIRECTIVE.match(line)
            if d:
                where = "{}({})".format(path, number)
                kind, rest = d.group(1), d.group(2).split("//")[0].strip()
                if kind == "if":
                    c = CONDITION.match(rest)
                    if not c:
                        raise ValueError("{}: #if {} is not one symbol or its negation".format(where, rest))
                    taken.append(symbol_defined(c.group(2), version, defines) != bool(c.group(1)))
                elif kind == "elif":
                    raise ValueError("{}: #elif cannot be evaluated here; use #if and #else".format(where))
                elif not taken:
                    raise ValueError("{}: #{} without #if".format(where, kind))
                elif kind == "else":
                    taken[-1] = not taken[-1]
                else:
                    taken.pop()
                continue
            m = MARKER.search(line)
            if m and all(taken):
                found += [(number, m.group(1), rule) for rule in m.group(2).split()]
    if taken:
        raise ValueError("{}: #if without #endif".format(path))
    return found


def project_defines(path):
    """The scripting define symbols of the Standalone target in a ProjectSettings.asset: what Unity compiles the probe with."""
    with open(path, encoding="utf-8-sig") as fh:
        lines = fh.read().splitlines()
    for i, line in enumerate(lines):
        m = re.match(r"^(\s*)scriptingDefineSymbols:\s*(\{\})?\s*$", line)
        if not m:
            continue
        indent = len(m.group(1))
        for inner in lines[i + 1:] if not m.group(2) else []:
            if len(inner) - len(inner.lstrip()) <= indent:
                break
            entry = re.match(r"^\s*Standalone:\s*(.*?)\s*$", inner)
            if entry:
                return frozenset(symbol for symbol in entry.group(1).split(";") if symbol)
        return frozenset()
    raise ValueError("{}: no scriptingDefineSymbols".format(path))


def read_probe(probe_dir, version, defines=frozenset()):
    """The probe assemblies under probe_dir for a Unity (major, minor) and the scripting defines of the project.
    Raises ValueError for a probe it cannot read."""
    assemblies = []
    for folder in sorted(os.listdir(probe_dir)):
        full = os.path.join(probe_dir, folder)
        if not os.path.isdir(full):
            continue
        asmdefs = sorted(glob.glob(os.path.join(full, "*.asmdef")))
        if len(asmdefs) != 1:
            raise ValueError("{}: expected exactly one .asmdef, found {}".format(full, len(asmdefs)))
        with open(asmdefs[0], encoding="utf-8-sig") as fh:
            asmdef = json.load(fh)
        active = all(constraint_met(c, version) for c in asmdef.get("defineConstraints", []))
        assembly = Assembly(folder, asmdef["name"], active)
        for root, _dirs, files in os.walk(full):
            for file in sorted(files):
                if not file.endswith(".cs"):
                    continue
                path = os.path.join(root, file)
                unity_path = UNITY_ROOT + os.path.relpath(path, probe_dir).replace(os.sep, "/")
                for number, kind, rule in read_markers(path, version, defines):
                    (assembly.expect if kind == "expect" else assembly.silent).add((unity_path, number, rule))
        assemblies.append(assembly)
    if not assemblies:
        raise ValueError("{}: no probe assembly (a folder with an .asmdef)".format(probe_dir))
    return assemblies


def log_files(paths):
    files = []
    for path in paths:
        if os.path.isdir(path):
            files += sorted(glob.glob(os.path.join(path, "*.log")))
        elif os.path.isfile(path):
            files.append(path)
    return files


def read_logs(files):
    """({(unity path, line, id, severity)}, [load failure lines]) of the given log files."""
    printed = set()
    failures = []
    for file in files:
        with open(file, encoding="utf-8", errors="replace") as fh:
            for line in fh:
                for m in DIAGNOSTIC.finditer(line):
                    printed.add((m.group(1).replace("\\", "/"), int(m.group(2)), m.group(5), m.group(4)))
                if LOAD_FAILURE.search(line) and any(name in line for name in ANALYZER_NAMES):
                    text = line.strip()
                    if text not in failures:
                        failures.append(text)
    return printed, failures


class CompilerProbe:
    """What CompilerSeverityTests wrote to the logs of one Unity job."""

    def __init__(self):
        self.compiler = None      # [version, compiler path, host path], or ["not found", reason]
        self.compilation = None   # the csc.dll paths of Unity's own script compilation, as text
        self.setups = []          # [(setup, outcome, exit code text)], in the order of the log


def read_compiler_probe(files):
    # CompilerSeverityTests is an EditMode fixture that always runs in the Editor writing editmode.log.
    # Skip crashed attempts (*.no-results-N.log, which sort after <mode>.log alphabetically) so a crashed
    # attempt's lines cannot overwrite or mask the final editmode.log's compiler probe (#322 review).
    probe = CompilerProbe()
    for file in files:
        if NO_RESULTS_LOG.search(os.path.basename(file)):
            continue
        with open(file, encoding="utf-8", errors="replace") as fh:
            for line in fh:
                m = COMPILER_PROBE.search(line)
                if not m:
                    continue
                fields = [field.strip() for field in m.group(2).split(" | ")]
                if m.group(1) == "compiler":
                    probe.compiler = fields
                elif m.group(1) == "compilation":
                    probe.compilation = " | ".join(fields)
                elif len(fields) == 3 and (fields[0], fields[1], fields[2]) not in probe.setups:
                    probe.setups.append((fields[0], fields[1], fields[2]))
    return probe


def judge_compiler_probe(probe):
    """Problems of a job whose logs must hold the compiler probe."""
    problems = []
    if probe.compiler is None:
        problems.append("no '[NOPE compiler probe] compiler' line in the logs: CompilerSeverityTests did not run")
    elif len(probe.compiler) != 3 or not re.match(r"^\d+\.\d+\.\d+", probe.compiler[0]):
        problems.append("the compiler probe found no compiler: " + " | ".join(probe.compiler)[:400])
    if not probe.setups:
        problems.append("no '[NOPE compiler probe] setup' line in the logs: the compiler was not run under any severity setup")
    return problems


def compiler_summary(probe):
    lines = ["#### The compiler of this Unity version", ""]
    if probe.compiler is None:
        return lines + ["No compiler probe in these logs (the EditMode tests did not run in this job).", ""]
    if len(probe.compiler) == 3:
        lines.append("Roslyn `{}` (`{}`, run by `{}`)".format(*probe.compiler))
    else:
        lines.append("Not found: " + " | ".join(probe.compiler))
    if probe.compilation:
        lines.append("")
        lines.append("Unity's own script compilation names: `{}`".format(probe.compilation))
    lines.append("")
    if probe.setups:
        lines.append("| Severity setup, compiled with an ignored result in the source | What the compiler prints for it | Exit code |")
        lines.append("|---|---|---:|")
        for setup, outcome, code in probe.setups:
            lines.append("| {} | {} | {} |".format(setup.replace("|", "\\|"), "**{}**".format(outcome) if outcome == "error" else outcome, code.replace("exit ", "")))
        lines.append("")
    return lines


def judge(assemblies, printed, failures):
    """(problems, observations) for the diagnostics of one Unity job."""
    problems = []
    observations = []
    expected = set()
    for assembly in assemblies:
        if assembly.active:
            expected |= assembly.expect
    if not expected:
        problems.append("the probe expects no warning at all for this Unity version; a run without expectations proves nothing")

    warnings = {(path, line, rule) for path, line, rule, severity in printed if severity == "warning" and rule.startswith("NOPE")}
    for path, line, rule in sorted(expected - warnings):
        problems.append("{}({}): warning {} was expected and is not in the logs".format(path, line, rule))
    for path, line, rule in sorted(warnings - expected):
        problems.append("{}({}): warning {} is in the logs and was not expected{}".format(path, line, rule, why_not(assemblies, path, line, rule)))
    for path, line, rule, severity in sorted(printed):
        if severity == "error":
            problems.append("{}({}): error {}: the probe must compile on every Unity version".format(path, line, rule))
    for text in failures:
        problems.append("the compiler could not load or run the analyzer: " + text[:400])

    infos = sorted((path, line, rule) for path, line, rule, severity in printed if severity == "info" and rule.startswith("NOPE"))
    if infos:
        observations.append("this compiler prints info diagnostics: {} NOPE line(s) at severity info, for example {}({}): info {}".format(
            len(infos), infos[0][0], infos[0][1], infos[0][2]))
    others = sorted({rule for _path, _line, rule, severity in printed if severity == "warning" and not rule.startswith("NOPE")})
    if others:
        observations.append("other warnings in the probe sources: " + ", ".join(others))
    return problems, observations


def why_not(assemblies, path, line, rule):
    for assembly in assemblies:
        if (path, line, rule) in assembly.silent:
            return " (the line is marked silent: the rule is lowered to Info there and must not be printed as a warning)"
        if (path, line, rule) in assembly.expect and not assembly.active:
            return " ({} must not be compiled by this Unity version)".format(assembly.name)
        if path.startswith(UNITY_ROOT + assembly.folder + "/") and not assembly.expect and not assembly.silent:
            return " ({} has no marker: the analyzer must not report anything there)".format(assembly.name)
    return ""


def summary(version_text, assemblies, printed, problems, observations, files, compiler=None, defines=frozenset()):
    warnings = {(path, line, rule) for path, line, rule, severity in printed if severity == "warning" and rule.startswith("NOPE")}
    lines = ["### Analyzer probe: Unity {}".format(version_text), ""]
    lines.append("Logs: {}".format(", ".join(os.path.basename(f) for f in files) or "none"))
    lines.append("")
    lines.append("Flavor defines: {}".format(", ".join(sorted(d for d in defines if d in FLAVOR_DEFINES)) or "none"))
    lines.append("")
    lines.append("| Probe assembly | Compiled by this version | Warnings expected | Printed | Silent lines | NOPE warnings outside the markers |")
    lines.append("|---|---|---:|---:|---:|---:|")
    for assembly in assemblies:
        prefix = UNITY_ROOT + assembly.folder + "/"
        here = {w for w in warnings if w[0].startswith(prefix)}
        expect = assembly.expect if assembly.active else set()
        lines.append("| `{}` | {} | {} | {} | {} | {} |".format(
            assembly.name, "yes" if assembly.active else "no", len(expect), len(here & expect), len(assembly.silent), len(here - expect)))
    lines.append("")
    for rule in ("NOPE001", "NOPE002", "NOPE003", "NOPE004", "NOPE005", "NOPE006", "NOPE007", "NOPE008"):
        example = next((w for w in sorted(warnings) if w[2] == rule), None)
        if example:
            lines.append("- `{}({}): warning {}` is in the log".format(example[0], example[1], example[2]))
    for observation in observations:
        lines.append("- Observation: " + observation)
    lines.append("")
    if compiler is not None:
        lines += compiler_summary(compiler)
    lines.append("**Result: {}**".format("failed" if problems else "passed"))
    for problem in problems:
        lines.append("- " + problem)
    return "\n".join(lines) + "\n"


def stamp(probe_dir, run_id):
    """Append (or replace) the stamp line of every probe source; returns the number of files written."""
    if not re.match(r"^[A-Za-z0-9._-]+$", run_id):
        raise ValueError("--id may hold only letters, digits, '.', '_' and '-'")
    count = 0
    for root, _dirs, files in os.walk(probe_dir):
        for file in sorted(files):
            if not file.endswith(".cs"):
                continue
            path = os.path.join(root, file)
            with open(path, encoding="utf-8", newline="") as fh:
                text = fh.read()
            lines = text.split("\n")
            while lines and (lines[-1] == "" or STAMP.match(lines[-1].rstrip("\r"))):
                lines.pop()
            with open(path, "w", encoding="utf-8", newline="") as fh:
                fh.write("\n".join(lines) + "\n// probe-stamp {}\n".format(run_id))
            count += 1
    return count


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)
    s = sub.add_parser("stamp", help="mark the probe sources as changed for this run")
    s.add_argument("--probe", default=os.path.join(REPO, DEFAULT_PROBE))
    s.add_argument("--id", required=True)
    c = sub.add_parser("check", help="compare the markers with the diagnostics in Unity logs")
    c.add_argument("--probe", default=os.path.join(REPO, DEFAULT_PROBE))
    c.add_argument("--unity-version", required=True)
    c.add_argument("--logs", nargs="+", required=True)
    c.add_argument("--summary", help="append a Markdown summary to this file (GITHUB_STEP_SUMMARY)")
    c.add_argument("--project-settings", default=os.path.join(REPO, "ProjectSettings", "ProjectSettings.asset"),
                   help="the ProjectSettings.asset whose Standalone define symbols the probe is compiled with")
    c.add_argument("--compiler-probe", choices=["required", "optional"], default="optional",
                   help="required: the logs must hold the lines of CompilerSeverityTests (a job that runs the EditMode tests)")
    args = parser.parse_args(argv)

    try:
        if args.command == "stamp":
            print("stamped {} probe source(s) with {}".format(stamp(args.probe, args.id), args.id))
            return 0
        defines = project_defines(args.project_settings)
        assemblies = read_probe(args.probe, unity_version(args.unity_version), defines)
    except (ValueError, OSError) as error:
        print("error: {}".format(error), file=sys.stderr)
        return 1

    files = log_files(args.logs)
    printed, failures = read_logs(files)
    problems, observations = judge(assemblies, printed, failures)
    compiler = read_compiler_probe(files)
    if args.compiler_probe == "required":
        problems += judge_compiler_probe(compiler)
    if not files:
        problems.insert(0, "no log file in {}".format(", ".join(args.logs)))
    text = summary(args.unity_version, assemblies, printed, problems, observations, files, compiler, defines)
    print(text)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as fh:
            fh.write(text + "\n")
    for problem in problems:
        print("error: " + problem, file=sys.stderr)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
