#!/bin/bash
# Applies the WinForms rendering patch to the ExtLibs/mono submodule. Safe to run more than once.
set -euo pipefail
cd "$(dirname "$0")"

PATCH="$PWD/patches/mono-winforms-skia.patch"

if [ ! -e ExtLibs/mono/.git ]; then
  echo "ExtLibs/mono is missing. Run: git submodule update --init" >&2
  exit 1
fi

if git -C ExtLibs/mono apply --reverse --check "$PATCH" 2>/dev/null; then
  echo "Mono patch is already applied."
else
  git -C ExtLibs/mono apply "$PATCH"
  echo "Mono patch applied."
fi
