#!/usr/bin/env bash
# Packs AppHost into artifacts/feed, then builds a small app that uses only these packages and runs it on two hosts.
# The app has no SDK package: the source generator comes with ABox.AppHost.
# Usage: tests/Packages/check.sh [version]
set -euo pipefail

root=$(cd "$(dirname "$0")/../.." && pwd)
version=${1:-0.0.0-check}
feed="$root/artifacts/feed"
app=$(mktemp -d)
trap 'rm -rf "$app"' EXIT

rm -rf "$feed"
for project in "$root"/src/Core/*.csproj "$root"/src/Hosts/*/*.csproj; do
  dotnet pack "$project" -c Release -o "$feed" -p:Version="$version"
done

# The app runs outside the repository, so no build file of the repository applies to it.
# It has its own package folder, so a package from an earlier run is never used.
cp "$root"/tests/Packages/{Program.cs,Packages.csproj,apphost.json} "$app"
config=${RestoreConfigFile:-$root/nuget.config}
unset RestoreConfigFile
cp "$config" "$app/nuget.config"
cd "$app"
dotnet nuget add source "$feed" --name apphost --configfile nuget.config
sed -i 's|<packageSourceMapping>|&<packageSource key="apphost"><package pattern="ABox.AppHost*" /></packageSource>|' nuget.config
export NUGET_PACKAGES="$app/packages"
dotnet build -o out -p:AppHostVersion="$version"

expect() {
  [ "$1" = "$2" ] || { echo "Expected '$2', but the app wrote '$1'." >&2; exit 1; }
}
expect "$(APPHOST_HOST=console dotnet out/Packages.dll greet hello --name Ann)" "Hello Ann"
expect "$(echo '{"id":1,"operation":"greet/hello","values":{"name":"Bo"}}' | APPHOST_HOST=pipe dotnet out/Packages.dll)" \
  '{"id":1,"ok":true,"value":"Hello Bo"}'
echo "The packages work."
