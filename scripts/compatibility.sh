#!/usr/bin/env bash
# Compares the packages of a feed with the last release of the same minor version. An app that uses that release must still work.
# Usage: scripts/compatibility.sh <feed folder> <version of the packages>
set -euo pipefail

feed=$(cd "$1" && pwd)
version=$2
cd "$(dirname "$0")/.."
baseline=$(scripts/version.sh baseline)
if [ -z "$baseline" ]; then
  echo "This minor version has no release, so its API can change."
  exit 0
fi

old=$(mktemp -d)
trap 'rm -rf "$old"' EXIT
failed=0
# The packages of the release: the projects at its tag, without the projects that make no package.
for project in $(git grep --name-only --files-without-match '<IsPackable>false' "v$baseline" -- 'src/*.csproj'); do
  id=$(basename "$project" .csproj)
  echo "$id: compare with $baseline"
  if [ ! -f "$feed/$id.$version.nupkg" ]; then
    echo "$id is in the release $baseline, but not in this version." >&2
    failed=1
    continue
  fi
  curl -sSf --retry 3 -o "$old/$id.nupkg" "https://api.nuget.org/v3-flatcontainer/${id,,}/$baseline/${id,,}.$baseline.nupkg" ||
    { echo "nuget.org does not have $id $baseline. If the release is a few minutes old, wait and run this again." >&2; exit 1; }
  dotnet tool exec --yes Microsoft.DotNet.ApiCompat.Tool@10.0.100 -- \
    package "$feed/$id.$version.nupkg" --baseline-package "$old/$id.nupkg" < /dev/null || failed=1
done

if [ "$failed" = 1 ]; then
  echo "This change breaks apps that use $baseline. Keep the API, or increase the minor version. See docs/workflow.md." >&2
  exit 1
fi
