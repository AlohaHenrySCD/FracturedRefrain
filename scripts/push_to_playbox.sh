#!/usr/bin/env sh
set -eu
cd "$(dirname "$0")/.."

case "${1:-}" in
    branch)
        : "${PLAYBOX_GIT:?Set PLAYBOX_GIT to the playbox Git remote or bare repository URL}"
        branch=$(git symbolic-ref --short HEAD)
        case "$branch" in
            exp/*) ;;
            *) echo 'Check out an exp/* branch first' >&2; exit 1 ;;
        esac
        test "$(git config --get core.hooksPath)" = .githooks && test -x .githooks/pre-push ||
            { echo 'Run scripts/install-hooks.sh first' >&2; exit 1; }
        git push -- "$PLAYBOX_GIT" "refs/heads/$branch:refs/heads/$branch"
        ;;
    mod)
        : "${PLAYBOX_MODS:?Set PLAYBOX_MODS to user@host:/path/to/Mods}"
        file=${2:?Supply the path to FracturedRefrain.tmod}
        test -s "$file" && test "$(basename "$file")" = FracturedRefrain.tmod ||
            { echo 'Expected a non-empty FracturedRefrain.tmod' >&2; exit 1; }
        scp -- "$file" "${PLAYBOX_MODS%/}/"
        ;;
    *)
        echo "Usage: $0 branch | mod /path/to/FracturedRefrain.tmod" >&2
        exit 2
        ;;
esac
