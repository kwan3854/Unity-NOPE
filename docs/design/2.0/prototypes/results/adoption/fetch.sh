#!/usr/bin/env bash
# Downloads through the OpenUPM registry in the last month, per package. Writes openupm-downloads.txt next to this file.
# The numbers count installs through the OpenUPM registry only: not NuGet, not git URLs, not the Asset Store.
set -u
cd "$(dirname "$0")"
OUT=openupm-downloads.txt
{
  echo "# fetched $(date -u +%Y-%m-%dT%H:%MZ) from https://package.openupm.com/downloads/point/last-month/<package>"
  for p in com.cysharp.unitask jp.hadashikick.vcontainer com.cysharp.r3 org.nuget.r3 com.cysharp.messagepipe \
           org.nuget.fluentresults org.nuget.csharpfunctionalextensions org.nuget.oneof com.kwanjoong.nope \
           ext.csharpfunctionalextensions.unitask org.nuget.erroror org.nuget.languageext.core; do
    body="$(curl -s -m 20 -A 'curl' "https://package.openupm.com/downloads/point/last-month/$p")"
    printf '%-45s %s\n' "$p" "$body"
  done
} > "$OUT"
cat "$OUT"
