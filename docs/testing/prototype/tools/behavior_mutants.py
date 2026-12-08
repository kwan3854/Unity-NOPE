#!/usr/bin/env python3
"""Runs the hand-written behavior mutants of docs/testing/behavior-mutants.json.

Each mutant is one defect that Stryker's operators do not produce (a callback task that is not
awaited, a callback invoked twice, a lost error instance, ...). The runner applies one mutant at a
time to a snapshot of the runtime sources, runs a test project against it, and reports whether a
test failed (killed) or not (survived).

    python3 docs/testing/prototype/tools/behavior_mutants.py --tests legacy
    python3 docs/testing/prototype/tools/behavior_mutants.py --tests prototype
    python3 docs/testing/prototype/tools/behavior_mutants.py --tests legacy --only A01,B07

It works on a snapshot of HEAD in a temporary directory (git archive), never on the working tree.
Exit code: 0 when every result equals the one recorded in the catalogue, 1 when a result differs,
2 when a mutant no longer applies or the unmutated sources do not pass.
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..'))
CATALOGUE = os.path.join(REPO, 'docs', 'testing', 'behavior-mutants.json')

PROJECTS = {
    # name: (project, extra dotnet test arguments, catalogue field with the recorded result)
    'legacy': ('dotnet/tests/NOPE.Tests/NOPE.Tests.csproj', ['-f', 'net9.0'], 'legacy'),
    'prototype': ('docs/testing/prototype/dotnet/NOPE.Proto.Tests/NOPE.Proto.Tests.csproj', [], 'prototype'),
}


def token_regex(text):
    """Matches the text token by token, ignoring whitespace."""
    return r'\s*'.join(re.escape(token) for token in re.findall(r'\w+|[^\w\s]', text))


def apply(source, anchor, old, new):
    start = 0
    if anchor:
        match = re.search(token_regex(anchor), source)
        if not match:
            raise KeyError('anchor not found: ' + anchor)
        start = match.end()
    match = re.compile(token_regex(old)).search(source, start)
    if not match:
        raise KeyError('text to replace not found after the anchor: ' + old)
    return source[:match.start()] + new + source[match.end():]


def run_tests(root, project, extra):
    command = ['dotnet', 'test', os.path.join(root, project), '-c', 'Release', '--nologo', '-v', 'q',
               '-p:TreatWarningsAsErrors=false', '-p:RunAnalyzers=false', '-p:EnforceCodeStyleInBuild=false'] + extra
    environment = dict(os.environ, DOTNET_CLI_UI_LANGUAGE='en')
    # The snapshot has dotnet/global.json; run from there so the pinned SDK is used.
    done = subprocess.run(command, capture_output=True, text=True, env=environment, timeout=900,
                          cwd=os.path.join(root, 'dotnet'))
    output = done.stdout + done.stderr
    if re.search(r'error CS\d+', output):
        return 'compile-error', '; '.join(re.findall(r'error CS\d+[^\n]*', output)[:2])
    match = re.search(r'Failed:\s+(\d+), Passed:\s+(\d+)', output)
    if not match:
        return 'unknown', output[-600:]
    failed, passed = int(match.group(1)), int(match.group(2))
    return ('killed' if failed else 'survived'), '%d failed, %d passed' % (failed, passed)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--tests', choices=sorted(PROJECTS), default='legacy')
    parser.add_argument('--only', help='comma-separated mutant ids')
    parser.add_argument('--keep', action='store_true', help='keep the snapshot directory')
    arguments = parser.parse_args()

    project, extra, field = PROJECTS[arguments.tests]
    catalogue = json.load(open(CATALOGUE, encoding='utf-8'))
    mutants = [m for m in catalogue['mutants'] if field in m]
    if arguments.only:
        wanted = set(arguments.only.split(','))
        mutants = [m for m in mutants if m['id'] in wanted]

    snapshot = tempfile.mkdtemp(prefix='nope-behavior-mutants-')
    try:
        archive = subprocess.Popen(['git', '-C', REPO, 'archive', 'HEAD'], stdout=subprocess.PIPE)
        subprocess.check_call(['tar', '-x', '-C', snapshot], stdin=archive.stdout)
        if archive.wait() != 0:
            sys.exit('git archive failed')
        runtime = os.path.join(snapshot, catalogue['root'])

        status, detail = run_tests(snapshot, project, extra)
        print('unmutated sources:', status, '(' + detail + ')', flush=True)
        if status != 'survived':
            print('The unmutated sources must pass before mutants are run.')
            return 2

        killed, differing, broken = 0, [], []
        for mutant in mutants:
            path = os.path.join(runtime, mutant['file'])
            original = open(path, encoding='utf-8-sig').read()
            try:
                mutated = apply(original, mutant['anchor'], mutant['old'], mutant['new'])
            except KeyError as error:
                print(mutant['id'], 'DOES NOT APPLY:', error, flush=True)
                broken.append(mutant['id'])
                continue
            started = time.time()
            try:
                open(path, 'w', encoding='utf-8').write(mutated)
                status, detail = run_tests(snapshot, project, extra)
            finally:
                open(path, 'w', encoding='utf-8').write(original)
            killed += status == 'killed'
            recorded = mutant[field]
            note = '' if status == recorded else '   <-- catalogue says ' + recorded
            if status != recorded:
                differing.append(mutant['id'])
            print('%s %-9s %-22s %s (%s, %.0fs)%s' % (
                mutant['id'], status.upper(), mutant['class'], mutant['description'], detail, time.time() - started, note),
                flush=True)

        print()
        print('%s tests: %d of %d mutants killed' % (arguments.tests, killed, len(mutants)))
        if broken:
            print('mutants that no longer apply:', ', '.join(broken))
            return 2
        if differing:
            print('results that differ from the catalogue:', ', '.join(differing))
            return 1
        return 0
    finally:
        if arguments.keep:
            print('snapshot kept at', snapshot)
        else:
            shutil.rmtree(snapshot, ignore_errors=True)


if __name__ == '__main__':
    sys.exit(main())
