#!/usr/bin/env python3
"""Run a Unity test mode again only when the Editor crashed before it wrote that mode's results (#320).

The Unity 2022.3 Editor of the Mono job sometimes dies with SIGSEGV (docker exit code 139) while it enters play mode,
before any PlayMode test has run: playmode-results.xml is then missing. In the Mono jobs of unity-tests.yml, the test step
(game-ci/unity-test-runner) has continue-on-error. Two more runs of the same action are allowed, each for the modes that
still have no results, into the same artifacts folder. Every other failure stays red:

  unity_retry.py missing --results-dir DIR --attempt N [--github-output FILE]
      After a failed test step: the modes (editmode, playmode) whose <mode>-results.xml is missing or empty. Writes
      modes=all|editmode|playmode to FILE, or modes= (empty) when every mode has results, so the failure was not a crash
      before results and nothing runs again. Renames the <mode>.log of each such mode to <mode>.no-results-<N>.log, so
      that the run again writes a log of its own and the crashed Editor's log stays in the artifacts. The analyzer probe
      reads every *.log of the folder; the first Editor's log holds the compiler output, which a run again on the
      already compiled project does not print. The folder must be writable by this user (the workflow creates it
      before the container does).

  unity_retry.py verdict --results-dir DIR --first OUTCOME [--missing1 MODES --retry1 OUTCOME]
                         [--missing2 MODES --retry2 OUTCOME] [--summary FILE]
      After the runs. OUTCOME is a step outcome (success, failure, skipped, cancelled, or empty for a step that did not
      run); MODES is what `missing` wrote. Fails when:
        - a run failed and every mode it ran left its results (a failed test, a compiler error, any other error);
        - the second run again failed (results or not: three crashes in a row are not luck);
        - a mode of --modes (default: editmode playmode) still has no results;
        - a results file reports a failed test, or cannot be read. A run that crashed in one mode may have left a
          failed test in the other mode's results; the exit code that said so belonged to the crashed run.
      A run again that passed is not hidden: a warning names the crash and the summary says which run wrote which
      results.

The executed-test gate and gates 9 to 11 read the same folder afterwards and are not changed by this.
Standard library only.
"""
import argparse
import os
import sys
import xml.etree.ElementTree as ET

MODES = ("editmode", "playmode")


def results_path(results_dir, mode):
    return os.path.join(results_dir, "{}-results.xml".format(mode))


def has_results(results_dir, mode):
    path = results_path(results_dir, mode)
    return os.path.isfile(path) and os.path.getsize(path) > 0


def missing_modes(results_dir, modes=MODES):
    return [mode for mode in modes if not has_results(results_dir, mode)]


def test_mode(missing):
    """The testMode input of game-ci/unity-test-runner that runs exactly these modes ('' for none)."""
    if not missing:
        return ""
    return "all" if set(missing) == set(MODES) else missing[0]


def set_aside_logs(results_dir, missing, attempt):
    """Rename <mode>.log to <mode>.no-results-<attempt>.log; returns the new names."""
    moved = []
    for mode in missing:
        log = os.path.join(results_dir, "{}.log".format(mode))
        if os.path.isfile(log):
            target = os.path.join(results_dir, "{}.no-results-{}.log".format(mode, attempt))
            if os.path.exists(target):
                raise ValueError("{} exists already".format(target))
            os.rename(log, target)
            moved.append(os.path.basename(target))
    return moved


def failed_tests(path):
    """The failed counter of a NUnit <test-run>; raises ValueError when the file cannot be read as one."""
    try:
        root = ET.parse(path).getroot()
    except (ET.ParseError, OSError) as e:
        raise ValueError("{}: not a readable NUnit XML file ({})".format(path, e))
    if root.tag != "test-run":
        raise ValueError("{}: no NUnit <test-run> element (root is <{}>)".format(path, root.tag))
    try:
        return int(root.get("failed"))
    except (TypeError, ValueError):
        raise ValueError("{}: <test-run> has no failed counter".format(path))


def verdict(results_dir, first, missing1="", retry1="", missing2="", retry2="", modes=MODES):
    """(problems, notes): problems fail the job; notes say what ran again."""
    problems, notes = [], []
    if first == "failure":
        if not missing1:
            problems.append("the test step failed and every mode left its results: a failed test or another error, "
                            "not a crash before results (see the test step's log)")
        else:
            notes.append("the test step left no results for {} (the Editor crashed or stopped before writing them); "
                         "run again: {}".format(missing1, retry1 or "not run"))
    if retry1 == "failure":
        if not missing2:
            problems.append("the run again of {} failed and left its results: a failed test or another error "
                            "(see the step 'Run the modes without results again, 1 of 2')".format(missing1))
        else:
            notes.append("the run again of {} left no results for {} either; second run again: {}".format(
                missing1, missing2, retry2 or "not run"))
    if retry2 == "failure":
        problems.append("the second run again of {} failed as well (see the step 'Run the modes without results "
                        "again, 2 of 2')".format(missing2))
    for mode in modes:
        if not has_results(results_dir, mode):
            problems.append("{}: missing or empty after every run".format(results_path(results_dir, mode)))
            continue
        try:
            failed = failed_tests(results_path(results_dir, mode))
        except ValueError as e:
            problems.append(str(e))
            continue
        if failed:
            problems.append("{}: {} failed test(s)".format(results_path(results_dir, mode), failed))
    return problems, notes


def write_output(path, name, value):
    if path:
        with open(path, "a", encoding="utf-8") as fh:
            fh.write("{}={}\n".format(name, value))


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="command", required=True)
    m = sub.add_parser("missing")
    m.add_argument("--results-dir", required=True)
    m.add_argument("--attempt", type=int, required=True)
    m.add_argument("--github-output")
    v = sub.add_parser("verdict")
    v.add_argument("--results-dir", required=True)
    v.add_argument("--first", required=True)
    for n in ("1", "2"):
        v.add_argument("--missing" + n, default="")
        v.add_argument("--retry" + n, default="")
    v.add_argument("--modes", nargs="+", choices=MODES, default=list(MODES))
    v.add_argument("--summary")
    args = p.parse_args(argv)

    if args.command == "missing":
        missing = missing_modes(args.results_dir)
        try:
            moved = set_aside_logs(args.results_dir, missing, args.attempt)
        except (OSError, ValueError) as e:
            print("::error::cannot keep the log of the Editor that left no results: {}".format(e))
            return 1
        mode = test_mode(missing)
        if mode:
            print("::warning::run {}: no results for {} in {} (a crash before results, #320); running {} again{}".format(
                args.attempt, ", ".join(missing), args.results_dir, mode,
                " (its log is kept as {})".format(", ".join(moved)) if moved else ""))
        else:
            print("run {}: every mode has its results; the failure is not a crash before results, nothing runs again"
                  .format(args.attempt))
        write_output(args.github_output, "modes", mode)
        return 0

    problems, notes = verdict(args.results_dir, args.first, args.missing1, args.retry1, args.missing2, args.retry2,
                              args.modes)
    for note in notes:
        print("::warning::" + note)
    for problem in problems:
        print("::error::" + problem)
    if args.summary and (notes or problems):
        with open(args.summary, "a", encoding="utf-8") as fh:
            fh.write("### Unity test runs ({})\n\n".format(args.results_dir))
            for line in notes + problems:
                fh.write("- {}\n".format(line))
            fh.write("\n")
    if not problems:
        print("every mode has results without a failed test{}".format(" (after a run again)" if notes else ""))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
