#!/usr/bin/env bash
# Calculates a version from the git tags and from the one Version property in src/.
# Usage: scripts/version.sh release    The next released version, for example 0.1.1
#        scripts/version.sh preview    The next preview of that version, for example 0.1.1-preview.3
#        scripts/version.sh baseline   The last released version with the same minor version, or nothing
# If HEAD already has a tag of that kind, the version is the version of the tag. So a second run of a commit gives the same version.
set -euo pipefail

cd "$(dirname "$0")/.."
line=$(git grep -hE '<Version>.*</Version>' -- src | sed -E 's|.*<Version>(.*)</Version>.*|\1|')
[[ "$line" =~ ^[0-9]+\.[0-9]+\.0$ ]] || { echo "src/ must have one Version property, and its value must be <major>.<minor>.0." >&2; exit 1; }
line=${line%.0}

# Reads tags. Prints the highest version of the line that matches the pattern $1 after the minor version.
highest() { sed -nE "s/^v(${line//./\\.}\.$1)$/\1/p" | sort -V | tail -1; }

baseline() { git tag --no-contains HEAD | highest '[0-9]+'; }

next_release() {
  local last
  last=$(git tag | highest '[0-9]+')
  if [ -n "$last" ]; then echo "$line.$(( ${last##*.} + 1 ))"; else echo "$line.0"; fi
}

case ${1:-} in
  release)
    current=$(git tag --points-at HEAD | highest '[0-9]+')
    echo "${current:-$(next_release)}" ;;
  preview)
    current=$(git tag --points-at HEAD | highest '[0-9]+-preview\.[0-9]+')
    next=$(next_release)
    last=$(git tag | highest "${next##*.}-preview\.[0-9]+")
    [ -n "$last" ] && number=${last##*.} || number=0
    echo "${current:-$next-preview.$(( number + 1 ))}" ;;
  baseline) baseline ;;
  *) sed -n '3,5s/^# //p' "$0" >&2; exit 2 ;;
esac
