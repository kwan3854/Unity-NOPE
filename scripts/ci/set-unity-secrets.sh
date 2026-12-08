#!/usr/bin/env bash
{ set +x; } 2>/dev/null  # first: `bash -x`, exported SHELLOPTS=xtrace or a BASH_ENV `set -x` must not trace values
# Set the GitHub Actions secrets that .github/workflows/unity-tests.yml needs (#119).
#
#   scripts/ci/set-unity-secrets.sh [--dry-run] [--yes] [--delete-other] [--repo OWNER/REPO] personal [PATH_TO_ULF]
#   scripts/ci/set-unity-secrets.sh [--dry-run] [--yes] [--delete-other] [--repo OWNER/REPO] serial
#
#   personal  Unity Personal: UNITY_LICENSE (the .ulf file), UNITY_EMAIL, UNITY_PASSWORD.
#             Without PATH_TO_ULF the usual Unity_lic.ulf locations are searched.
#   serial    Unity Plus/Pro: UNITY_SERIAL, UNITY_EMAIL, UNITY_PASSWORD.
#
#   --dry-run Only report what would be set; prompts for nothing and changes nothing.
#   --yes     Do not ask for confirmation before setting (prompts for the values remain).
#   --delete-other
#             Also delete the other license type's secret (UNITY_SERIAL for personal, UNITY_LICENSE for
#             serial) if it exists. Without it the helper asks, even with --yes.
#   --repo    Target repository (default: the current directory's GitHub repository).
#
# Secret values never reach the terminal, a command line or the shell history:
#   - the .ulf is checked with grep -q / a silent XML parse and sent to `gh secret set` on stdin;
#   - email, password and serial are read with `read -s` and sent on stdin through printf (a shell
#     builtin, so they are not in any process's argument list);
#   - nothing is written to disk.
# What this defends against: shell tracing (bash -x, SHELLOPTS=xtrace, BASH_ENV with set -x or a DEBUG
# trap), and an ordinary function named read, printf or gh (from BASH_ENV or `export -f`) that would
# otherwise run instead of the builtin or the gh binary. What it cannot defend against: an environment
# that is hostile on purpose. Whoever controls BASH_ENV or PATH can redefine `unset` or `builtin`, or put
# a fake gh first on PATH; run the helper from a normal login shell.
# See docs/ci-unity.md for how to obtain the .ulf and which secrets each license type needs.
set -euo pipefail
# No tracing of any kind from here on: xtrace is off (line 2), and DEBUG/RETURN traps or function tracing
# inherited through BASH_ENV are cleared. BASH_XTRACEFD only matters while xtrace is on.
trap - DEBUG RETURN ERR
set +o functrace +o errtrace
# Values only pass through read, printf and gh; the checks on them use the keywords [[ ]] and case,
# which no function can replace. A function with one of these names would see the values, so drop it.
unset -f read printf gh
# Backstop, not expected to fire: line 2 has already turned xtrace off. It stays so that a later edit
# that moves or drops line 2 makes the helper refuse to run instead of tracing values.
case $- in *x*) echo "set-unity-secrets: shell tracing is on; refusing to handle secrets" >&2; exit 1 ;; esac

die() { echo "set-unity-secrets: $*" >&2; exit 1; }

DRY_RUN=0 ASSUME_YES=0 DELETE_OTHER=0 REPO="" MODE="" ULF=""
while [ $# -gt 0 ]; do
  case "$1" in
    --dry-run) DRY_RUN=1 ;;
    --yes) ASSUME_YES=1 ;;
    --delete-other) DELETE_OTHER=1 ;;
    --repo) [ $# -ge 2 ] || die "--repo needs OWNER/REPO"; REPO="$2"; shift ;;
    --repo=*) REPO="${1#--repo=}" ;;
    -h|--help) sed -n '/^# Set the GitHub/,/^# See docs/p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    personal|serial) [ -z "$MODE" ] || die "give one mode (personal or serial)"; MODE="$1" ;;
    -*) die "unknown option $1 (see --help)" ;;
    *) [ "$MODE" = "personal" ] && [ -z "$ULF" ] || die "unexpected argument (see --help)"; ULF="$1" ;;
  esac
  shift
done
[ -n "$MODE" ] || die "give a mode: personal [PATH_TO_ULF] or serial (see --help)"

command -v gh >/dev/null 2>&1 || die "the GitHub CLI (gh) is required"
if [ -z "$REPO" ]; then
  REPO=$(gh repo view --json nameWithOwner --jq .nameWithOwner 2>/dev/null) || die "cannot tell the repository; pass --repo OWNER/REPO"
fi

# ------------------------------------------------------------------------------------------ the .ulf
ulf_candidates() {
  # The tests replace the list, so they never look at a real license file.
  if [ -n "${SET_UNITY_SECRETS_ULF_CANDIDATES:-}" ]; then printf '%s\n' "$SET_UNITY_SECRETS_ULF_CANDIDATES"; return; fi
  # GameCI's documented locations (https://game.ci/docs/github/activation#personal-license).
  echo "/Library/Application Support/Unity/Unity_lic.ulf"            # macOS
  echo "$HOME/.local/share/unity3d/Unity/Unity_lic.ulf"              # Linux
  local pd="${PROGRAMDATA:-${ProgramData:-C:\\ProgramData}}"         # Windows (Git Bash, MSYS, Cygwin)
  if command -v cygpath >/dev/null 2>&1; then cygpath -u "$pd\\Unity\\Unity_lic.ulf"; fi
  echo "/c/ProgramData/Unity/Unity_lic.ulf"
}

check_ulf() {
  # Prints nothing from the file. A Personal .ulf is XML with a <License> element and the
  # <DeveloperData Value="..."/> that game-ci/unity-test-runner v4.3.2 (pinned) reads the serial from.
  local f="$1"
  case "$(basename "$f")" in
    UnityEntitlementLicense.xml|*.alf)
      die "$f is not a .ulf. The Unity Licensing Client's entitlement file (UnityEntitlementLicense.xml) and an activation request (.alf) cannot be used as UNITY_LICENSE; see docs/ci-unity.md" ;;
  esac
  [ -f "$f" ] && [ -r "$f" ] || die "cannot read $f"
  local size; size=$(wc -c < "$f" | tr -d ' ')
  [ "$size" -gt 0 ] && [ "$size" -lt 65536 ] || die "$f has $size bytes; a .ulf is a few kilobytes"
  grep -q '<?xml' "$f" || die "$f is not XML (no <?xml declaration)"
  grep -q '<License' "$f" || die "$f has no <License> element; it is not a Unity license file"
  grep -Eq '<DeveloperData Value="[A-Za-z0-9+/=]{8,}"' "$f" \
    || die "$f has no DeveloperData element with a value; game-ci/unity-test-runner cannot read a serial from it"
  if command -v python3 >/dev/null 2>&1; then
    python3 -c 'import sys, xml.etree.ElementTree as ET; ET.parse(sys.argv[1])' "$f" >/dev/null 2>&1 \
      || die "$f is not well-formed XML"
  fi
  ULF_SIZE=$size
}

if [ "$MODE" = "personal" ]; then
  if [ -z "$ULF" ]; then
    while IFS= read -r c; do
      if [ -f "$c" ]; then ULF="$c"; break; fi
    done < <(ulf_candidates)
    [ -n "$ULF" ] || die "no Unity_lic.ulf found in the usual places ($(ulf_candidates | tr '\n' ';' | sed 's/;$//')). Create one in Unity Hub (Preferences > Licenses > Add > Get a free personal license) or pass its path; see docs/ci-unity.md"
  fi
  check_ulf "$ULF"
  NAMES="UNITY_LICENSE UNITY_EMAIL UNITY_PASSWORD"
  OTHER="UNITY_SERIAL"
else
  NAMES="UNITY_SERIAL UNITY_EMAIL UNITY_PASSWORD"
  OTHER="UNITY_LICENSE"
fi

# --------------------------------------------------------------------------------------- the report
LIST_OK=1
EXISTING=$(gh secret list --repo "$REPO" --json name --jq '.[].name' 2>/dev/null) || {
  [ "$DRY_RUN" = 1 ] || die "cannot list the secrets of $REPO (gh auth status; you need admin access)"
  LIST_OK=0 EXISTING=""
  echo "Warning: cannot list the secrets of $REPO (gh auth status; you need admin access). Existing secrets are shown as [unknown]."
}
has_secret() { printf '%s\n' "$EXISTING" | grep -qx "$1"; }

echo "Repository: $REPO"
echo "License type: $MODE"
for n in $NAMES; do
  state=new; has_secret "$n" && state="replaces the existing value"; [ "$LIST_OK" = 1 ] || state=unknown
  case "$n" in
    UNITY_LICENSE) echo "  $n <- contents of $ULF ($ULF_SIZE bytes; checked: XML, <License>, DeveloperData) [$state]" ;;
    UNITY_EMAIL|UNITY_PASSWORD) echo "  $n <- prompted, not echoed [$state]" ;;
    UNITY_SERIAL) echo "  $n <- prompted, not echoed; format XX-XXXX-XXXX-XXXX-XXXX-XXXX [$state]" ;;
  esac
done
if has_secret "$OTHER"; then
  echo "  $OTHER exists and belongs to the other license type (unity-test-runner v4.3.2 uses a serial whenever"
  echo "  UNITY_SERIAL is set). It is deleted only after you confirm, or with --delete-other."
elif [ "$LIST_OK" = 0 ]; then
  echo "  $OTHER: [unknown] whether it exists."
fi

if [ "$DRY_RUN" = 1 ]; then
  echo "Dry run: nothing was prompted, set or deleted."
  exit 0
fi

# Prompts read from the terminal (one descriptor, opened once). SET_UNITY_SECRETS_INPUT replaces it
# in the tests (scripts/ci/test-set-unity-secrets.sh).
INPUT="${SET_UNITY_SECRETS_INPUT:-/dev/tty}"
{ [ -r "$INPUT" ] && : <"$INPUT"; } 2>/dev/null || die "no terminal to prompt on ($INPUT)"
exec 3<"$INPUT"
# read -s turns terminal echo off, and a Ctrl-C that ends the script inside read leaves it off for a
# non-interactive caller (a wrapper script, make). So every read runs in a subshell with the default
# SIGINT action, which Ctrl-C ends at once; this shell's trap then restores echo and exits 130.
restore_echo() { if [ -t 3 ]; then stty echo <&3 2>/dev/null || true; fi; }
trap restore_echo EXIT
trap 'exit 130' INT TERM HUP

read_line() {  # $1 = prompt, $2 = -s for no echo; the line is stored in REPLY_LINE, never printed
  local line
  # Echo goes off before the prompt appears: read -s prints the prompt first, so a fast typist's first
  # characters would still be echoed.
  if [ "${2:-}" = -s ] && [ -t 3 ]; then stty -echo <&3 2>/dev/null || true; fi
  line=$(trap - INT TERM HUP; IFS= read -r ${2:-} -u 3 -p "$1" l || exit 1; printf '%s' "$l") || return 1
  if [ "${2:-}" = -s ]; then restore_echo; echo >&2; fi
  REPLY_LINE="$line"
}

confirm() {  # $1 = question; --yes answers it unless $2 = always-ask
  [ "$ASSUME_YES" = 1 ] && [ "${2:-}" != always-ask ] && return 0
  read_line "$1 [y/N] " || return 1
  case "$REPLY_LINE" in y|Y|yes|YES) return 0 ;; *) return 1 ;; esac
}
confirm "Set these secrets on $REPO?" || die "nothing was changed"

# ----------------------------------------------------------------------------------- prompt and set
prompt_secret() {
  # $1 = label; the value is stored in REPLY_SECRET, never printed.
  read_line "$1: " -s || die "no input for $1"
  [[ -n $REPLY_LINE ]] || die "$1 is empty"
  REPLY_SECRET="$REPLY_LINE" REPLY_LINE=""
}

prompt_secret "Unity account email"
EMAIL="$REPLY_SECRET"
case "$EMAIL" in *@*.*) ;; *) die "that does not look like an email address (value not shown)" ;; esac
prompt_secret "Unity account password"
PASSWORD="$REPLY_SECRET"
if [ "$MODE" = "serial" ]; then
  prompt_secret "Unity serial (XX-XXXX-XXXX-XXXX-XXXX-XXXX)"
  SERIAL="$REPLY_SECRET"
  serial_form='^[A-Z0-9]{2}(-[A-Z0-9]{4}){5}$'
  [[ $SERIAL =~ $serial_form ]] \
    || die "the serial does not have the form XX-XXXX-XXXX-XXXX-XXXX-XXXX (value not shown)"
fi
REPLY_SECRET=""

DONE=""
set_secret() {  # $1 = name; the value arrives on stdin
  if ! gh secret set "$1" --repo "$REPO" >/dev/null; then
    die "gh secret set $1 failed. Already set in this run: ${DONE:-none}. Run the helper again to set all of them."
  fi
  echo "Set $1"
}
if [ "$MODE" = "personal" ]; then
  set_secret UNITY_LICENSE < "$ULF"; DONE="UNITY_LICENSE"
else
  printf '%s' "$SERIAL" | set_secret UNITY_SERIAL; DONE="UNITY_SERIAL"
fi
printf '%s' "$EMAIL" | set_secret UNITY_EMAIL; DONE="$DONE UNITY_EMAIL"
printf '%s' "$PASSWORD" | set_secret UNITY_PASSWORD
EMAIL="" PASSWORD="" SERIAL=""

# Deleting is never implied by --yes: a secret cannot be read back from GitHub (a lost serial has to be
# looked up again on the Unity subscriptions page).
if has_secret "$OTHER"; then
  if [ "$DELETE_OTHER" = 1 ] || confirm "Delete $OTHER (the other license type's secret)?" always-ask; then
    gh secret delete "$OTHER" --repo "$REPO" >/dev/null && echo "Deleted $OTHER"
  else
    echo "Kept $OTHER. unity-test-runner v4.3.2 uses a serial whenever UNITY_SERIAL is set."
  fi
fi

echo "Done. Next: gh workflow run unity-tests.yml --repo $REPO --ref develop (see docs/ci-unity.md, first run)."
if [ "$MODE" = "personal" ]; then
  echo "GameCI recommends signing out of Unity Hub now, so this machine does not keep the Personal seat."
fi
