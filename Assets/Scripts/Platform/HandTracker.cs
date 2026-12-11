using System;
using System.Collections;
using System.IO;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Mediapipe.Unity.Experimental;
using RotationAngle = Mediapipe.Unity.RotationAngle;
using GpuManager = Mediapipe.Unity.GpuManager;
using EggBasket.Core;
using UnityEngine;
using UnityEngine.Networking;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace EggBasket.Platform
{
    public enum CameraStatus { Off, Permission, Starting, Loading, On, Error }

    /// <summary>Latest hand sample in mirrored ("selfie") image space: x 0 = child's left … 1 = child's right.</summary>
    public struct HandSample
    {
        public bool Visible;
        public float X, Y;
        public bool Open;
        /// <summary>True while the index finger is curled and we follow the knuckle instead of the tip.</summary>
        public bool UsingKnuckle;
        /// <summary>Which fingers are held up (for the "show me the number" control).</summary>
        public Fingers Fingers;
        public float Time;
    }

    /// <summary>
    /// Front camera → MediaPipe HandLandmarker (homuler MediaPipeUnityPlugin, LIVE_STREAM, CPU).
    /// By default the basket follows the INDEX FINGERTIP (landmark 8). If the finger is curled we follow the
    /// index knuckle (landmark 5) for up to 500 ms, after which the hand counts as not visible.
    /// Palm mode uses the centre of landmarks 0, 5, 9, 13, 17. Camera frames never leave the device.
    /// </summary>
    public sealed class HandTracker : MonoBehaviour
    {
        const string ModelFile = "hand_landmarker.task";
        const float CurledGraceSec = 0.5f;

        public CameraStatus Status { get; private set; } = CameraStatus.Off;
        public string Error { get; private set; } = "";
        public WebCamTexture Camera => _cam;
        /// <summary>Degrees to rotate the camera image for display, and whether to mirror it.</summary>
        public int DisplayRotation => _cam != null ? -_cam.videoRotationAngle : 0;
        public bool DisplayVerticallyMirrored => _cam != null && _cam.videoVerticallyMirrored;
        /// <summary>Average brightness 0..1 of the camera image (for the "too dark" hint), or -1 if unknown.</summary>
        public float Light { get; private set; } = -1;

        public TrackPoint Point = TrackPoint.Finger;
        public HandSide Side = HandSide.Either;

        readonly object _lock = new object();
        readonly HandLock _handLock = new HandLock();
        readonly System.Collections.Generic.List<HandCandidate> _candidates = new System.Collections.Generic.List<HandCandidate>();
        readonly System.Collections.Generic.List<int> _candidateIndex = new System.Collections.Generic.List<int>();
        HandSample _latest;
        float _curledSince = -1;
        float _frameTime; // capture time (Time.unscaledTime) of the frame whose result is being handled

        // Speed measurements. The MediaPipe callback runs on another thread, so it uses a Stopwatch clock.
        static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        struct Sent { public long Ts; public float UnityTime; public double ClockSec; }
        readonly Sent[] _sent = new Sent[16];
        int _sentNext;
        volatile bool _inFlight;
        double _inFlightSince;
        double _lastResultSec = -1;
        int _results;

        /// <summary>Hand-tracking results per second (smoothed), 0 until known.</summary>
        public float DetectFps { get; private set; }
        /// <summary>Camera capture → result delay in milliseconds (smoothed), 0 until known.</summary>
        public float LatencyMs { get; private set; }
        /// <summary>"GPU" or "CPU": where the hand model runs.</summary>
        public string Engine { get; private set; } = "";

        WebCamTexture _cam;
        HandLandmarker _landmarker;
        TextureFramePool _pool;
        Coroutine _loop;
        byte[] _model;
        long _lastTimestamp;
        volatile int _rot; // rotation applied to the camera image; landmarks come back unrotated
        float _nextLightCheck;
        Color32[] _lightBuf;

        public HandSample Latest
        {
            get { lock (_lock) return _latest; }
        }

        /// <summary>Start a new game: the next hand seen becomes the player's hand; other hands are ignored after that.</summary>
        public void ResetHandLock()
        {
            lock (_lock) _handLock.Reset();
        }

        public bool HandLocked
        {
            get { lock (_lock) return _handLock.Locked; }
        }

        public void StartCamera()
        {
            if (_loop != null) return;
            _loop = StartCoroutine(Run());
        }

        public void StopCamera()
        {
            if (_loop != null) StopCoroutine(_loop);
            _loop = null;
            Cleanup();
            Status = CameraStatus.Off;
            lock (_lock) _latest.Visible = false;
        }

        void Cleanup()
        {
            if (_cam != null)
            {
                if (_cam.isPlaying) _cam.Stop();
                Destroy(_cam);
                _cam = null;
            }
            _landmarker?.Close();
            _landmarker = null;
            _pool?.Dispose();
            _pool = null;
            _inFlight = false;
        }

        IEnumerator Run()
        {
            Error = "";
            // 1. Permission
            Status = CameraStatus.Starting;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                var decided = false;
                var cb = new PermissionCallbacks();
                cb.PermissionGranted += _ => decided = true;
                cb.PermissionDenied += _ => decided = true;
                Permission.RequestUserPermission(Permission.Camera, cb);
                while (!decided) yield return null;
                if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
                {
                    Status = CameraStatus.Permission;
                    _loop = null;
                    yield break;
                }
            }
#endif
            // 2. Model (StreamingAssets is inside the APK on Android, so read it with UnityWebRequest).
            Status = CameraStatus.Loading;
            if (_model == null)
            {
                var path = Path.Combine(Application.streamingAssetsPath, ModelFile);
                if (path.Contains("://"))
                {
                    using var req = UnityWebRequest.Get(path);
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success) { Fail("Could not load the hand model: " + req.error); yield break; }
                    _model = req.downloadHandler.data;
                }
                else
                {
                    try { _model = File.ReadAllBytes(path); }
                    catch (Exception e) { Fail("Could not load the hand model: " + e.Message); yield break; }
                }
            }

            // 3. Landmarker: GPU is 2-4x faster for the hand model; fall back to CPU if the phone can't do it.
            var useGpu = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3;
            if (useGpu)
            {
                if (!GpuManager.IsInitialized) yield return GpuManager.Initialize();
                useGpu = GpuManager.IsInitialized && GpuManager.GpuResources != null;
            }
            if (!CreateLandmarker(useGpu) && !(useGpu && CreateLandmarker(false)))
            {
                Fail("Hand tracking could not start: " + Error);
                yield break;
            }

            // 4. Front camera
            string device = null;
            foreach (var d in WebCamTexture.devices)
                if (d.isFrontFacing) { device = d.name; break; }
            if (device == null && WebCamTexture.devices.Length > 0) device = WebCamTexture.devices[0].name;
            if (device == null) { Fail("No camera found."); yield break; }
            _cam = new WebCamTexture(device, 640, 480, 30);
            _cam.Play();
            var waited = 0f;
            while (_cam.width <= 16 && waited < 5f) { waited += Time.unscaledDeltaTime; yield return null; }
            if (_cam.width <= 16) { Fail("The camera did not start."); yield break; }

            _pool = new TextureFramePool(_cam.width, _cam.height, TextureFormat.RGBA32, 4);
            var isFront = true;
            foreach (var d in WebCamTexture.devices) if (d.name == device) isFront = d.isFrontFacing;
            Status = CameraStatus.On;

            // 5. Feed frames
            var feedingSince = Clock.Elapsed.TotalSeconds;
            _results = 0;
            while (true)
            {
                // GPU delegate that never answers: switch to CPU once instead of leaving the child without a basket.
                if (Engine == "GPU" && _results == 0 && Clock.Elapsed.TotalSeconds - feedingSince > 3)
                {
                    Debug.LogWarning("[Hand] no results from the GPU delegate; switching to CPU");
                    _landmarker?.Close();
                    _landmarker = null;
                    _inFlight = false;
                    if (!CreateLandmarker(false)) { Fail("Hand tracking could not start: " + Error); yield break; }
                    feedingSince = Clock.Elapsed.TotalSeconds;
                }
                // Only send a frame when the previous one is done, so the model always works on the newest picture.
                var busy = _inFlight && Clock.Elapsed.TotalSeconds - _inFlightSince < 0.5;
                if (!_cam.didUpdateThisFrame || busy || !_pool.TryGetTextureFrame(out var frame))
                {
                    yield return null;
                    continue;
                }
                var capturedAt = Time.unscaledTime;
                var capturedClock = Clock.Elapsed.TotalSeconds;
                // Mirror the front camera so x matches what the child sees in a mirror.
                var rotation = (RotationAngle)(((_cam.videoRotationAngle % 360) + 360) % 360);
                var xf = ImageTransformationOptions.Build(isFront, _cam.videoVerticallyMirrored, rotation);
                var req = frame.ReadTextureAsync(_cam, xf.flipHorizontally, xf.flipVertically);
                yield return new WaitUntil(() => req.done);
                if (req.hasError) { frame.Release(); continue; }
                var image = frame.BuildCPUImage();
                frame.Release();
                var ts = (long)(Time.realtimeSinceStartupAsDouble * 1000);
                if (ts <= _lastTimestamp) ts = _lastTimestamp + 1; // MediaPipe needs strictly increasing timestamps
                _lastTimestamp = ts;
                _rot = (int)xf.rotationAngle;
                lock (_lock)
                {
                    _sent[_sentNext] = new Sent { Ts = ts, UnityTime = capturedAt, ClockSec = capturedClock };
                    _sentNext = (_sentNext + 1) % _sent.Length;
                }
                _inFlight = true;
                _inFlightSince = Clock.Elapsed.TotalSeconds;
                try
                {
                    _landmarker.DetectAsync(image, ts, new ImageProcessingOptions(rotationDegrees: (int)xf.rotationAngle));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Hand] detect failed: " + e.Message);
                    _inFlight = false;
                }
                CheckLight();
            }
        }

        bool CreateLandmarker(bool gpu)
        {
            try
            {
                var options = new HandLandmarkerOptions(
                    new BaseOptions(gpu ? BaseOptions.Delegate.GPU : BaseOptions.Delegate.CPU, modelAssetBuffer: _model),
                    RunningMode.LIVE_STREAM,
                    // One hand: MediaPipe then keeps tracking that hand frame to frame and only runs the (slow) palm search
                    // when it is lost. With 2 it searches for a second palm on every frame, which made the basket lag.
                    // Other hands are still refused by the hand lock.
                    numHands: 1,
                    minHandDetectionConfidence: 0.5f,
                    minHandPresenceConfidence: 0.5f,
                    minTrackingConfidence: 0.5f,
                    resultCallback: OnResult);
                _landmarker = gpu ? HandLandmarker.CreateFromOptions(options, GpuManager.GpuResources) : HandLandmarker.CreateFromOptions(options);
                Engine = gpu ? "GPU" : "CPU";
                Debug.Log("[Hand] landmarker on " + Engine);
                return true;
            }
            catch (Exception e)
            {
                Error = e.Message;
                Debug.LogWarning("[Hand] " + (gpu ? "GPU" : "CPU") + " landmarker failed: " + e.Message);
                _landmarker = null;
                return false;
            }
        }

        /// <summary>MediaPipe thread: find when this frame was captured and update the speed numbers.</summary>
        void NoteResult(long timestamp)
        {
            var now = Clock.Elapsed.TotalSeconds;
            lock (_lock)
            {
                for (var i = 0; i < _sent.Length; i++)
                {
                    if (_sent[i].Ts != timestamp) continue;
                    _frameTime = _sent[i].UnityTime;
                    var latency = (float)((now - _sent[i].ClockSec) * 1000);
                    LatencyMs = LatencyMs <= 0 ? latency : LatencyMs * 0.9f + latency * 0.1f;
                    break;
                }
                if (_lastResultSec > 0)
                {
                    var gap = now - _lastResultSec;
                    if (gap > 1e-3)
                    {
                        var fps = (float)(1 / gap);
                        DetectFps = DetectFps <= 0 ? fps : DetectFps * 0.9f + fps * 0.1f;
                    }
                }
                _lastResultSec = now;
                _results++;
            }
            _inFlight = false;
        }

        void Fail(string message)
        {
            Error = message;
            Status = CameraStatus.Error;
            Debug.LogWarning("[Hand] " + message);
            Cleanup();
            _loop = null;
        }

        /// <summary>Called by MediaPipe on its own thread: pick a hand, compute the tracked point, store it.</summary>
        void OnResult(HandLandmarkerResult result, Mediapipe.Image image, long timestamp)
        {
            NoteResult(timestamp);
            var sample = new HandSample { Time = _frameTime };
            var hands = result.handLandmarks;
            if (hands != null && hands.Count > 0)
            {
                // Candidates (only the chosen side, if grown-ups picked one), then keep following the locked hand.
                _candidates.Clear();
                _candidateIndex.Clear();
                for (var i = 0; i < hands.Count; i++)
                {
                    var hl = hands[i].landmarks;
                    if (hl == null || hl.Count < 21) continue;
                    var label = result.handedness != null && i < result.handedness.Count && result.handedness[i].categories.Count > 0
                        ? result.handedness[i].categories[0].categoryName : "";
                    if ((Side == HandSide.Left && label != "Left") || (Side == HandSide.Right && label != "Right")) continue;
                    var dx = hl[9].x - hl[0].x;
                    var dy = hl[9].y - hl[0].y;
                    _candidates.Add(new HandCandidate
                    {
                        Label = label ?? "",
                        X = (hl[0].x + hl[9].x) / 2f,
                        Y = (hl[0].y + hl[9].y) / 2f,
                        Size = Mathf.Sqrt(dx * dx + dy * dy),
                    });
                    _candidateIndex.Add(i);
                }
                int chosen;
                lock (_lock) chosen = _handLock.Pick(_candidates, timestamp / 1000.0);
                var pick = chosen >= 0 ? _candidateIndex[chosen] : -1;
                if (pick >= 0)
                {
                    var lm = hands[pick].landmarks;
                    if (lm != null && lm.Count >= 21) FillSample(ref sample, lm);
                    if (sample.Visible) Upright(_rot, ref sample.X, ref sample.Y);
                }
            }
            lock (_lock)
            {
                if (!sample.Visible) _curledSince = -1;
                _latest = sample;
            }
        }

        void FillSample(ref HandSample s, System.Collections.Generic.List<Mediapipe.Tasks.Components.Containers.NormalizedLandmark> lm)
        {
            float Dist(int a, int b)
            {
                var dx = lm[a].x - lm[b].x;
                var dy = lm[a].y - lm[b].y;
                return Mathf.Sqrt(dx * dx + dy * dy);
            }
            bool Extended(int tip, int pip) => Dist(tip, 0) > Dist(pip, 0) * 1.05f;

            var extended = 0;
            if (Extended(8, 6)) extended++;
            if (Extended(12, 10)) extended++;
            if (Extended(16, 14)) extended++;
            if (Extended(20, 18)) extended++;
            s.Open = extended >= 3;
            var fingers = Fingers.None;
            if (Extended(8, 6)) fingers |= Fingers.Index;
            if (Extended(12, 10)) fingers |= Fingers.Middle;
            if (Extended(16, 14)) fingers |= Fingers.Ring;
            if (Extended(20, 18)) fingers |= Fingers.Pinky;
            // Thumb is up/out when its tip is further from the pinky knuckle than its middle joint is, and it isn't
            // tucked against the index knuckle (a closed fist).
            if (Dist(4, 17) > Dist(3, 17) * 1.1f && Dist(4, 5) > Dist(5, 9) * 0.9f) fingers |= Fingers.Thumb;
            s.Fingers = fingers;
            s.Visible = true;

            if (Point == TrackPoint.Palm)
            {
                s.X = (lm[0].x + lm[5].x + lm[9].x + lm[13].x + lm[17].x) / 5f;
                s.Y = (lm[0].y + lm[5].y + lm[9].y + lm[13].y + lm[17].y) / 5f;
                return;
            }

            // Index fingertip, or the knuckle while the finger is curled (for at most CurledGraceSec).
            if (Extended(8, 6))
            {
                _curledSince = -1;
                s.X = lm[8].x;
                s.Y = lm[8].y;
                return;
            }
            if (_curledSince < 0) _curledSince = _frameTime;
            if (_frameTime - _curledSince <= CurledGraceSec)
            {
                s.UsingKnuckle = true;
                s.X = lm[5].x;
                s.Y = lm[5].y;
                return;
            }
            s.Visible = false;
        }

        /// <summary>
        /// MediaPipe reports landmarks in the coordinates of the input image before ImageProcessingOptions rotation.
        /// Phones held upright give 90/270, so turn the point into screen-upright coordinates.
        /// (Direction to be confirmed on a real device: if the basket moves opposite, swap the 90/270 cases.)
        /// </summary>
        static void Upright(int rot, ref float x, ref float y)
        {
            float ox = x, oy = y;
            switch (rot)
            {
                case 90: x = 1 - oy; y = ox; break;
                case 180: x = 1 - ox; y = 1 - oy; break;
                case 270: x = oy; y = 1 - ox; break;
            }
        }

        void CheckLight()
        {
            if (Time.unscaledTime < _nextLightCheck || _cam == null) return;
            _nextLightCheck = Time.unscaledTime + 5f; // reading camera pixels is slow, so check rarely
            try
            {
                _lightBuf = _cam.GetPixels32(_lightBuf);
                long sum = 0;
                var step = Mathf.Max(1, _lightBuf.Length / 400);
                var n = 0;
                for (var i = 0; i < _lightBuf.Length; i += step) { var c = _lightBuf[i]; sum += (c.r * 3 + c.g * 6 + c.b) / 10; n++; }
                Light = n > 0 ? sum / (255f * n) : -1;
            }
            catch (Exception) { Light = -1; }
        }

        void OnDestroy() => StopCamera();

        void OnApplicationPause(bool paused)
        {
            if (_cam == null) return;
            if (paused) _cam.Pause();
            else _cam.Play();
        }
    }
}
