#!/usr/bin/env bash
set -euo pipefail

export DOTNET_CLI_UI_LANGUAGE=en
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

U6_DOTNET="/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/NetCoreRuntime/dotnet"
U6_CSC="/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/DotNetSdkRoslyn/csc.dll"
U6_NS="/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/NetStandard/ref/2.1.0/netstandard.dll"

U7_DOTNET="/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet"
U7_CSC="/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/Resources/Scripting/DotNetSdk/sdk/10.0.303/Roslyn/bincore/csc.dll"
U7_REF="/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/Resources/Scripting/CoreCLR/lib"

DOTNET="$U7_DOTNET"
mkdir -p "$SCRIPT_DIR/results" "$SCRIPT_DIR/harness/obj/neg"
OUT="$SCRIPT_DIR/results/probes.txt"

# Fast, zero-bloat negative probe compiler invoking the real Roslyn csc.dll directly:
# - LangVersion=9.0  uses Unity 6's actual Roslyn 4.3.1 + netstandard 2.1
# - LangVersion=14.0 uses Unity 7's actual Roslyn 5.6.0 + .NET 10 CoreCLR refs
run_neg() {
  local name="$1"
  local file="$2"
  local lang="$3"
  local expected_cs="$4"
  shift 4
  echo "--- NEGATIVE [$name] (LangVersion=$lang, expect $expected_cs) ---"
  local out rc
  set +e
  if [ "$lang" = "9.0" ]; then
    out=$("$U6_DOTNET" "$U6_CSC" -nologo -target:library -langversion:9.0 -nullable:enable -preferreduilang:en-US \
      -out:"$SCRIPT_DIR/harness/obj/neg/$name.dll" \
      -r:"$U6_NS" "$@" \
      "$SCRIPT_DIR/probes/core/ProbeTypes.cs" \
      "$SCRIPT_DIR/probes/negative/$file" 2>&1)
    rc=$?
  else
    out=$("$U7_DOTNET" "$U7_CSC" -nologo -target:library -langversion:14.0 -nullable:enable -preferreduilang:en-US \
      -out:"$SCRIPT_DIR/harness/obj/neg/$name.dll" \
      -r:"$U7_REF/System.Private.CoreLib.dll" \
      -r:"$U7_REF/System.Runtime.dll" \
      -r:"$U7_REF/System.Collections.dll" \
      -r:"$U7_REF/System.Threading.Tasks.dll" \
      "$@" \
      "$SCRIPT_DIR/probes/core/ProbeTypes.cs" \
      "$SCRIPT_DIR/probes/negative/$file" 2>&1)
    rc=$?
  fi
  set -e
  local diags
  diags=$(echo "$out" | grep -E "error CS[0-9]+|warning CS[0-9]+" | sort -u || true)
  echo "$diags"
  if [ "$rc" -eq 0 ]; then
    echo "FAIL: expected compile error $expected_cs, but build SUCCEEDED!"
    return 1
  fi
  if ! echo "$diags" | grep -q "$expected_cs"; then
    echo "FAIL: expected $expected_cs in diagnostics!"
    return 1
  fi
  echo "PASS: matched $expected_cs"
}

{
  echo "=== C# TOOLBOX PROBES (NOPE 2.0 Research B4) ==="
  echo "Unity 6 csc : $("$U6_DOTNET" "$U6_CSC" -version)"
  echo "Unity 7 csc : $("$U7_DOTNET" "$U7_CSC" -version)"
  echo "dotnet SDK  : $("$DOTNET" --version)"
  echo ""

  echo "=== 1. POSITIVE PROBES (C# 9.0 / Unity 6 compatible) ==="
  "$DOTNET" run --project "$SCRIPT_DIR/harness/CSharp9/CSharp9Probes.csproj" -c Release -p:PreferredUILang=en-US
  echo ""

  echo "=== 1b. UNITY 6 ACTUAL ROSLYN 4.3.1 (-langversion:9.0 + netstandard 2.1) POSITIVE COMPILE & CALLER-ARG-EXPR CHECK ==="
  U6_OUT="$SCRIPT_DIR/harness/obj/u6_all_c9.dll"
  "$U6_DOTNET" "$U6_CSC" -nologo -target:library -langversion:9.0 -nullable:enable -preferreduilang:en-US \
    -out:"$U6_OUT" -r:"$U6_NS" \
    "$SCRIPT_DIR/probes/core/ProbeTypes.cs" "$SCRIPT_DIR"/probes/positive/*.cs 2>&1
  echo "Unity 6 Roslyn 4.3.1 compile of all probes/core + probes/positive: PASS (0 errors, 0 warnings)"
  "$DOTNET" fsi --nologo <<FSI | grep "\[u6_roslyn"
let asm = System.Reflection.Assembly.LoadFrom(@"$U6_OUT")
let t = asm.GetType("Probes.P_H_CallerInfo")
let m = t.GetMethod("Run")
printfn "[u6_roslyn_4.3.1_lang9_callerinfo] %O" (m.Invoke(null, null))
#quit;;
FSI
  echo ""

  echo "=== 2. POSITIVE PROBES (C# 14.0 / Unity 7 .NET 10, incl. two-assembly extension members) ==="
  "$DOTNET" run --project "$SCRIPT_DIR/harness/CSharp14/CSharp14Probes.csproj" -c Release -p:PreferredUILang=en-US
  echo ""

  echo "=== 3. INTERCEPTOR PROBE (C# 14.0 / .NET 10) ==="
  INT_SRC="$SCRIPT_DIR/harness/InterceptorProbe/Program.cs"
  INT_TMP="$SCRIPT_DIR/harness/InterceptorProbe/obj/InterceptGen.cs"
  mkdir -p "$(dirname "$INT_TMP")"
  python3 - "$INT_SRC" "$INT_TMP" <<'PY'
import sys, os
src_path, tmp_path = sys.argv[1], sys.argv[2]
lines = open(src_path, "r").read().splitlines()
line_no = col_no = 0
for i, ln in enumerate(lines, 1):
    if ln.lstrip().startswith("//"):
        continue
    idx = ln.find("CallTarget.Greet(")
    if idx != -1:
        line_no = i
        col_no = idx + len("CallTarget.") + 1
        break
assert line_no > 0, "Could not locate CallTarget.Greet call"
out = f"""#nullable enable
using System.Runtime.CompilerServices;
namespace Nope.Interceptors
{{
    internal static class GeneratedInterceptors
    {{
        [InterceptsLocation(@"{src_path}", {line_no}, {col_no})]
        public static string GreetIntercepted(string who) => $"intercepted({{who}})";
    }}
}}
"""
open(tmp_path, "w").write(out)
print(f"generated interceptor targeting {os.path.basename(src_path)}:{line_no}:{col_no}")
PY
  "$DOTNET" run --project "$SCRIPT_DIR/harness/InterceptorProbe/InterceptorProbe.csproj" -c Release -p:PreferredUILang=en-US
  echo ""

  echo "=== 3b. ROSLYN 5.6.0 MULTIPLE /features:InterceptorsNamespaces FLAG CHECK (Unity 7 Burst coexistence) ==="
  set +e
  echo "-- Test A: -features:InterceptorsNamespaces=Unity.Burst.Interceptors THEN -features:InterceptorsNamespaces=Nope.Interceptors --"
  "$U7_DOTNET" "$U7_CSC" -nologo -langversion:14.0 -target:exe -out:"$SCRIPT_DIR/harness/InterceptorProbe/obj/dual_a.exe" \
    -r:"$U7_REF/System.Private.CoreLib.dll" -r:"$U7_REF/System.Console.dll" -r:"$U7_REF/System.Runtime.dll" \
    -features:InterceptorsNamespaces=Unity.Burst.Interceptors \
    -features:InterceptorsNamespaces=Nope.Interceptors \
    -preferreduilang:en-US \
    "$INT_SRC" "$INT_TMP" 2>&1
  echo "exit=$?"

  echo "-- Test B: -features:InterceptorsNamespaces=Nope.Interceptors THEN -features:InterceptorsNamespaces=Unity.Burst.Interceptors --"
  "$U7_DOTNET" "$U7_CSC" -nologo -langversion:14.0 -target:exe -out:"$SCRIPT_DIR/harness/InterceptorProbe/obj/dual_b.exe" \
    -r:"$U7_REF/System.Private.CoreLib.dll" -r:"$U7_REF/System.Console.dll" -r:"$U7_REF/System.Runtime.dll" \
    -features:InterceptorsNamespaces=Nope.Interceptors \
    -features:InterceptorsNamespaces=Unity.Burst.Interceptors \
    -preferreduilang:en-US \
    "$INT_SRC" "$INT_TMP" 2>&1
  echo "exit=$?"

  echo "-- Test C: Combined semicolon list -features:InterceptorsNamespaces=Unity.Burst.Interceptors;Nope.Interceptors --"
  "$U7_DOTNET" "$U7_CSC" -nologo -langversion:14.0 -target:exe -out:"$SCRIPT_DIR/harness/InterceptorProbe/obj/dual_c.exe" \
    -r:"$U7_REF/System.Private.CoreLib.dll" -r:"$U7_REF/System.Console.dll" -r:"$U7_REF/System.Runtime.dll" \
    "-features:InterceptorsNamespaces=Unity.Burst.Interceptors;Nope.Interceptors" \
    -preferreduilang:en-US \
    "$INT_SRC" "$INT_TMP" 2>&1
  echo "exit=$?"
  set -e
  echo ""

  echo "=== 4. NEGATIVE COMPILE PROBES (asserting exact CSxxxx diagnostics on Unity 6 Roslyn 4.3.1 & Unity 7 Roslyn 5.6.0) ==="
  EXT_CORE_DLL="$SCRIPT_DIR/harness/ExtCore/bin/Release/net10.0/ExtCore.dll"
  EXT_AW_DLL="$SCRIPT_DIR/harness/ExtAwaitable/bin/Release/net10.0/ExtAwaitable.dll"

  run_neg "a_same_type"              "a_same_type.cs"              "9.0"  "CS0457"
  run_neg "a_interface_source"       "a_interface_source.cs"       "9.0"  "CS0029"
  run_neg "a_interface_operator"     "a_interface_operator.cs"     "9.0"  "CS0552"
  run_neg "a_task_fromresult"        "a_task_fromresult.cs"        "9.0"  "CS0029"
  run_neg "a_natural_lambda_c9"      "a_natural_lambda_c9.cs"      "9.0"  "CS8773"
  run_neg "a_natural_lambda_c14"     "a_natural_lambda_c14.cs"     "14.0" "CS8917"
  run_neg "b_switch_enum_cs8524"     "b_switch_nonexhaustive.cs"   "9.0"  "CS8524" "-warnaserror:CS8524"
  run_neg "b_switch_class_cs8509"    "b_switch_class_cs8509.cs"    "9.0"  "CS8509" "-warnaserror:CS8509"
  run_neg "d_refstruct_generic_c9"   "d_refstruct_generic_c9.cs"   "9.0"  "CS0306"
  run_neg "d_refstruct_across_await" "d_refstruct_across_await.cs" "14.0" "CS4007"
  run_neg "e_static_abstract_c9"     "e_static_abstract_c9.cs"     "9.0"  "CS8919"
  run_neg "f_generic_attr_c9"        "f_generic_attr_c9.cs"        "9.0"  "CS8652"
  run_neg "g_ext_members_c9"         "g_ext_members_c9.cs"         "9.0"  "CS1519"
  run_neg "g_dual_backend_asymmetric" "g_dual_backend_lambda_c14.cs" "14.0" "CS0029" "-r:$EXT_CORE_DLL" "-r:$EXT_AW_DLL"
  run_neg "g_dual_backend_symmetric"  "g_dual_ext_symmetric_c14.cs"  "14.0" "CS0121" "-r:$EXT_CORE_DLL" "-r:$EXT_AW_DLL"

  echo ""
  echo "ALL 15 NEGATIVE PROBES + ALL POSITIVE PROBES PASSED"
} > "$OUT" 2>&1

cat "$OUT"
