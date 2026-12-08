#!/usr/bin/env bash
# Set the GitHub Actions secrets that .github/workflows/unity-tests.yml needs (#119).
#
#   scripts/ci/set-unity-secrets.sh [--dry-run] [--yes] [--repo OWNER/REPO] personal [PATH_TO_ULF]
#   scripts/ci/set-unity-secrets.sh [--dry-run] [--yes] [--repo OWNER/REPO] serial
#
#   personal  Unity Personal: UNITY_LICENSE (the .ulf file), UNITY_EMAIL, UNITY_PASSWORD.
#             Without PATH_TO_ULF the usual Unity_lic.ulf locations are searched.
#   serial    Unity Plus/Pro: UNITY_SERIAL, UNITY_EMAIL, UNITY_PASSWORD.
#
#   --dry-run Only report what would be set; prompts for nothing and changes nothing.
#   --yes     Do not ask for confirmation before setting (prompts for the values remain).
#   --repo    Target repository (default: the current directory's GitHub repository).
#
# Secret values never reach the terminal, a command line or the shell history:
#   - the .ulf is checked with grep -q / a silent XML parse and sent to `gh secret set` on stdin;
#   - email, password and serial are read with `read -s` and sent on stdin through printf (a shell
#     builtin, so they are not in any process's argument list);
#   - nothing is written to disk.
# See docs/ci-unity.md for how to obtain the .ulf and which secrets each license type needs.
set -euo pipefail

die() { echo "set-unity-secrets: $*" >&2; exit 1; }

DRY_RUN=0 ASSUME_YES=0 REPO="" MODE="" ULF=""
while [ $# -gt 0 ]; do
  case "$1" in
    --dry-run) DRY_RUN=1 ;;
    --yes) ASSUME_YES=1 ;;
    --repo) [ $# -ge 2 ] || die "--repo needs OWNER/REPO"; REPO="$2"; shift ;;
    --repo=*) REPO="${1#--repo=}" ;;
    -h|--help) sed -n '2,22p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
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
  # GameCI's documented locations (https://game.ci/docs/github/activation#personal-license).
  echo "/Library/Application Support/Unity/Unity_lic.ulf"            # macOS
  echo "$HOME/.local/share/unity3d/Unity/Unity_lic.ulf"              # Linux
  local pd="${PROGRAMDATA:-${ProgramData:-C:\\ProgramData}}"         # Windows (Git Bash, MSYS, Cygwin)
  if command -v cygpath >/dev/null 2>&1; then cygpath -u "$pd\\Unity\\Unity_lic.ulf"; fi
  echo "/c/ProgramData/Unity/Unity_lic.ulf"
}

check_ulf() {
  # Prints nothing from the file. A Personal .ulf is XML with a <License> element and the
  # <DeveloperData Value="..."/> that game-ci/unity-test-runner v4 reads the serial from.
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
  grep -q '<DeveloperData Value="' "$f" || die "$f has no DeveloperData element; game-ci/unity-test-runner cannot read a serial from it"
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
EXISTING=$(gh secret list --repo "$REPO" --json name --jq '.[].name' 2>/dev/null) || {
  [ "$DRY_RUN" = 1 ] || die "cannot list the secrets of $REPO (gh auth status; you need admin access)"
  EXISTING="(unknown: cannot list the secrets of $REPO)"
}
has_secret() { printf '%s\n' "$EXISTING" | grep -qx "$1"; }

echo "Repository: $REPO"
echo "License type: $MODE"
for n in $NAMES; do
  state=new; has_secret "$n" && state="replaces the existing value"
  case "$n" in
    UNITY_LICENSE) echo "  $n <- contents of $ULF ($ULF_SIZE bytes; checked: XML, <License>, DeveloperData) [$state]" ;;
    UNITY_EMAIL|UNITY_PASSWORD) echo "  $n <- prompted, not echoed [$state]" ;;
    UNITY_SERIAL) echo "  $n <- prompted, not echoed; format XX-XXXX-XXXX-XXXX-XXXX-XXXX [$state]" ;;
  esac
done
if has_secret "$OTHER"; then
  echo "  $OTHER exists and belongs to the other license type. unity-test-runner v4 prefers a serial when"
  echo "  UNITY_SERIAL, UNITY_EMAIL and UNITY_PASSWORD are all set; you will be asked whether to delete $OTHER."
fi

if [ "$DRY_RUN" = 1 ]; then
  echo "Dry run: nothing was prompted, set or deleted."
  exit 0
fi

# Prompts read from the terminal (one descriptor, opened once). SET_UNITY_SECRETS_INPUT replaces it
# in the tests (scripts/ci/test-set-unity-secrets.sh).
exec 3<"${SET_UNITY_SECRETS_INPUT:-/dev/tty}" || die "no terminal to prompt on"

confirm() {
  [ "$ASSUME_YES" = 1 ] && return 0
  local answer
  read -r -u 3 -p "$1 [y/N] " answer || return 1
  case "$answer" in y|Y|yes|YES) return 0 ;; *) return 1 ;; esac
}
confirm "Set these secrets on $REPO?" || die "nothing was changed"

# ----------------------------------------------------------------------------------- prompt and set
prompt_secret() {
  # $1 = label; the value is stored in REPLY_SECRET, never printed.
  local v
  IFS= read -r -s -u 3 -p "$1: " v || die "no input for $1"
  echo >&2
  [ -n "$v" ] || die "$1 is empty"
  REPLY_SECRET="$v"
}

prompt_secret "Unity account email"
EMAIL="$REPLY_SECRET"
case "$EMAIL" in *@*.*) ;; *) die "that does not look like an email address (value not shown)" ;; esac
prompt_secret "Unity account password"
PASSWORD="$REPLY_SECRET"
if [ "$MODE" = "serial" ]; then
  prompt_secret "Unity serial (XX-XXXX-XXXX-XXXX-XXXX-XXXX)"
  SERIAL="$REPLY_SECRET"
  printf '%s' "$SERIAL" | grep -Eq '^[A-Z0-9]{2}(-[A-Z0-9]{4}){5}$' \
    || die "the serial does not have the form XX-XXXX-XXXX-XXXX-XXXX-XXXX (value not shown)"
fi
REPLY_SECRET=""

set_secret() {  # $1 = name; the value arrives on stdin
  gh secret set "$1" --repo "$REPO" >/dev/null || die "gh secret set $1 failed"
  echo "Set $1"
}
if [ "$MODE" = "personal" ]; then
  set_secret UNITY_LICENSE < "$ULF"
else
  printf '%s' "$SERIAL" | set_secret UNITY_SERIAL
fi
printf '%s' "$EMAIL" | set_secret UNITY_EMAIL
printf '%s' "$PASSWORD" | set_secret UNITY_PASSWORD
EMAIL="" PASSWORD="" SERIAL=""

if has_secret "$OTHER" && confirm "Delete $OTHER (the other license type's secret)?"; then
  gh secret delete "$OTHER" --repo "$REPO" >/dev/null && echo "Deleted $OTHER"
fi

echo "Done. Next: gh workflow run unity-tests.yml --repo $REPO --ref develop (see docs/ci-unity.md, first run)."
if [ "$MODE" = "personal" ]; then
  echo "GameCI recommends signing out of Unity Hub now, so this Mac does not keep the Personal seat."
fi
