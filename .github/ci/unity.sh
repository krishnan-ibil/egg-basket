#!/usr/bin/env bash
# Runs inside unityci/editor:ubuntu-6000.6.12f1-android-4 with the project mounted at /project.
set -uo pipefail
cd /project
mkdir -p ci-logs Builds

# Personal licence: the .ulf file contents from the grown-up's PC (secret UNITY_LICENSE).
LIC_DIR=/root/.local/share/unity3d/Unity
mkdir -p "$LIC_DIR"
printf '%s' "${UNITY_LICENSE:-}" > "$LIC_DIR/Unity_lic.ulf"
if [ ! -s "$LIC_DIR/Unity_lic.ulf" ]; then echo "STEP licence: UNITY_LICENSE secret is empty" | tee ci-logs/summary.txt; exit 1; fi
unity-editor -batchmode -nographics -quit -manualLicenseFile "$LIC_DIR/Unity_lic.ulf" -logFile ci-logs/activate.log
echo "STEP activate exit $?" | tee -a ci-logs/summary.txt

unity-editor -batchmode -nographics -projectPath /project -runTests -testPlatform EditMode \
  -testResults /project/ci-logs/tests.xml -logFile ci-logs/tests.log
t=$?
echo "STEP tests exit $t" | tee -a ci-logs/summary.txt
if [ -f ci-logs/tests.xml ]; then
  grep -oE '<test-run [^>]*' ci-logs/tests.xml | grep -oE '(total|passed|failed)="[0-9]+"' | tr '\n' ' ' | sed 's/^/STEP tests result /' >> ci-logs/summary.txt; echo >> ci-logs/summary.txt
  grep -oE '<test-case [^>]*result="Failed"[^>]*' ci-logs/tests.xml | grep -oE 'fullname="[^"]*"' | sed 's/^/FAILED TEST /' >> ci-logs/summary.txt
fi

unity-editor -batchmode -nographics -projectPath /project -buildTarget Android \
  -executeMethod EggBasket.EditorTools.BuildScript.BuildAndroid -logFile ci-logs/build.log
b=$?
echo "STEP build exit $b" | tee -a ci-logs/summary.txt
[ -f Builds/EggBasket-unity.apk ] && echo "STEP apk $(du -h Builds/EggBasket-unity.apk | cut -f1)" | tee -a ci-logs/summary.txt

# Key lines for annotations (no lines with '@', so no emails leak into the public annotations).
cat ci-logs/*.log 2>/dev/null | grep -E "error CS|Exception:|\[EggBasket\] Build|Licens.*(fail|Fail|No valid|not )|No valid Unity|Scripts have compiler errors|BuildFailedException|CommandInvokationFailure|error:|Error building" \
  | grep -v '@' | sort | uniq | head -60 >> ci-logs/summary.txt
chmod -R a+rwX ci-logs Builds Library || true
[ $b -eq 0 ] && [ -f Builds/EggBasket-unity.apk ]
