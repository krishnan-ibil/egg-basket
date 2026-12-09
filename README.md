# Egg Basket (Unity)

Unity 6 version of the accessible egg-catching game for children with disabilities. The basket follows the
child's **index fingertip** through the front camera (MediaPipe hand tracking). Touch, lane buttons, arrow keys
and voice commands work too. The UI follows the storybook HUD design (`D:\eb\docs\design\gameplay-hud.html`),
with kid-safe defaults.

The React Native version is still at `D:\eb`. This project ports its game logic to C#.

## 1. Install Unity (one time)
1. Install **Unity Hub**: https://unity.com/download
2. In Unity Hub → Installs → Install Editor → **Unity 6 LTS (6000.0.x)**, and tick
   **Android Build Support** with **OpenJDK** and **Android SDK & NDK Tools**.
3. Sign in with a free Unity account (Personal licence).

## 2. Open the project
- Unity Hub → Projects → **Add** → choose `D:\ebu`. Keep the path short: Android builds on Windows fail on
  long paths.
- If `Packages\com.github.homuler.mediapipe-0.16.3.tgz` is missing, run `tools\fetch-mediapipe.ps1` first.
- On first open, the editor script `ProjectBootstrap` creates `Assets/Scenes/Main.unity` and `Assets/UI/PanelSettings.asset`.
  You can rebuild them from the menu **Egg Basket → Rebuild main scene**.
- Press **Play**. The laptop webcam works as the camera in the Editor. Arrow keys move the basket and Space pauses.

## 3. Build the Android APK
From the menu: **Egg Basket → Build Android APK**, or from a terminal:
```
"C:\Program Files\Unity\Hub\Editor\<version>\Editor\Unity.exe" -batchmode -projectPath D:\ebu ^
  -executeMethod EggBasket.EditorTools.BuildScript.BuildAndroid -quit -logFile D:\ebu\build.log
```
Output: `D:\ebu\Builds\EggBasket-unity.apk` (package `com.eggbasket.unity`, IL2CPP, ARM64 only (the MediaPipe Android library is 64-bit only), Android 8+).

## 4. Tests
EditMode tests for the game engine, tracking maths and voice-command parser:
```
Unity.exe -batchmode -projectPath D:\ebu -runTests -testPlatform EditMode -testResults D:\ebu\test-results.xml
```

## What's in it
| Area | Details |
|---|---|
| Hand control | MediaPipe HandLandmarker on the front camera (CPU, LIVE_STREAM). **Index fingertip** (landmark 8) by default, falling back to the knuckle (landmark 5) for 500 ms while the finger is curled. Palm option. Reach calibration, One-Euro tremor smoothing (stronger for the fingertip), 1% dead-zone, left/right/either hand. |
| Other control | Lane tap zones, Left/Center/Right pills, ←/→/A/D keys, touch drag ("Anywhere" mode), voice "left / middle / right" (Android SpeechRecognizer). |
| Game | Calm, Classic, Guided, Colour match, Counting, Free play. Speed, egg/basket size, 3 lanes or anywhere, adaptive difficulty, magnet helper, golden and spotty eggs ("Let it fall"). |
| Storybook HUD | Score card, hearts, pause button, magnet pill, three hens on a rafter, dashed lanes, woven basket, meadow dock, "Resting" pause sheet. Everything drawn as vector art with Painter2D. |
| Kid-safe rules | Score/streak/Best, hearts, bonus eggs and the magnet button are all **off by default**. Text is 16 px or larger. Positive-only wording. Reduced-motion option. |
| Hen | Lay burst on the hen above each new egg, comic speech bubble and feathers, idle hop and wing flap (storybook theme only). **Comedy hen voice** synthesised in code (funny / soft / off), played from the hen's side. |
| Seeing | Storybook, High contrast (yellow on black), Soft, Dark themes. Shapes on eggs. |
| Hearing | Talking guide (Android TextToSpeech), captions, sound-guide beeps, "egg on the left" announcements, vibration. |
| Grown-ups | Hold-to-open settings, quick setups (Standard, Low vision, Audio only, Calm, Limited movement), recent games with reach. |
| Privacy | Camera and microphone are used on-device only. Nothing is recorded or uploaded. |

## Code map
```
Assets/Scripts/Core/      pure C# (no Unity): GameEngine, Tracking (One-Euro, calibration, lanes), Settings, CommandParser, Strings
Assets/Scripts/Platform/  HandTracker (MediaPipe), SynthAudio (hen voice + SFX), Tts, VoiceCommands, Haptics
Assets/Scripts/UI/        Theme tokens, Ui helpers, VectorArt (SVG paths from the mockup → Painter2D)
Assets/Scripts/App/       App (services + router), Home / Calibrate / Game / Results / Settings screens
Assets/Scripts/Editor/    ProjectBootstrap (scene), BuildScript (APK), AndroidManifestPatcher (Android 11+ queries)
Assets/Tests/EditMode/    NUnit tests for Core
Assets/Resources/Fonts/   Baloo 2, Plus Jakarta Sans, Space Mono (OFL)
Assets/StreamingAssets/   hand_landmarker.task
```

## Status
Written without a Unity install on the machine. The pure C# core and its tests compile under C# 9 (checked with
the .NET SDK). The Unity-side code has **not been compiled or run yet**. Expect a first pass of small compile fixes
when the project is opened in Unity 6.
