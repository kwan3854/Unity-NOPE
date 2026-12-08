#!/bin/sh
# Shared POSIX helpers for Unity-NOPE runtime test scripts.

NOPE_PROJECT_SETTINGS_BACKUP=""
NOPE_PROJECT_SETTINGS_TARGET=""

resolve_repo_root() {
    _script_dir=$(CDPATH= cd -- "$(dirname -- "$1")" && pwd)
    CDPATH= cd -- "${_script_dir}/.." && pwd
}

require_option_value() {
    _opt="$1"
    _argc="$2"
    if [ "$_argc" -lt 2 ]; then
        echo "Error: option '$_opt' requires a value." >&2
        exit 2
    fi
}

read_project_version() {
    _ver_file="$1/ProjectSettings/ProjectVersion.txt"
    if [ -f "$_ver_file" ]; then
        awk '/^m_EditorVersion:/ { print $2; exit }' "$_ver_file"
    fi
}

_sort_version_paths() {
    # Sort Unity install paths by natural numeric version order (e.g. 7000.0.0a9 < 7000.0.0a23).
    if command -v python3 >/dev/null 2>&1; then
        python3 -c '
import re, sys
lines = [l.rstrip("\n") for l in sys.stdin if l.strip()]
def key(s):
    return [int(p) if p.isdigit() else p for p in re.split(r"(\d+)", s)]
for line in sorted(lines, key=key):
    print(line)
'
    elif sort -V </dev/null >/dev/null 2>&1; then
        sort -V
    else
        sort
    fi
}

_unity_binary_in_dir() {
    _dir="$1"
    if [ -x "$_dir/Unity.app/Contents/MacOS/Unity" ]; then
        printf '%s\n' "$_dir/Unity.app/Contents/MacOS/Unity"
        return 0
    fi
    if [ -x "$_dir/Contents/MacOS/Unity" ]; then
        printf '%s\n' "$_dir/Contents/MacOS/Unity"
        return 0
    fi
    if [ -x "$_dir/Editor/Unity" ]; then
        printf '%s\n' "$_dir/Editor/Unity"
        return 0
    fi
    return 1
}

find_unity_binary() {
    _requested="${1:-}"

    if [ -n "${UNITY_BIN:-}" ]; then
        if [ -x "$UNITY_BIN" ]; then
            printf '%s\n' "$UNITY_BIN"
            return 0
        fi
        echo "Error: UNITY_BIN is set to '$UNITY_BIN' but is not executable." >&2
        return 1
    fi

    # If caller passed an explicit path to a binary or .app bundle.
    if [ -n "$_requested" ]; then
        if [ -x "$_requested" ] && [ -f "$_requested" ]; then
            printf '%s\n' "$_requested"
            return 0
        fi
        if _bin=$(_unity_binary_in_dir "$_requested"); then
            printf '%s\n' "$_bin"
            return 0
        fi
    fi

    # Try unity CLI exact lookup if available.
    if [ -n "$_requested" ] && command -v unity >/dev/null 2>&1; then
        _cli_path=$(unity editors path "$_requested" 2>/dev/null || true)
        if [ -n "$_cli_path" ]; then
            if [ -x "$_cli_path" ] && [ -f "$_cli_path" ]; then
                printf '%s\n' "$_cli_path"
                return 0
            fi
            if _bin=$(_unity_binary_in_dir "$_cli_path"); then
                printf '%s\n' "$_bin"
                return 0
            fi
        fi
    fi

    # Prefer exact version directory match across standard Unity Hub install paths.
    if [ -n "$_requested" ]; then
        for _base in \
            "/Applications/Unity/Hub/Editor" \
            "${HOME}/Unity/Hub/Editor" \
            "/opt/unity"; do
            [ -d "$_base/$_requested" ] || continue
            if _bin=$(_unity_binary_in_dir "$_base/$_requested"); then
                printf '%s\n' "$_bin"
                return 0
            fi
        done
    fi

    # Fallback to prefix match across standard Unity Hub install paths, choosing highest natural version.
    _candidates=""
    for _base in \
        "/Applications/Unity/Hub/Editor" \
        "${HOME}/Unity/Hub/Editor" \
        "/opt/unity"; do
        [ -d "$_base" ] || continue
        if [ -x "$_base/Editor/Unity" ] && [ -z "$_requested" ]; then
            _candidates="${_candidates}${_base}/Editor/Unity
"
        fi
        for _entry in "$_base"/${_requested}*; do
            [ -d "$_entry" ] || continue
            if _bin=$(_unity_binary_in_dir "$_entry"); then
                _candidates="${_candidates}${_bin}
"
            fi
        done
    done

    _best=$(printf '%s' "$_candidates" | _sort_version_paths | tail -n 1)
    if [ -n "$_best" ]; then
        printf '%s\n' "$_best"
        return 0
    fi

    echo "Error: Could not locate Unity Editor matching '${_requested:-<any>}'." >&2
    echo "Set UNITY_BIN=/path/to/Unity or pass --editor <version|path>." >&2
    return 1
}

default_standalone_target() {
    case "$(uname -s)" in
        Darwin) printf '%s\n' "StandaloneOSX" ;;
        Linux)  printf '%s\n' "StandaloneLinux64" ;;
        *)      printf '%s\n' "StandaloneWindows64" ;;
    esac
}

default_player_extension() {
    case "$1" in
        StandaloneOSX)       printf '%s\n' ".app" ;;
        StandaloneWindows64) printf '%s\n' ".exe" ;;
        *)                   printf '%s\n' "" ;;
    esac
}

resolve_player_executable() {
    _build_path="$1"
    _target="$2"

    case "$_target" in
        StandaloneOSX)
            if [ -d "$_build_path/Contents/MacOS" ]; then
                _bin=$(find "$_build_path/Contents/MacOS" -maxdepth 1 -type f -perm -111 | head -n 1)
                if [ -n "$_bin" ]; then
                    printf '%s\n' "$_bin"
                    return 0
                fi
            fi
            ;;
        *)
            if [ -x "$_build_path" ] && [ -f "$_build_path" ]; then
                printf '%s\n' "$_build_path"
                return 0
            fi
            if [ -x "${_build_path}.x86_64" ] && [ -f "${_build_path}.x86_64" ]; then
                printf '%s\n' "${_build_path}.x86_64"
                return 0
            fi
            ;;
    esac

    echo "Error: Built standalone test player executable not found at '$_build_path'." >&2
    return 1
}

restore_project_settings() {
    if [ -n "${NOPE_PROJECT_SETTINGS_BACKUP:-}" ] && [ -f "$NOPE_PROJECT_SETTINGS_BACKUP" ]; then
        if [ -n "${NOPE_PROJECT_SETTINGS_TARGET:-}" ]; then
            cp "$NOPE_PROJECT_SETTINGS_BACKUP" "$NOPE_PROJECT_SETTINGS_TARGET"
        fi
        rm -f "$NOPE_PROJECT_SETTINGS_BACKUP"
        NOPE_PROJECT_SETTINGS_BACKUP=""
    fi
}

backup_project_settings() {
    _project_dir="$1"
    _ps_file="$_project_dir/ProjectSettings/ProjectSettings.asset"

    if [ ! -f "$_ps_file" ]; then
        echo "Error: ProjectSettings.asset not found at '$_ps_file'." >&2
        return 1
    fi

    # Only capture the original file once so nested calls never overwrite the clean backup.
    if [ -z "${NOPE_PROJECT_SETTINGS_BACKUP:-}" ]; then
        NOPE_PROJECT_SETTINGS_TARGET="$_ps_file"
        NOPE_PROJECT_SETTINGS_BACKUP=$(mktemp "${TMPDIR:-/tmp}/nope-projectsettings.XXXXXX")
        cp "$_ps_file" "$NOPE_PROJECT_SETTINGS_BACKUP"
        trap 'restore_project_settings' EXIT
        trap 'restore_project_settings; exit 130' INT
        trap 'restore_project_settings; exit 143' TERM
    fi
}

apply_standalone_defines() {
    _project_dir="$1"
    _new_defines="$2"
    _ps_file="$_project_dir/ProjectSettings/ProjectSettings.asset"

    backup_project_settings "$_project_dir"

    _tmp_out=$(mktemp "${TMPDIR:-/tmp}/nope-projectsettings-out.XXXXXX")
    awk -v new_def="$_new_defines" '
        BEGIN { in_defines = 0; replaced = 0 }
        /^[[:space:]]*scriptingDefineSymbols:[[:space:]]*$/ {
            in_defines = 1
            print
            next
        }
        in_defines == 1 && /^[[:space:]]*Standalone:/ {
            if (new_def == "" || new_def == "NONE") {
                print "    Standalone: "
            } else {
                print "    Standalone: " new_def
            }
            replaced = 1
            in_defines = 0
            next
        }
        in_defines == 1 && /^  [^ ]/ {
            if (replaced == 0) {
                if (new_def == "" || new_def == "NONE") {
                    print "    Standalone: "
                } else {
                    print "    Standalone: " new_def
                }
                replaced = 1
            }
            in_defines = 0
        }
        { print }
    ' "$_ps_file" > "$_tmp_out"
    mv "$_tmp_out" "$_ps_file"
    echo "[NOPE] Temporarily set Standalone scripting defines to: ${_new_defines:-<empty>}"
}

parse_and_check_nunit_xml() {
    _xml="$1"
    _label="$2"
    _allow_zero="${3:-0}"

    if [ ! -f "$_xml" ]; then
        echo "[NOPE] FAIL ($_label): NUnit XML not found at $_xml" >&2
        return 3
    fi

    _header=$(awk '/<test-run[[:space:]]/ { print; exit }' "$_xml")
    if [ -z "$_header" ]; then
        echo "[NOPE] FAIL ($_label): Invalid NUnit XML (missing <test-run>) at $_xml" >&2
        return 3
    fi

    _extract() {
        printf '%s\n' "$_header" | sed -n "s/.* $1=\"\([^\"]*\)\".*/\1/p"
    }

    _result=$(_extract "result")
    _total=$(_extract "total")
    _passed=$(_extract "passed")
    _failed=$(_extract "failed")
    _skipped=$(_extract "skipped")
    _inconclusive=$(_extract "inconclusive")
    _duration=$(_extract "duration")

    _total="${_total:-0}"
    _passed="${_passed:-0}"
    _failed="${_failed:-0}"
    _skipped="${_skipped:-0}"
    _inconclusive="${_inconclusive:-0}"

    echo "[NOPE] $_label: result=${_result:-Unknown} total=$_total passed=$_passed failed=$_failed skipped=$_skipped inconclusive=$_inconclusive duration=${_duration:-0}s"
    echo "[NOPE] Results XML: $_xml"

    _is_failed=0
    if [ "$_failed" -gt 0 ] 2>/dev/null; then
        _is_failed=1
    else
        case "${_result:-}" in
            Failed*) _is_failed=1 ;;
        esac
    fi

    if [ "$_is_failed" = "1" ]; then
        echo "[NOPE] Failing test cases:" >&2
        awk '/<test-case[^>]*result="Failed"/ { print "  " $0 }' "$_xml" | head -n 30 >&2
        return 2
    fi

    if [ "$_total" -eq 0 ] 2>/dev/null && [ "$_allow_zero" != "1" ]; then
        echo "[NOPE] FAIL ($_label): 0 tests executed." >&2
        return 3
    fi

    return 0
}
