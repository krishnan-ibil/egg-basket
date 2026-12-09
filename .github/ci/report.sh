#!/usr/bin/env bash
# Publishes ci-logs/summary.txt to the 'ci-logs' branch (summary.txt) so it can be read in full,
# and posts the first lines as an annotation.
set -u
f=ci-logs/summary.txt
if [ ! -f "$f" ]; then echo "no summary written" > /tmp/summary.txt; f=/tmp/summary.txt; fi
cat "$f"
head -c 3000 "$f" | tr -d '\r' | sed -e 's/%/%25/g' | awk 'BEGIN{ORS="%0A"} {print}' > /tmp/ann.txt
echo "::error title=Unity summary::$(cat /tmp/ann.txt)"

tmp=$(mktemp -d)
cp "$f" "$tmp/summary.txt"
echo "run ${GITHUB_RUN_ID:-?} commit ${GITHUB_SHA:-?}" > "$tmp/run.txt"
cd "$tmp"
git init -q -b ci-logs
git config user.name "ci-bot"
git config user.email "ci-bot@users.noreply.github.com"
git add summary.txt run.txt
git commit -qm "CI summary for run ${GITHUB_RUN_ID:-?}"
git push -q --force "https://x-access-token:${GH_TOKEN}@github.com/${GITHUB_REPOSITORY}.git" ci-logs:ci-logs && echo "summary pushed to ci-logs branch"
