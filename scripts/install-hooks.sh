#!/usr/bin/env sh
set -eu
cd "$(dirname "$0")/.."
test -x .githooks/pre-push || { echo "Missing or non-executable pre-push hook" >&2; exit 1; }
command -v python3 >/dev/null
git config --local core.hooksPath .githooks
test "$(git config --get core.hooksPath)" = .githooks
echo 'Installed .githooks/pre-push'
