#!/usr/bin/env bash
# Packs AppHost into artifacts/feed, then builds small apps that use only these packages, and runs them.
# The apps: with the SDK, with the SDK and central package versions, without the SDK, and the wrapper of a library.
# Usage: tests/Packages/check.sh [version]
set -euo pipefail

root=$(cd "$(dirname "$0")/../.." && pwd)
version=${1:-0.0.0-check}
feed="$root/artifacts/feed"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

rm -rf "$feed"
for project in "$root"/src/{Core,Sdk,Wrapper}/*.csproj "$root"/src/Hosts/*/*.csproj; do
  dotnet pack "$project" -c Release -o "$feed" -p:Version="$version"
done

# The apps are outside the repository, so no build file of the repository applies to them.
# They have their own package folder, so a package from an earlier run is never used.
cp "${RestoreConfigFile:-$root/nuget.config}" "$work/nuget.config"
unset RestoreConfigFile
cd "$work"
dotnet nuget add source "$feed" --name apphost --configfile nuget.config
sed -i 's|<packageSourceMapping>|&<packageSource key="apphost"><package pattern="ABox.AppHost*" /></packageSource>|' nuget.config
echo "{ \"msbuild-sdks\": { \"ABox.AppHost.Sdk\": \"$version\", \"ABox.AppHost.Wrapper\": \"$version\" } }" > global.json
export NUGET_PACKAGES="$work/packages"

fail() {
  echo "$1" >&2
  exit 1
}

# Makes the app folder $1 from the project file $2.
app() {
  mkdir "$1"
  cp "$root"/tests/Packages/{Program.cs,apphost.json} "$1"
  cp "$root/tests/Packages/$2" "$1/App.csproj"
}

# Builds the app $1, then sends one operation on two hosts.
check() {
  dotnet build "$1" -o "$1/out" -p:AppHostVersion="$version"
  local console pipe
  console=$(APPHOST_HOST=console dotnet "$1/out/App.dll" greet hello --name Ann)
  pipe=$(echo '{"id":1,"operation":"greet/hello","values":{"name":"Bo"}}' | APPHOST_HOST=pipe dotnet "$1/out/App.dll")
  [ "$console" = "Hello Ann" ] || fail "$1, console: $console"
  [ "$pipe" = '{"id":1,"ok":true,"value":"Hello Bo"}' ] || fail "$1, pipe: $pipe"
}

app without-sdk WithoutSdk.csproj
check without-sdk

app sdk WithSdk.csproj
check sdk
dotnet publish sdk -o sdk/console-only -p:AppHostTargets=Console
[ -f sdk/console-only/ABox.AppHost.Console.dll ] || fail "The console artifact has no console host."
[ ! -f sdk/console-only/ABox.AppHost.Web.dll ] || fail "The console artifact has the web host."

app central WithSdk.csproj
cat > central/Directory.Packages.props <<'XML'
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
</Project>
XML
check central

app unknown WithSdk.csproj
sed -i 's/"Pipe"/"Nope"/' unknown/apphost.json
if output=$(dotnet build unknown); then fail "A host that does not exist gave no error."; fi
[[ "$output" == *APPHOST002* ]] || fail "$output"

app old-key WithSdk.csproj
sed -i 's/"hosts"/"services": [], "hosts"/' old-key/apphost.json
if output=$(dotnet build old-key); then fail "An unknown key gave no error."; fi
[[ "$output" == *APPHOST001*services* ]] || fail "$output"

app no-setup WithSdk.csproj
sed -i 's/Setup.AddApp/Setup.AddNothing/' no-setup/apphost.json
if output=$(dotnet build no-setup); then fail "A setup that does not exist gave no error."; fi
[[ "$output" == *APPHOST007* ]] || fail "$output"

# The library Lib does not reference AppHost. Its build makes the app that runs it.
cp -r "$root/tests/Packages/Library" library
dotnet build library/Lib.csproj
output=$(dotnet run --no-build --project library/Lib.csproj -- greet hello --name Ann) && fail "Two hosts and no APPHOST_HOST gave no error."
export APPHOST_HOST=console
output=$(dotnet run --no-build --project library/Lib.csproj -- greet hello --name Ann)
[ "$output" = "Hello Ann" ] || fail "library, expose: $output"
output=$(dotnet run --no-build --project library/Lib.csproj -- lib welcome --name Bo)
[[ "$output" == *'"text": "Hello Bo"'* ]] || fail "library, command: $output"
unset APPHOST_HOST
if grep -q AppHost library/bin/Debug/net10.0/Lib.deps.json; then fail "The library depends on AppHost."; fi
[ ! -f library/bin/Debug/net10.0/ABox.AppHost.dll ] || fail "The output of the library has AppHost."

echo "The packages work."
