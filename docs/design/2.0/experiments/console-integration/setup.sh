#!/usr/bin/env bash
# Generates a throwaway Unity project for the console-integration probes.
#   usage: setup.sh <unity-version> <project-name>
# Unity 6.x projects go to work/<name>, Unity 7 projects to work-u7/<name> (never shared: separate Library folders).
# The same library source (src/lib/ProbeLib.cs) is placed five times, as five assemblies:
#   ProbeLib.Assets    Assets/ProbeLibAssets                       project code under Assets/
#   ProbeLib.Mapped    Assets/ProbeLibMapped + csc.rsp -pathmap     project code, compiled with a path map
#   ProbeLib.Embedded  Packages/com.probe.lib.embedded              embedded package
#   ProbeLib.File      <work>/pkgsrc-<name>/com.probe.lib.file      "file:<folder>" package outside the project (+ Editor asmdef)
#   ProbeLib.Cache     <work>/pkgsrc-<name>/com.probe.lib.cache-1.0.0.tgz  "file:<tarball>", extracted to Library/PackageCache
# Re-running refreshes the sources and leaves Library alone.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VERSION="$1"; NAME="$2"
case "$VERSION" in 7000.*) WORK="$HERE/work-u7" ;; *) WORK="$HERE/work" ;; esac
P="$WORK/$NAME"; PKG="$WORK/pkgsrc-$NAME"
mkdir -p "$P/Assets/Game" "$P/Assets/Probe" "$P/Assets/Editor" "$P/Packages" "$PKG"

lib() { # target-dir libid
  mkdir -p "$1"
  sed "s/LIBID/$2/g" "$HERE/src/lib/ProbeLib.cs" > "$1/ProbeLib.cs"
  printf '{\n  "name": "ProbeLib.%s",\n  "autoReferenced": true\n}\n' "$2" > "$1/ProbeLib.$2.asmdef"
}
pkgjson() { # dir name
  printf '{\n  "name": "%s",\n  "version": "1.0.0",\n  "displayName": "%s",\n  "unity": "6000.0"\n}\n' "$2" "$2" > "$1/package.json"
}

cp "$HERE/src/game/SaveGame.cs" "$P/Assets/Game/"
cp "$HERE/src/player/Bench.cs" "$HERE/src/player/PlayerProbe.cs" "$P/Assets/Probe/"
cp "$HERE/src/editor/ConsoleProbe.cs" "$HERE/src/editor/BuildScript.cs" "$P/Assets/Editor/"

lib "$P/Assets/ProbeLibAssets" Assets
lib "$P/Assets/ProbeLibMapped" Mapped
# Roslyn's -pathmap rewrites [CallerFilePath] and the PDB paths: <project>/Assets/... becomes Assets/...
printf -- '-pathmap:%s/Assets/=Assets/\n' "$P" > "$P/Assets/ProbeLibMapped/csc.rsp"

mkdir -p "$P/Packages/com.probe.lib.embedded"
pkgjson "$P/Packages/com.probe.lib.embedded" com.probe.lib.embedded
lib "$P/Packages/com.probe.lib.embedded/Runtime" Embedded

FILEPKG="$PKG/com.probe.lib.file"
mkdir -p "$FILEPKG/Editor"
pkgjson "$FILEPKG" com.probe.lib.file
lib "$FILEPKG/Runtime" File
cp "$HERE/src/lib/ProbeLibEditor.cs" "$FILEPKG/Editor/"
# the recommended recipe ships in the same package, as its own assembly
mkdir -p "$FILEPKG/Recipe"
cp "$HERE/src/recipe/ConsoleFriendlyErrors.cs" "$FILEPKG/Recipe/"
printf '{\n  "name": "Recipe",\n  "autoReferenced": true\n}\n' > "$FILEPKG/Recipe/Recipe.asmdef"
printf '{\n  "name": "ProbeLib.File.Editor",\n  "references": [ "ProbeLib.File" ],\n  "includePlatforms": [ "Editor" ],\n  "autoReferenced": true\n}\n' > "$FILEPKG/Editor/ProbeLib.File.Editor.asmdef"

STAGE="$PKG/tgz-stage/package"
rm -rf "$PKG/tgz-stage"; mkdir -p "$STAGE"
pkgjson "$STAGE" com.probe.lib.cache
lib "$STAGE/Runtime" Cache
# A package in Library/PackageCache is immutable: Unity ignores files that come without a .meta.
find "$STAGE" -mindepth 1 | while read -r f; do
  guid=$(printf '%s' "com.probe.lib.cache/${f#$STAGE/}" | md5 -q)
  if [ -d "$f" ]; then printf 'fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\n' "$guid" > "$f.meta"
  else printf 'fileFormatVersion: 2\nguid: %s\n' "$guid" > "$f.meta"; fi
done
TGZ="$PKG/com.probe.lib.cache-1.0.0.tgz"
NEW_TGZ="$PKG/new.tgz"
(cd "$PKG/tgz-stage" && COPYFILE_DISABLE=1 tar -czf "$NEW_TGZ" package)
if [ -f "$TGZ" ] && cmp -s <(tar -xzOf "$TGZ") <(tar -xzOf "$NEW_TGZ"); then rm "$NEW_TGZ"
else
  mv "$NEW_TGZ" "$TGZ"
  # the package cache keeps the old extraction otherwise
  rm -f "$P/Packages/packages-lock.json"
  find "$P/Library/PackageCache" -maxdepth 1 -name 'com.probe.lib.cache*' -exec rm -rf {} + 2>/dev/null || true
fi

# Lean manifest: only the two packages under test. Unity merges its default package set into the manifest the first
# time it opens a new folder; setup.sh and build-players.sh put the lean one back (smaller Library and players).
cat > "$P/manifest.expected.json" <<JSON
{
  "dependencies": {
    "com.probe.lib.file": "file:$FILEPKG",
    "com.probe.lib.cache": "file:$TGZ"
  }
}
JSON
if ! cmp -s "$P/manifest.expected.json" "$P/Packages/manifest.json"; then
  cp "$P/manifest.expected.json" "$P/Packages/manifest.json"; rm -f "$P/Packages/packages-lock.json"
fi
echo "project: $P"
