#!/usr/bin/env bash
# Packs AppHost into artifacts/feed, then builds small apps that use only these packages, and runs them.
# The apps: with the SDK, with the SDK and central package versions, without the SDK, the wrapper of a library, and a host project.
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

app no-operation WithSdk.csproj
sed -i 's/"Greeter"/"Greeter.Nothing"/' no-operation/apphost.json
if output=$(dotnet build no-operation); then fail "An operation that does not exist gave no error."; fi
[[ "$output" == *APPHOST008* ]] || fail "$output"

app bad-provider WithSdk.csproj
sed -i 's/"methods".*}/"provider": "Setup.AddApp" }/' bad-provider/apphost.json
if output=$(dotnet build bad-provider); then fail "A provider with a wrong signature gave no error."; fi
[[ "$output" == *APPHOST009* ]] || fail "$output"

app no-sdk-hosted WithoutSdk.csproj
sed -i 's/"hosts"/"hostedApp": "..", "hosts"/' no-sdk-hosted/apphost.json
if output=$(dotnet build no-sdk-hosted -p:AppHostVersion="$version"); then fail "A hosted app that nothing reads gave no error."; fi
[[ "$output" == *APPHOST010* ]] || fail "$output"

app no-hosted WithSdk.csproj
sed -i 's/"hosts"/"hostedApp": "nothing", "hosts"/' no-hosted/apphost.json
if output=$(dotnet build no-hosted); then fail "A hosted app with no project gave no error."; fi
[[ "$output" == *APPHOST011* ]] || fail "$output"

# The library Lib does not reference AppHost. Its build makes the app that runs it. Each discovery is one build.
cp -r "$root/tests/Packages/Part" part
cp -r "$root/tests/Packages/Library" library

# Builds the library, with the discovery $1 if it is given.
library() {
  if [ -n "${1:-}" ]; then sed -i "s/\"discovery\".*/\"discovery\": $1/" library/apphost.json; fi
  dotnet build library/Lib.csproj
}

# Runs the library with the arguments after $1. The output must contain $1.
runs() {
  local expected=$1 output
  shift
  output=$(APPHOST_HOST=console dotnet run --no-build --project library/Lib.csproj -- "$@") || fail "library, $*: $output"
  [[ "$output" == *"$expected"* ]] || fail "library, $*: $output"
}

library
if dotnet run --no-build --project library/Lib.csproj -- welcome --name Ann; then fail "Two hosts and no APPHOST_HOST gave no error."; fi
runs "Hello Bo" welcome --name Bo
runs "Bye Bo" doors leave --name Bo
if grep -q AppHost library/bin/Debug/net10.0/Lib.deps.json; then fail "The library depends on AppHost."; fi
[ ! -f library/bin/Debug/net10.0/ABox.AppHost.dll ] || fail "The output of the library has AppHost."

library '{ "methods": { "greet": "Lib.Greeter.Hello" } }'
runs "Hello Ann" greet hello --name Ann
if APPHOST_HOST=console dotnet run --no-build --project library/Lib.csproj -- welcome --name Bo; then fail "The methods did not turn off the commands."; fi

library '{ "provider": "Lib.Operations.All" }'
runs "Hello and bye Cy" greet bye --name Cy

# The same library from the folder of a host project.
app hosted WithSdk.csproj
echo 'return await ABox.AppHost.AppBuilder.Create(args).Run();' > hosted/Program.cs
echo '{ "hostedApp": "../library", "hosts": ["Console"], "setup": "Lib.Setup.AddLib" }' > hosted/apphost.json
dotnet build hosted -o hosted/out
output=$(dotnet hosted/out/App.dll leave --name Di)
[[ "$output" == *"Bye Di"* ]] || fail "hosted app: $output"

echo "The packages work."
