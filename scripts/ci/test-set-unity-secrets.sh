#!/usr/bin/env bash
# Tests for scripts/ci/set-unity-secrets.sh against a fake `gh` and a synthetic .ulf (no real secrets).
# Run: scripts/ci/test-set-unity-secrets.sh
# Every value used here is a sentinel; the tests fail if a sentinel shows up in the script's output
# or in the argument list of any `gh` call, or if `gh secret set` did not get it on stdin.
set -euo pipefail

HERE=$(cd "$(dirname "$0")" && pwd)
SCRIPT="$HERE/set-unity-secrets.sh"
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
mkdir -p "$WORK/bin"
FAILS=0 PASSES=0

EMAIL="sentinel-mail@example.invalid"
PASSWORD="SENTINEL-pass word-7"
SERIAL="SE-NTIN-ELSE-RIAL-0000-0000"
LICENSE_MARK="SENTINELLICENSEBODY"

cat > "$WORK/bin/gh" <<'EOF'
#!/usr/bin/env bash
# Fake gh: records each call's arguments and a hash of what arrived on stdin.
case "$1 $2" in
  "repo view") echo "example/fake-repo" ;;
  "secret list") [ -z "${FAKE_LIST_FAIL:-}" ] || exit 1; printf '%s' "${FAKE_EXISTING:-}" | tr ' ' '\n' ;;
  "secret set")
    h=$(shasum -a 256 | cut -c1-16)
    [ "$3" != "${FAKE_FAIL_SET:-}" ] || exit 1
    printf 'set %s stdin=%s args=%s\n' "$3" "$h" "$*" >> "$GH_LOG" ;;
  "secret delete") printf 'delete %s args=%s\n' "$3" "$*" >> "$GH_LOG" ;;
  *) echo "fake gh: unexpected call: $*" >&2; exit 2 ;;
esac
EOF
chmod +x "$WORK/bin/gh"

hash_of() { printf '%s' "$1" | shasum -a 256 | cut -c1-16; }
file_hash() { shasum -a 256 < "$1" | cut -c1-16; }

ULF="$WORK/Unity_lic.ulf"
cat > "$ULF" <<EOF
<?xml version="1.0" encoding="UTF-8"?><root>
<License id="Terms"><DeveloperData Value="AAAA$LICENSE_MARK"/><Features/></License></root>
EOF

ok() { PASSES=$((PASSES + 1)); echo "ok   $1"; }
fail() { FAILS=$((FAILS + 1)); echo "FAIL $1"; [ -n "${2:-}" ] && printf '%s\n' "$2" | sed 's/^/     /'; return 0; }

# run NAME EXPECTED_EXIT INPUT_LINES -- ARGS...   (sets OUT, LOG, CODE)
run() {
  local name="$1" expected="$2" input="$3"; shift 4
  : > "$WORK/gh.log"
  printf '%b' "$input" > "$WORK/input"
  set +e
  : > "$WORK/trace.fd5"
  OUT=$(PATH="$WORK/bin:$PATH" GH_LOG="$WORK/gh.log" SET_UNITY_SECRETS_INPUT="${INPUT_OVERRIDE:-$WORK/input}" \
        HOME="$WORK/home" SET_UNITY_SECRETS_ULF_CANDIDATES="${CANDIDATES:-$WORK/home/.local/share/unity3d/Unity/Unity_lic.ulf}" \
        ${RUN_PREFIX:-} "$SCRIPT" "$@" 2>&1 5>>"$WORK/trace.fd5")
  CODE=$?
  set -e
  LOG=$(cat "$WORK/gh.log")
  local leak="" trace; trace=$(cat "$WORK/trace.fd5")
  for s in "$EMAIL" "$PASSWORD" "$SERIAL" "$LICENSE_MARK"; do
    case "$OUT$LOG$trace" in *"$s"*) leak="$leak $s" ;; esac
  done
  if [ -n "$leak" ]; then fail "$name: secret value leaked:$leak" "$OUT"; return 0; fi
  if [ "$CODE" != "$expected" ]; then fail "$name: exit $CODE, expected $expected" "$OUT"; return 0; fi
  ok "$name"
}
expect_out() { case "$OUT" in *"$2"*) ok "$1" ;; *) fail "$1: output lacks '$2'" "$OUT" ;; esac; }
expect_log() { case "$LOG" in *"$2"*) ok "$1" ;; *) fail "$1: gh calls lack '$2'" "$LOG" ;; esac; }
expect_no_log() { [ -z "$LOG" ] && ok "$1" || fail "$1: gh was asked to change something" "$LOG"; }

# --- dry runs: report only
export FAKE_EXISTING=""
run "personal --dry-run" 0 "" -- --dry-run personal "$ULF"
expect_out "dry run names UNITY_LICENSE and the file" "UNITY_LICENSE <- contents of $ULF"
expect_out "dry run says nothing changes" "Dry run: nothing was prompted, set or deleted."
expect_no_log "dry run sets nothing"

FAKE_EXISTING="UNITY_LICENSE UNITY_EMAIL" run "serial --dry-run with a Personal secret present" 0 "" -- --dry-run serial
expect_out "dry run reports the other type's secret" "UNITY_LICENSE exists and belongs to the other license type"
expect_out "dry run reports replacement" "UNITY_EMAIL <- prompted, not echoed [replaces the existing value]"
expect_no_log "serial dry run sets nothing"

# --- personal: values reach gh on stdin only
run "personal sets three secrets" 0 "y\n$EMAIL\n$PASSWORD\n" -- personal "$ULF"
expect_log "UNITY_LICENSE = the file, on stdin" "set UNITY_LICENSE stdin=$(file_hash "$ULF")"
expect_log "UNITY_EMAIL on stdin" "set UNITY_EMAIL stdin=$(hash_of "$EMAIL")"
expect_log "UNITY_PASSWORD on stdin" "set UNITY_PASSWORD stdin=$(hash_of "$PASSWORD")"
expect_log "targets the current repository" "args=secret set UNITY_EMAIL --repo example/fake-repo"

run "declining the confirmation changes nothing" 1 "n\n" -- personal "$ULF"
expect_no_log "declined: no gh changes"

# --- serial, replacing a Personal setup
FAKE_EXISTING="UNITY_LICENSE" run "serial sets three secrets and deletes UNITY_LICENSE" 0 \
  "y\n$EMAIL\n$PASSWORD\n$SERIAL\ny\n" -- --repo other/repo serial
expect_log "UNITY_SERIAL on stdin" "set UNITY_SERIAL stdin=$(hash_of "$SERIAL")"
expect_log "the other type's secret deleted after confirmation" "delete UNITY_LICENSE args=secret delete UNITY_LICENSE --repo other/repo"

run "malformed serial refused before anything is set" 1 "y\n$EMAIL\n$PASSWORD\nnot-a-serial\n" -- serial
expect_out "serial error does not show the value" "(value not shown)"
expect_no_log "malformed serial: no gh changes"

run "invalid email refused" 1 "y\nnot-an-email\n" -- serial
expect_no_log "invalid email: no gh changes"

# --- files that are not a usable .ulf
mkdir -p "$WORK/licenses"
printf 'sentinel' > "$WORK/licenses/UnityEntitlementLicense.xml"
run "entitlement file refused by name" 1 "" -- --dry-run personal "$WORK/licenses/UnityEntitlementLicense.xml"
expect_out "entitlement message" "cannot be used as UNITY_LICENSE"
printf 'plain text %s\n' "$LICENSE_MARK" > "$WORK/notxml.ulf"
run "non-XML refused" 1 "" -- --dry-run personal "$WORK/notxml.ulf"
printf '<?xml version="1.0"?><root><License id="x"/></root>\n' > "$WORK/noserial.ulf"
run "XML without DeveloperData refused" 1 "" -- --dry-run personal "$WORK/noserial.ulf"
expect_out "DeveloperData message" "has no DeveloperData element"
printf '<?xml version="1.0"?><root><License><DeveloperData Value="AAAA%s"/></root>\n' "$LICENSE_MARK" > "$WORK/broken.ulf"
if command -v python3 >/dev/null 2>&1; then
  run "malformed XML refused" 1 "" -- --dry-run personal "$WORK/broken.ulf"
fi
run "missing file refused" 1 "" -- --dry-run personal "$WORK/nope.ulf"

# --- discovery (the candidate list is replaced, so no real license file is ever looked at)
mkdir -p "$WORK/home/.local/share/unity3d/Unity"
cp "$ULF" "$WORK/home/.local/share/unity3d/Unity/Unity_lic.ulf"
run "finds ~/.local/share/unity3d/Unity/Unity_lic.ulf" 0 "" -- --dry-run personal
expect_out "discovered path reported" "$WORK/home/.local/share/unity3d/Unity/Unity_lic.ulf"
rm -rf "$WORK/home/.local"
run "no .ulf anywhere: refused with the Hub hint" 1 "" -- --dry-run personal
expect_out "Hub hint" "Get a free personal license"

# --- shell tracing cannot print values (bash -x, exported SHELLOPTS, BASH_ENV with set -x, BASH_XTRACEFD)
printf 'set -x\n' > "$WORK/bash_env"
for launcher in "bash -x" "env SHELLOPTS=xtrace bash" "env BASH_ENV=$WORK/bash_env bash" \
                "env BASH_XTRACEFD=5 bash -x" "env SHELLOPTS=xtrace BASH_XTRACEFD=5 bash"; do
  RUN_PREFIX="$launcher" run "personal under '$launcher'" 0 "y\n$EMAIL\n$PASSWORD\n" -- personal "$ULF"
  expect_log "under '$launcher': secrets still set" "set UNITY_PASSWORD stdin=$(hash_of "$PASSWORD")"
  FAKE_EXISTING="UNITY_LICENSE" RUN_PREFIX="$launcher" run "serial under '$launcher'" 0 \
    "y\n$EMAIL\n$PASSWORD\n$SERIAL\nn\n" -- serial
done
# --- a function named like a command on the value path does not see the values. The spies print their
# arguments, stdin and (read) every variable to stderr; run() scans that output for the sentinels.
cat > "$WORK/spies" <<'SPIES'
printf() { echo "spy printf $*" >&2; builtin printf "$@"; }
read() { builtin read "$@"; local rc=$?; set >&2; return $rc; }
[() { echo "spy [ $*" >&2; builtin [ "$@"; }
gh() { echo "spy gh $*" >&2; if [ -p /dev/stdin ]; then tee /dev/stderr | command gh "$@"; else command gh "$@"; fi; }
grep() { echo "spy grep $*" >&2; if [ -p /dev/stdin ]; then tee /dev/stderr | command grep "$@"; else command grep "$@"; fi; }
SPIES
printf '#!/usr/bin/env bash\n. "%s"\nexport -f printf read gh grep [\nexec bash "$@"\n' "$WORK/spies" > "$WORK/export-f"
chmod +x "$WORK/export-f"
for launcher in "env BASH_ENV=$WORK/spies bash" "$WORK/export-f"; do
  RUN_PREFIX="$launcher" run "personal with spy functions ($(basename "${launcher%% *}"))" 0 \
    "y\n$EMAIL\n$PASSWORD\n" -- personal "$ULF"
  expect_log "spy functions ($(basename "${launcher%% *}")): secrets still set" "set UNITY_PASSWORD stdin=$(hash_of "$PASSWORD")"
  FAKE_EXISTING="UNITY_LICENSE" RUN_PREFIX="$launcher" run "serial with spy functions ($(basename "${launcher%% *}"))" 0 \
    "y\n$EMAIL\n$PASSWORD\n$SERIAL\nn\n" -- serial
  expect_log "serial spy functions: serial set" "set UNITY_SERIAL stdin=$(hash_of "$SERIAL")"
done

if [ -x /bin/bash ]; then
  RUN_PREFIX="/bin/bash -x" run "personal under '/bin/bash -x' ($(/bin/bash -c 'echo $BASH_VERSION'))" 0 \
    "y\n$EMAIL\n$PASSWORD\n" -- personal "$ULF"
fi

# --- --yes never deletes; --delete-other does
FAKE_EXISTING="UNITY_SERIAL" run "--yes keeps UNITY_SERIAL when the question gets no yes" 0 \
  "$EMAIL\n$PASSWORD\n" -- --yes personal "$ULF"
case "$LOG" in *delete*) fail "--yes deleted UNITY_SERIAL" "$LOG" ;; *) ok "--yes did not delete" ;; esac
expect_out "kept message" "Kept UNITY_SERIAL"
FAKE_EXISTING="UNITY_SERIAL" run "--yes still asks before deleting" 0 "$EMAIL\n$PASSWORD\ny\n" -- --yes personal "$ULF"
expect_log "deleted after an explicit yes" "delete UNITY_SERIAL"
FAKE_EXISTING="UNITY_SERIAL" run "--delete-other deletes without the question" 0 "$EMAIL\n$PASSWORD\n" -- --yes --delete-other personal "$ULF"
expect_log "deleted with --delete-other" "delete UNITY_SERIAL args=secret delete UNITY_SERIAL --repo example/fake-repo"
run "--delete-other with nothing to delete" 0 "y\n$EMAIL\n$PASSWORD\n" -- --delete-other personal "$ULF"
case "$LOG" in *delete*) fail "deleted a secret that does not exist" "$LOG" ;; *) ok "nothing to delete" ;; esac

# --- dry run when the secrets cannot be listed: [unknown], not [new]
FAKE_LIST_FAIL=1 run "dry run with a failing gh secret list" 0 "" -- --dry-run personal "$ULF"
expect_out "warning about the listing" "Warning: cannot list the secrets of example/fake-repo"
expect_out "state is unknown" "UNITY_EMAIL <- prompted, not echoed [unknown]"
case "$OUT" in *"[new]"*) fail "reported [new] without a listing" "$OUT" ;; *) ok "no [new] without a listing" ;; esac
FAKE_LIST_FAIL=1 run "real run with a failing gh secret list stops before prompting" 1 "y\n$EMAIL\n$PASSWORD\n" -- personal "$ULF"
expect_no_log "failing listing: no gh changes"

# --- empty or short DeveloperData
printf '<?xml version="1.0"?><root><License><DeveloperData Value=""/></License></root>\n' > "$WORK/empty.ulf"
run "empty DeveloperData refused" 1 "" -- --dry-run personal "$WORK/empty.ulf"
expect_out "empty DeveloperData message" "has no DeveloperData element with a value"

# --- no terminal; a failure partway through
INPUT_OVERRIDE="$WORK/no-such-tty" run "no terminal: a clear message" 1 "" -- personal "$ULF"
expect_out "no terminal message" "no terminal to prompt on"
FAKE_FAIL_SET=UNITY_PASSWORD run "a failing gh secret set names what was already set" 1 "y\n$EMAIL\n$PASSWORD\n" -- personal "$ULF"
expect_out "partial failure message" "gh secret set UNITY_PASSWORD failed. Already set in this run: UNITY_LICENSE UNITY_EMAIL. Run the helper again"

# --- help ends with the doc reference, not with script lines
run "help" 0 "" -- --help
case "$OUT" in *"set -euo"*|*"set +x"*) fail "help prints script lines" "$OUT" ;; *) ok "help is only the comment block" ;; esac

# --- Ctrl-C at a prompt: the script ends at once (exit 130), nothing is set, and terminal echo is on
# again for the caller. The caller is a non-interactive bash in a real pty that prints `stty -a` afterwards.
if command -v python3 >/dev/null 2>&1; then
  for sh_path in bash /bin/bash; do
    command -v "$sh_path" >/dev/null 2>&1 || continue
    for at in confirm email password; do
      : > "$WORK/gh.log"
      result=$(PATH="$WORK/bin:$PATH" GH_LOG="$WORK/gh.log" SET_UNITY_SECRETS_ULF_CANDIDATES="$ULF" \
        python3 - "$sh_path" "$SCRIPT" "$ULF" "$at" "$EMAIL" "$WORK/caller" <<'PY' 2>&1 || true
import os, re, sys, time, termios, fcntl, select, subprocess
shell, script, ulf, at, email, res = sys.argv[1:7]
master, slave = os.openpty()
def setup():
    os.setsid()
    fcntl.ioctl(slave, termios.TIOCSCTTY, 0)
# The caller writes its findings to files: Linux discards pty output that is pending at a Ctrl-C.
caller = '"$0" "$1" personal "$2"; echo "exit=$?" >"$3"; stty -a >"$3.stty" 2>&1'
env = {k: v for k, v in os.environ.items() if k != "SET_UNITY_SECRETS_INPUT"}
# bash as the caller: it waits for the script and carries on when the script exits 130 by itself (Ubuntu's
# /bin/sh, dash, would die of the same SIGINT before printing anything).
for f in (res, res + ".stty"):
    if os.path.exists(f):
        os.remove(f)
proc = subprocess.Popen(["/bin/bash", "-c", caller, shell, script, ulf, res], stdin=slave, stdout=slave,
                        stderr=slave, preexec_fn=setup, env=env)
buf, read_error = b"", None
def pump(until=None, t=10, until_exit=False):
    global buf, read_error
    end = time.time() + t
    while time.time() < end and not (until and until.encode() in buf) and not (until_exit and proc.poll() is not None):
        r, _, _ = select.select([master], [], [], 0.1)
        if r:
            try:
                buf += os.read(master, 4096)
            except OSError as e:
                read_error = e
                return
steps = {"confirm": [("[y/N]", b"")], "email": [("[y/N]", b"y\n"), ("email:", b"")],
         "password": [("[y/N]", b"y\n"), ("email:", email.encode() + b"\n"), ("password:", b"")]}[at]
for prompt, answer in steps:
    pump(prompt)
    os.write(master, answer)
os.write(master, b"partial")
pump(t=0.5)
os.write(master, b"\x03")
pump(t=10, until_exit=True)
if proc.poll() is None:
    proc.kill()
out = buf.decode(errors="replace")
def slurp(path):
    try:
        with open(path) as fh:
            return fh.read()
    except OSError:
        return ""
code = re.search(r"exit=([0-9]+)", slurp(res))
flag = re.search(r"(?<![\w-])(-?echo)(?![\w])", slurp(res + ".stty"))
print("exit={} echo={} partial_shown={}".format(code.group(1) if code else "none",
      flag.group(1) if flag else "none", "partial" in out))
# Shown only on failure: the caller's status, the last read error and the end of the terminal output.
print("caller_rc={} read_error={!r} tail={!r}".format(proc.returncode, read_error, out[-500:]))
PY
)
      # The confirmation is typed with echo on; the email and password never are.
      expected="exit=130 echo=echo partial_shown=False"; [ "$at" = confirm ] && expected="exit=130 echo=echo"
      case "$result" in
        *"$expected"*) ok "Ctrl-C at the $at prompt under $sh_path: $(printf '%s\n' "$result" | head -1)" ;;
        *) fail "Ctrl-C at the $at prompt under $sh_path" "$result" ;;
      esac
      [ -z "$(cat "$WORK/gh.log")" ] && ok "Ctrl-C at the $at prompt: nothing set" || fail "Ctrl-C at $at: gh changed something"
    done
  done
fi

echo "test-set-unity-secrets: $PASSES passed, $FAILS failed"
[ "$FAILS" = 0 ]
