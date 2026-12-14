#!/bin/sh
# Shared POSIX helpers for Unity-NOPE runtime test scripts.

NOPE_PROJECT_SETTINGS_BACKUP=""
NOPE_PROJECT_SETTINGS_TARGET=""
NOPE_CLEANUP_PROJECT_DIR=""
NOPE_HAD_RESOURCES_DIR="1"
NOPE_ACTIVE_PLAYER_PID=""
NOPE_ACTIVE_WATCHDOG_PID=""
NOPE_TRAPS_INSTALLED="0"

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

validate_timeout() {
    _val="$1"
    case "$_val" in
        ''|*[!0-9]*)
            echo "Error: --timeout must be a non-negative integer (seconds), got '$_val'." >&2
            exit 2
            ;;
    esac
}

read_project_version() {
    _ver_file="$1/ProjectSettings/ProjectVersion.txt"
    if [ -f "$_ver_file" ]; then
        awk '/^m_EditorVersion:/ { print $2; exit }' "$_ver_file"
    fi
}

detect_unity_version() {
    _unity_exe="$1"
    _plist="$(dirname -- "$_unity_exe")/../Info.plist"
    if [ -f "$_plist" ] && command -v plutil >/dev/null 2>&1; then
        _ver=$(plutil -extract CFBundleVersion raw "$_plist" 2>/dev/null || true)
        if [ -n "$_ver" ]; then
            printf '%s\n' "$_ver"
            return 0
        fi
    fi

    # Fallback: extract standard Unity version token (e.g. 6000.0.85f2, 7000.0.0a23) from path.
    _path_ver=$(printf '%s\n' "$_unity_exe" | sed -nE 's|.*/([0-9]+\.[0-9]+\.[0-9]+[abfp][0-9]+)/.*|\1|p')
    if [ -n "$_path_ver" ]; then
        printf '%s\n' "$_path_ver"
        return 0
    fi

    return 1
}

normalize_backend_name() {
    case "$(printf '%s' "$1" | tr '[:upper:]' '[:lower:]')" in
        mono|mono2x) printf '%s\n' "Mono" ;;
        il2cpp)      printf '%s\n' "IL2CPP" ;;
        coreclr)     printf '%s\n' "CoreCLR" ;;
        *)           printf '%s\n' "$1" ;;
    esac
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

stop_active_player() {
    if [ -n "${NOPE_ACTIVE_WATCHDOG_PID:-}" ]; then
        kill -TERM "$NOPE_ACTIVE_WATCHDOG_PID" 2>/dev/null || true
        wait "$NOPE_ACTIVE_WATCHDOG_PID" 2>/dev/null || true
        NOPE_ACTIVE_WATCHDOG_PID=""
    fi

    if [ -n "${NOPE_ACTIVE_PLAYER_PID:-}" ]; then
        if kill -0 "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null; then
            kill -TERM "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null || true
            _tries=0
            while kill -0 "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null && [ "$_tries" -lt 10 ]; do
                sleep 0.2 2>/dev/null || sleep 1
                _tries=$((_tries + 1))
            done
            if kill -0 "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null; then
                kill -KILL "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null || true
            fi
        fi
        wait "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null || true
        NOPE_ACTIVE_PLAYER_PID=""
    fi
}

restore_project_settings() {
    if [ -n "${NOPE_PROJECT_SETTINGS_BACKUP:-}" ] && [ -f "$NOPE_PROJECT_SETTINGS_BACKUP" ]; then
        if [ -n "${NOPE_PROJECT_SETTINGS_TARGET:-}" ]; then
            cp "$NOPE_PROJECT_SETTINGS_BACKUP" "$NOPE_PROJECT_SETTINGS_TARGET"
        fi
        rm -f "$NOPE_PROJECT_SETTINGS_BACKUP"
        NOPE_PROJECT_SETTINGS_BACKUP=""
    fi

    # Clean up temporary UTF build artifacts if Unity was killed mid-build (e.g. SIGKILL / SIGINT).
    if [ -n "${NOPE_CLEANUP_PROJECT_DIR:-}" ] && [ -d "$NOPE_CLEANUP_PROJECT_DIR/Assets" ]; then
        rm -f "$NOPE_CLEANUP_PROJECT_DIR"/Assets/InitTestScene*.unity \
              "$NOPE_CLEANUP_PROJECT_DIR"/Assets/InitTestScene*.unity.meta
        if [ "${NOPE_HAD_RESOURCES_DIR:-1}" = "0" ]; then
            rm -rf "$NOPE_CLEANUP_PROJECT_DIR/Assets/Resources" \
                   "$NOPE_CLEANUP_PROJECT_DIR/Assets/Resources.meta"
        fi
    fi
}

restore_package_manifest() {
    if [ -n "${NOPE_MANIFEST_BACKUP:-}" ] && [ -f "$NOPE_MANIFEST_BACKUP" ]; then
        cp "$NOPE_MANIFEST_BACKUP" "$NOPE_MANIFEST_TARGET"
        rm -f "$NOPE_MANIFEST_BACKUP"
        NOPE_MANIFEST_BACKUP=""
    fi
    if [ -n "${NOPE_PACKAGES_LOCK_BACKUP:-}" ] && [ -f "$NOPE_PACKAGES_LOCK_BACKUP" ]; then
        cp "$NOPE_PACKAGES_LOCK_BACKUP" "$NOPE_PACKAGES_LOCK_TARGET"
        rm -f "$NOPE_PACKAGES_LOCK_BACKUP"
        NOPE_PACKAGES_LOCK_BACKUP=""
    fi
}

cleanup_all() {
    stop_active_player
    restore_project_settings
    restore_package_manifest
}

register_cleanup_traps() {
    if [ "${NOPE_TRAPS_INSTALLED:-0}" = "0" ]; then
        NOPE_TRAPS_INSTALLED="1"
        trap 'cleanup_all' EXIT
        trap 'cleanup_all; exit 130' INT
        trap 'cleanup_all; exit 143' TERM
    fi
}

backup_project_settings() {
    _project_dir="$1"
    _ps_file="$_project_dir/ProjectSettings/ProjectSettings.asset"

    if [ ! -f "$_ps_file" ]; then
        echo "Error: ProjectSettings.asset not found at '$_ps_file'." >&2
        return 1
    fi

    # Only capture the original state once so nested calls never overwrite the clean backup.
    if [ -z "${NOPE_PROJECT_SETTINGS_BACKUP:-}" ]; then
        NOPE_CLEANUP_PROJECT_DIR="$_project_dir"
        if [ -d "$_project_dir/Assets/Resources" ]; then
            NOPE_HAD_RESOURCES_DIR="1"
        else
            NOPE_HAD_RESOURCES_DIR="0"
        fi
        NOPE_PROJECT_SETTINGS_TARGET="$_ps_file"
        NOPE_PROJECT_SETTINGS_BACKUP=$(mktemp "${TMPDIR:-/tmp}/nope-projectsettings.XXXXXX")
        cp "$_ps_file" "$NOPE_PROJECT_SETTINGS_BACKUP"
        register_cleanup_traps
    fi
}

# Takes one package out of Packages/manifest.json for this run; the cleanup puts the manifest and the lock file
# back. Used for the non-development player: with test assemblies it does not compile with
# com.unity.inputsystem 1.20.0, whose test hooks need a development build (test-architecture.md, section 8).
remove_package_for_this_run() {
    _project_dir="$1"
    _package="$2"
    _manifest="$_project_dir/Packages/manifest.json"
    _lock="$_project_dir/Packages/packages-lock.json"

    if [ ! -f "$_manifest" ]; then
        echo "Error: manifest not found at '$_manifest'." >&2
        return 1
    fi
    if ! grep -qF "\"$_package\"" "$_manifest"; then
        return 0
    fi

    if [ -z "${NOPE_MANIFEST_BACKUP:-}" ]; then
        NOPE_MANIFEST_TARGET="$_manifest"
        NOPE_MANIFEST_BACKUP=$(mktemp "${TMPDIR:-/tmp}/nope-manifest.XXXXXX")
        cp "$_manifest" "$NOPE_MANIFEST_BACKUP"
        if [ -f "$_lock" ]; then
            NOPE_PACKAGES_LOCK_TARGET="$_lock"
            NOPE_PACKAGES_LOCK_BACKUP=$(mktemp "${TMPDIR:-/tmp}/nope-packages-lock.XXXXXX")
            cp "$_lock" "$NOPE_PACKAGES_LOCK_BACKUP"
        fi
        register_cleanup_traps
    fi

    # One dependency per line, and not the last one of the object: removing the line keeps the JSON valid.
    # The line is taken out of the manifest as it is now, so a second package in the same run keeps the first
    # removal, and the name is compared as text, not as a pattern.
    _manifest_out=$(mktemp "${TMPDIR:-/tmp}/nope-manifest-out.XXXXXX")
    awk -v key="\"$_package\"" '
        {
            line = $0
            sub(/^[[:space:]]+/, "", line)
            if (index(line, key) == 1 && substr(line, length(key) + 1) ~ /^[[:space:]]*:.*,[[:space:]]*$/) next
            print
        }' "$_manifest" > "$_manifest_out"
    cp "$_manifest_out" "$_manifest"
    rm -f "$_manifest_out"
    if grep -qF "\"$_package\"" "$_manifest"; then
        echo "Error: could not take '$_package' out of '$_manifest'." >&2
        return 1
    fi
    echo "[NOPE] Temporarily removed $_package from Packages/manifest.json"
}

# A run that compiles C# without optimizations on purpose (--debug-code) says so to the tests with the define
# NOPE_DEBUG_CODE, as the debug job of CI does: on Unity Mono the allocation cases check their debug C#
# expectations (On.MonoDebug, #162). Without the define they fail on unoptimized code (docs/testing/README.md,
# "The allocation suite"). The define goes into the additional compiler arguments of the Standalone target for
# this run; the cleanup restores the file.
declare_debug_code() {
    _project_dir="$1"
    _ps_file="$_project_dir/ProjectSettings/ProjectSettings.asset"
    _tool="$REPO_ROOT/.github/scripts/unity_compiler_arguments.py"

    if ! command -v python3 >/dev/null 2>&1; then
        echo "Error: --debug-code needs python3 (for $_tool)." >&2
        return 1
    fi
    backup_project_settings "$_project_dir"
    python3 -B "$_tool" --project-settings "$_ps_file" --target Standalone --add=-define:NOPE_DEBUG_CODE
}

apply_standalone_defines() {
    _project_dir="$1"
    _new_defines="$2"
    _ps_file="$_project_dir/ProjectSettings/ProjectSettings.asset"

    backup_project_settings "$_project_dir"

    _tmp_out=$(mktemp "${TMPDIR:-/tmp}/nope-projectsettings-out.XXXXXX")
    _awk_rc=0
    awk -v new_def="$_new_defines" '
        function emit_standalone() {
            if (new_def == "" || new_def == "NONE") {
                print "    Standalone: "
            } else {
                print "    Standalone: " new_def
            }
        }
        BEGIN { in_defines = 0; replaced = 0 }
        /^[[:space:]]*scriptingDefineSymbols:[[:space:]]*\{\}[[:space:]]*$/ {
            print "  scriptingDefineSymbols:"
            emit_standalone()
            replaced = 1
            next
        }
        /^[[:space:]]*scriptingDefineSymbols:[[:space:]]*$/ {
            in_defines = 1
            print
            next
        }
        in_defines == 1 && /^[[:space:]]*Standalone:/ {
            emit_standalone()
            replaced = 1
            in_defines = 0
            next
        }
        in_defines == 1 && /^  [^ ]/ {
            if (replaced == 0) {
                emit_standalone()
                replaced = 1
            }
            in_defines = 0
        }
        { print }
        END {
            if (in_defines == 1 && replaced == 0) {
                emit_standalone()
                replaced = 1
            }
            if (replaced == 0) {
                exit 1
            }
        }
    ' "$_ps_file" > "$_tmp_out" || _awk_rc=$?

    if [ "$_awk_rc" -ne 0 ]; then
        rm -f "$_tmp_out"
        echo "Error: Failed to locate scriptingDefineSymbols in '$_ps_file'." >&2
        return 1
    fi

    mv "$_tmp_out" "$_ps_file"
    echo "[NOPE] Temporarily set Standalone scripting defines to: ${_new_defines:-<empty>}"
}

run_player_with_timeout() {
    _timeout_sec="$1"
    _stdout_log="$2"
    shift 2

    validate_timeout "$_timeout_sec"
    register_cleanup_traps

    _timeout_flag=$(mktemp "${TMPDIR:-/tmp}/nope-timeout.XXXXXX")
    rm -f "$_timeout_flag"

    "$@" >"$_stdout_log" 2>&1 &
    NOPE_ACTIVE_PLAYER_PID=$!

    NOPE_ACTIVE_WATCHDOG_PID=""
    if [ "$_timeout_sec" -gt 0 ]; then
        (
            _sleep_pid=""
            trap 'if [ -n "$_sleep_pid" ]; then kill "$_sleep_pid" 2>/dev/null || true; fi; exit 0' TERM INT
            sleep "$_timeout_sec" &
            _sleep_pid=$!
            wait "$_sleep_pid" 2>/dev/null || true
            _sleep_pid=""
            if kill -0 "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null; then
                : > "$_timeout_flag"
                kill -TERM "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null || true
                sleep 3 &
                _sleep_pid=$!
                wait "$_sleep_pid" 2>/dev/null || true
                _sleep_pid=""
                if kill -0 "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null; then
                    kill -KILL "$NOPE_ACTIVE_PLAYER_PID" 2>/dev/null || true
                fi
            fi
        ) >/dev/null 2>&1 &
        NOPE_ACTIVE_WATCHDOG_PID=$!
    fi

    _rc=0
    wait "$NOPE_ACTIVE_PLAYER_PID" || _rc=$?
    NOPE_ACTIVE_PLAYER_PID=""

    if [ -n "$NOPE_ACTIVE_WATCHDOG_PID" ]; then
        kill -TERM "$NOPE_ACTIVE_WATCHDOG_PID" 2>/dev/null || true
        wait "$NOPE_ACTIVE_WATCHDOG_PID" 2>/dev/null || true
        NOPE_ACTIVE_WATCHDOG_PID=""
    fi

    if [ -f "$_timeout_flag" ]; then
        rm -f "$_timeout_flag"
        echo "[NOPE] FAIL: Standalone player timed out after ${_timeout_sec}s (see $_stdout_log)." >&2
        return 124
    fi

    rm -f "$_timeout_flag"
    return "$_rc"
}

_read_xml_clr_version() {
    _xml="$1"
    if [ -f "$_xml" ]; then
        _hdr=$(awk '/<test-run[[:space:]]/ { print; exit }' "$_xml")
        printf '%s\n' "$_hdr" | sed -n 's/.* clr-version="\([^"]*\)".*/\1/p'
    fi
}

verify_mono_editor_run() {
    _xml="$1"
    _editor_log="$2"

    if [ -f "$_xml" ]; then
        _clr=$(_read_xml_clr_version "$_xml")
        case "${_clr:-}" in
            4.0.30319.*)
                return 0
                ;;
            '')
                echo "[NOPE] FAIL (Mono): Results XML '$_xml' is missing clr-version; cannot confirm Mono runtime." >&2
                return 3
                ;;
            *)
                echo "[NOPE] FAIL (Mono): Results XML reports clr-version='$_clr' (expected Mono 4.0.30319.*)." >&2
                return 3
                ;;
        esac
    fi

    # If XML was not produced (e.g. compile error), still catch an accidental CoreCLR editor.
    if [ -f "$_editor_log" ] && grep -q "Initialize CoreCLR" "$_editor_log"; then
        echo "[NOPE] FAIL (Mono): Editor log '$_editor_log' indicates CoreCLR (Unity 7), not Mono." >&2
        return 3
    fi

    return 0
}

verify_coreclr_editor_run() {
    _xml="$1"
    _editor_log="$2"

    # Primary check: NUnit XML clr-version (CoreCLR reports .NET 5+/8+/10+; Mono reports 4.0.30319.*).
    if [ -f "$_xml" ]; then
        _clr=$(_read_xml_clr_version "$_xml")
        case "${_clr:-}" in
            4.0.30319.*)
                echo "[NOPE] FAIL (Unity7/CoreCLR): Results XML reports Mono CLR version '$_clr' instead of CoreCLR." >&2
                return 3
                ;;
            [5-9].*|[1-9][0-9].*)
                return 0
                ;;
        esac
    fi

    # Fallback check when XML is absent or clr-version is missing/unrecognized.
    if [ ! -f "$_editor_log" ] || ! grep -q "Initialize CoreCLR" "$_editor_log"; then
        echo "[NOPE] FAIL (Unity7/CoreCLR): Could not confirm CoreCLR from XML clr-version or editor log '$_editor_log'." >&2
        return 3
    fi

    return 0
}

parse_and_check_nunit_xml() {
    _xml="$1"
    _label="$2"
    _allow_zero="${3:-0}"
    _expected_backend="${4:-}"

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
    _actual_backend=$(_extract "scripting-backend")
    _framework=$(_extract "runtime-framework")

    _total="${_total:-0}"
    _passed="${_passed:-0}"
    _failed="${_failed:-0}"
    _skipped="${_skipped:-0}"
    _inconclusive="${_inconclusive:-0}"

    if [ -n "$_actual_backend" ]; then
        echo "[NOPE] $_label: backend=$_actual_backend framework=\"${_framework:-unknown}\" result=${_result:-Unknown} total=$_total passed=$_passed failed=$_failed skipped=$_skipped inconclusive=$_inconclusive duration=${_duration:-0}s"
    else
        echo "[NOPE] $_label: result=${_result:-Unknown} total=$_total passed=$_passed failed=$_failed skipped=$_skipped inconclusive=$_inconclusive duration=${_duration:-0}s"
    fi
    echo "[NOPE] Results XML: $_xml"

    if [ -n "$_expected_backend" ]; then
        _norm_expected=$(normalize_backend_name "$_expected_backend")
        _norm_actual=$(normalize_backend_name "${_actual_backend:-}")
        if [ -z "$_norm_actual" ] || [ "$_norm_actual" != "$_norm_expected" ]; then
            echo "[NOPE] FAIL ($_label): Runtime backend mismatch (expected '$_norm_expected', XML reported '${_actual_backend:-<missing>}')." >&2
            return 3
        fi
    fi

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
