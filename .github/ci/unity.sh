#!/usr/bin/env bash
# Runs inside unityci/editor:ubuntu-6000.6.12f1-android-4 with the project mounted at /project.
set -uo pipefail
cd /project
mkdir -p ci-logs Builds
: > ci-logs/summary.txt

note() { echo "$*" | tee -a ci-logs/summary.txt; }
yn() { if [ -n "${1:-}" ]; then echo yes; else echo no; fi; }
ulf_value() { grep -oE "<$1 Value=\"[^\"]*\"" "$2" | head -1 | sed -E 's/.*Value="([^"]*)"/\1/'; }

# Licence. (1) Unity ID sign-in (UNITY_EMAIL + UNITY_PASSWORD, plus UNITY_SERIAL for Pro),
# (2) the .ulf file from the grown-up's PC (UNITY_LICENSE) placed where Unity looks for it.
note "STEP secrets license=$(yn "${UNITY_LICENSE:-}") email=$(yn "${UNITY_EMAIL:-}") password=$(yn "${UNITY_PASSWORD:-}") serial=$(yn "${UNITY_SERIAL:-}")"
LIC_DIR=/root/.local/share/unity3d/Unity
mkdir -p "$LIC_DIR"
if [ -n "${UNITY_LICENSE:-}" ]; then
  ULF="$LIC_DIR/Unity_lic.ulf"
  printf '%s' "$UNITY_LICENSE" > "$ULF"
  # Non-secret facts about the file (dates, version, features) to explain a rejection.
  for tag in LicenseVersion ClientProvidedVersion InitialActivationDate StartDate StopDate UpdateDate; do
    v=$(ulf_value "$tag" "$ULF")
    if [ -n "$v" ]; then note "ULF $tag=$v"; fi
  done
  note "ULF features: $(grep -oE '<Feature Value="[^"]*"' "$ULF" | sed -E 's/.*Value="([^"]*)"/\1/' | tr '\n' ' ')"
fi
# Personal licence: like GameCI, take the serial out of the .ulf (DeveloperData is base64; the serial
# follows a 4-byte prefix) and activate with serial + Unity ID. The serial is never printed.
if [ -z "${UNITY_SERIAL:-}" ] && [ -n "${ULF:-}" ]; then
  dev=$(ulf_value DeveloperData "$ULF")
  if [ -n "$dev" ]; then
    UNITY_SERIAL=$(printf '%s' "$dev" | base64 -d 2>/dev/null | tail -c +5)
    note "STEP serial from ulf: $( [ -n "$UNITY_SERIAL" ] && echo found || echo missing ) (length ${#UNITY_SERIAL})"
  fi
fi
if [ -n "${UNITY_EMAIL:-}" ] && [ -n "${UNITY_PASSWORD:-}" ]; then
  rm -f "$LIC_DIR/Unity_lic.ulf"   # let the sign-in create a fresh licence for this machine
  if [ -n "${UNITY_SERIAL:-}" ]; then
    unity-editor -batchmode -nographics -quit -serial "$UNITY_SERIAL" -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" -logFile ci-logs/activate.log
  else
    unity-editor -batchmode -nographics -quit -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" -logFile ci-logs/activate.log
  fi
  note "STEP sign-in activation exit $?"
  # Every licensing line from the activation (minus anything with '@') so failures can be explained.
  grep -iE "fail|error|denied|invalid" ci-logs/activate.log | grep -v '@' | grep -viE "serial|token" | head -20 | sed 's/^/ACT /' >> ci-logs/summary.txt
  if grep -q "Successfully activated" ci-logs/activate.log; then note "STEP licence activated"; fi
fi

unity-editor -batchmode -nographics -projectPath /project -runTests -testPlatform EditMode \
  -testResults /project/ci-logs/tests.xml -logFile ci-logs/tests.log
t=$?
note "STEP tests exit $t"
if [ -f ci-logs/tests.xml ]; then
  note "STEP tests result $(grep -oE '<test-run [^>]*' ci-logs/tests.xml | grep -oE '(total|passed|failed)="[0-9]+"' | tr '\n' ' ')"
  grep -oE '<test-case [^>]*result="Failed"[^>]*' ci-logs/tests.xml | grep -oE 'fullname="[^"]*"' | sed 's/^/FAILED TEST /' >> ci-logs/summary.txt
fi

unity-editor -batchmode -nographics -projectPath /project -buildTarget Android \
  -executeMethod EggBasket.EditorTools.BuildScript.BuildAndroid -logFile ci-logs/build.log
b=$?
note "STEP build exit $b"
if [ -f Builds/EggBasket-unity.apk ]; then note "STEP apk $(du -h Builds/EggBasket-unity.apk | cut -f1)"; fi

# Key lines for the annotation. Lines containing '@' are dropped so no email reaches the public annotation.
cat ci-logs/*.log 2>/dev/null \
  | grep -E "[Ee]ntitlement|Activation|error CS|Exception:|\[EggBasket\] Build|Licens.*(fail|Fail|No valid|not |Error)|No valid Unity|Scripts have compiler errors|BuildFailedException|CommandInvokationFailure|error:|Error building" \
  | grep -v '@' | grep -viE "serial|access token" | sort | uniq | head -60 >> ci-logs/summary.txt
# Gradle (Android packaging) explains its failures under "What went wrong".
if [ -f ci-logs/build.log ]; then
  { echo "----- gradle errors"
    grep -E -A14 "What went wrong|FAILURE: Build failed|Execution failed for task" ci-logs/build.log \
      | grep -v '@' | grep -viE "serial|access token" | head -60; } >> ci-logs/summary.txt
fi
# The end of each log shows why Unity stopped (crash / abort).
for f in tests build; do
  if [ -f "ci-logs/$f.log" ]; then
    echo "----- tail of $f.log" >> ci-logs/summary.txt
    grep -v '@' "ci-logs/$f.log" | grep -viE "serial|access token" | grep -vE '^\s*$' | tail -45 >> ci-logs/summary.txt
  fi
done

# Give the licence seat back when signed in, so seats are not used up.
if [ -n "${UNITY_EMAIL:-}" ] && [ -n "${UNITY_PASSWORD:-}" ]; then
  unity-editor -batchmode -nographics -quit -returnlicense -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" -logFile /dev/null || true
fi
# Scrub the serial from everything we publish.
if [ -n "${UNITY_SERIAL:-}" ]; then
  grep -vF "$UNITY_SERIAL" ci-logs/summary.txt > ci-logs/summary.clean || true
  mv ci-logs/summary.clean ci-logs/summary.txt
fi
rm -f ci-logs/activate.log   # may mention licence details; keep it out of the public artifact
chmod -R a+rwX ci-logs Builds Library 2>/dev/null || true
[ "$b" -eq 0 ] && [ -f Builds/EggBasket-unity.apk ]
