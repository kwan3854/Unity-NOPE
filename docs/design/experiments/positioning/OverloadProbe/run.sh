#!/usr/bin/env bash
# Usage: run.sh   Prints a Markdown table: what six Ensure calls do in three compilations (see Program.cs).
set -uo pipefail
cd "$(dirname "$0")"
calls=(
  'A|`Result<int, string>`: `.Ensure(x => x > 0, null)`'
  'B|`Result<int, string>`: `.Ensure(x => x > 0, default)`'
  'C|`Result<int, Code>` (enum): `.Ensure(x => x > 0, default)`'
  'D|`Result<int, Problem>` (struct): `.Ensure(x => x > 0, default)`'
  'E|`Result<int, string>`: `.Ensure(x => x > 0, "negative")`'
  'F|`Result<int, string>`: `.EnsureOrElse(x => x > 0, x => x + " is negative")`'
)
outcome() { # <variant> <row id>
  local log="obj/$1.build.txt"
  if [ ! -f "$log" ]; then
    mkdir -p obj
    dotnet build -c Release -v q -nologo -p:Variant="$1" > "$log" 2>&1
    [ -f "bin/$1/OverloadProbe.dll" ] && dotnet "bin/$1/OverloadProbe.dll" > "obj/$1.run.txt" 2>&1
  fi
  if [ -f "obj/$1.run.txt" ]; then
    grep "^$2=" "obj/$1.run.txt" | cut -d= -f2-
  else
    # The compilation failed: report the error of the line that holds this call.
    local line code
    line=$(grep -n "Row(\"$2\"" Program.cs | cut -d: -f1)
    code=$(grep -o "Program.cs($line,[0-9]*): error CS[0-9]*" "$log" | head -1 | grep -o 'CS[0-9]*')
    if [ -n "$code" ]; then echo "**does not compile (\`$code\`, ambiguous call)**"; else echo "compiles (not run: the project has errors)"; fi
  fi
}
rm -rf obj/*.build.txt obj/*.run.txt bin
echo "## \`Ensure\` with an error factory: what happens to existing calls (issue #91)"
echo
echo "NOPE at this commit, C# 9, .NET 9. The value is -1 in every call, so the predicate fails. Built and run by"
echo "\`OverloadProbe/run.sh\`. \"Overload\" is \`Ensure(Func<T, bool> predicate, Func<T, E> errorFactory)\`."
echo
echo "| Call | NOPE 1.4.1 | Plus the overload in NOPE's namespace | Plus the overload in the caller's namespace |"
echo "|---|---|---|---|"
for c in "${calls[@]}"; do
  id="${c%%|*}"; text="${c#*|}"
  echo "| $text | $(outcome none "$id") | $(outcome nope-namespace "$id") | $(outcome caller-namespace "$id") |"
done
