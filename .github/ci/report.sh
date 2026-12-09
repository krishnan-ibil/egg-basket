#!/usr/bin/env bash
# Prints the Unity summary and posts it as one annotation (readable via the public check-run API).
if [ -f ci-logs/summary.txt ]; then
  cat ci-logs/summary.txt
  msg=$(head -c 60000 ci-logs/summary.txt | tr -d '\r' | sed -e 's/%/%25/g' | awk 'BEGIN{ORS="%0A"} {print}')
  echo "::error title=Unity summary::${msg}"
else
  echo "::error title=Unity summary::no summary written"
fi
