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
  "secret list") printf '%s' "${FAKE_EXISTING:-}" | tr ' ' '\n' ;;
  "secret set") printf 'set %s stdin=%s args=%s\n' "$3" "$(shasum -a 256 | cut -c1-16)" "$*" >> "$GH_LOG" ;;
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
  OUT=$(PATH="$WORK/bin:$PATH" GH_LOG="$WORK/gh.log" SET_UNITY_SECRETS_INPUT="$WORK/input" HOME="$WORK/home" \
        "$SCRIPT" "$@" 2>&1)
  CODE=$?
  set -e
  LOG=$(cat "$WORK/gh.log")
  local leak=""
  for s in "$EMAIL" "$PASSWORD" "$SERIAL" "$LICENSE_MARK"; do
    case "$OUT$LOG" in *"$s"*) leak="$leak $s" ;; esac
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

# --- discovery in the documented Linux location (skipped where a real macOS one exists)
if [ ! -e "/Library/Application Support/Unity/Unity_lic.ulf" ]; then
  mkdir -p "$WORK/home/.local/share/unity3d/Unity"
  cp "$ULF" "$WORK/home/.local/share/unity3d/Unity/Unity_lic.ulf"
  run "finds ~/.local/share/unity3d/Unity/Unity_lic.ulf" 0 "" -- --dry-run personal
  expect_out "discovered path reported" "$WORK/home/.local/share/unity3d/Unity/Unity_lic.ulf"
  rm -rf "$WORK/home/.local"
  run "no .ulf anywhere: refused with the Hub hint" 1 "" -- --dry-run personal
  expect_out "Hub hint" "Get a free personal license"
fi

echo "test-set-unity-secrets: $PASSES passed, $FAILS failed"
[ "$FAILS" = 0 ]
