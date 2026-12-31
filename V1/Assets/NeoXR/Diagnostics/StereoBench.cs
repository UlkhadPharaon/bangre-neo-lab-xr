using NeoXR.Tracking;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    // AR roots are inactive in the scene. Render control never starts the AR session.
    [DefaultExecutionOrder(500)]
    public sealed class StereoBench : MonoBehaviour
    {
        [SerializeField] private ARSession session;
        [SerializeField] private Camera source;
        [SerializeField] private ProviderBench provider;
        [SerializeField] private Transform marker;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text badge;
        private Camera left, right;
        private BenchStereo rig;
        private bool control;
        private int width, height;
        private ARPlaneManager planes;
        private double nextPlaneReport;
        private PerceptionSchedule schedule;
        private HandBench hands;
        private AROcclusionManager depth;
        private RoomStereo room;

        public void Configure(ARSession ar, Camera camera, ProviderBench bench, Transform target, GameObject pause, Text caption)
        {
            session = ar;
            source = camera;
            provider = bench;
            marker = target;
            panel = pause;
            badge = caption;
        }

        private static string Preset()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            string mode = intent.Call<string>("getStringExtra", "neoPreset");
            if (mode is "render" or "mono" or "stereo" or "planes" or "hands" or "depth" or "combined" or "room") return mode;
#endif
            return "lab";
        }

        private void Awake()
        {
            string mode = Preset();
            if (mode == "lab")
            {
                badge.GetComponentInParent<Canvas>().enabled = false;
                gameObject.AddComponent<LabDirector>().Setup(session, source, provider, marker, badge);
                enabled = false;
                return;
            }
            control = mode == "render";
            Application.targetFrameRate = mode == "room" ? 30 : 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            badge.text = $"BENCH   /   {mode.ToUpperInvariant()}   /   NOT FOR WEAR";
            Debug.Log($"[NeoXR] P1B preset={mode} target={Application.targetFrameRate} calibration=uncalibrated-v1 mapping=identity");
            if (mode == "combined") schedule = new PerceptionSchedule();
            if (mode == "planes" || schedule != null)
            {
                // Match mono camera rendering; configure before activating the XR Origin.
                planes = source.transform.root.gameObject.AddComponent<ARPlaneManager>();
                planes.enabled = schedule == null;
                planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
            }
            if (mode == "room")
            {
                left = Eye("Left", 0);
                right = Eye("Right", .5f);
                UpdateProjection();
                room = gameObject.AddComponent<RoomStereo>();
                room.Setup(source, left, right);
                provider.RoomMode = true;
                source.transform.root.gameObject.AddComponent<ARAnchorManager>();
            }
            if (mode == "hands" || schedule != null || room)
            {
                hands = gameObject.AddComponent<HandBench>();
                hands.Schedule = schedule;
                if (room) hands.EnableOverlay(source);
                hands.Configure(source.GetComponent<ARCameraManager>(), provider, marker, badge);
            }
            if (mode == "depth" || schedule != null)
            {
                depth = source.gameObject.AddComponent<AROcclusionManager>();
                depth.enabled = schedule == null;
                var probe = gameObject.AddComponent<DepthBench>();
                probe.Schedule = schedule;
                probe.Configure(depth, provider, badge);
            }
            if (control || mode == "stereo")
            {
                source.GetComponent<ARCameraBackground>().enabled = false;
                source.enabled = false;
                left = Eye("Left", 0);
                right = Eye("Right", 0.5f);
                UpdateProjection();
            }
            if (control)
            {
                panel.SetActive(false);
                marker.position = Vector3.forward * 1.5f;
                marker.gameObject.SetActive(true);
                return;
            }
            provider.Profile = "p1b-" + mode + "-uncalibrated-v1";
            session.gameObject.SetActive(true);
            source.transform.root.gameObject.SetActive(true);
            provider.gameObject.SetActive(true);
            if (room) StartCoroutine(RoomCheck());
        }

        // Only a one-shot local test flag enables saving rendered frames.
        // Never record on ordinary launches or while the app is backgrounded.
        private System.Collections.IEnumerator RoomCheck()
        {
            var dir = Application.persistentDataPath;
            var flag = System.IO.Path.Combine(dir, "room-check.once");
            bool capture = System.IO.File.Exists(flag);
            if (capture) System.IO.File.Delete(flag);
            var endFrame = new WaitForEndOfFrame();
            int saved = 0, best = 0;
            double next = 0;
            while (true)
            {
                yield return endFrame;
                if (!Application.isFocused || !provider.StablePose.HasValue) continue;
                double now = Time.realtimeSinceStartupAsDouble;
                if (now < next) continue;
                next = now + 1;
                int count = hands.OverlayCount;
                Debug.Log($"[NeoXR] room depth={room.DepthActive} cube={marker.gameObject.activeSelf} xyz={marker.position:F3} yaw={marker.eulerAngles.y:F1} overlays={count} pinch={hands.Pinched}");
                int score = count + (hands.Pinched ? 3 : 0);
                if (!capture || saved >= 5 || (saved >= 2 && score <= best)) continue;
                best = Mathf.Max(best, score);
                var frame = ScreenCapture.CaptureScreenshotAsTexture();
                if (!frame) continue;
                string path = System.IO.Path.Combine(dir, $"room-check-{System.DateTime.UtcNow:yyyyMMddHHmmss}-{saved++}.jpg");
                System.IO.File.WriteAllBytes(path, frame.EncodeToJPG(88));
                Destroy(frame);
                Debug.Log("[NeoXR] check saved " + System.IO.Path.GetFileName(path));
            }
        }

        private Camera Eye(string side, float x)
        {
            var eye = new GameObject(side + " virtual eye").AddComponent<Camera>();
            eye.transform.SetParent(transform, false);
            eye.rect = new Rect(x, 0, .5f, 1);
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(.035f, .05f, .07f);
            eye.allowHDR = eye.allowMSAA = false;
            eye.nearClipPlane = BenchStereo.Near;
            eye.farClipPlane = BenchStereo.Far;
            return eye;
        }

        private void UpdateProjection()
        {
            width = Screen.width;
            height = Screen.height;
            // Workload only, not measured viewer optics or camera extrinsics.
            rig = new BenchStereo(Pose.identity, .064f, width * .5f / height, 3f);
            left.projectionMatrix = rig.LeftProjection;
            right.projectionMatrix = rig.RightProjection;
        }

        private void ReportPlanes()
        {
            if (!provider.StablePose.HasValue || !planes.isActiveAndEnabled)
            {
                if (nextPlaneReport != 0) badge.text = "PLANES PAUSED   /   NOT FOR WEAR";
                nextPlaneReport = 0;
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextPlaneReport) return;
            nextPlaneReport = now + 1;
            int horizontal = 0, vertical = 0;
            foreach (var plane in planes.trackables)
            {
                if (plane.trackingState != TrackingState.Tracking || plane.subsumedBy ||
                    !(plane.size.x > 0 && plane.size.y > 0)) continue;
                if (plane.alignment == PlaneAlignment.Vertical) vertical++;
                else if (plane.alignment == PlaneAlignment.HorizontalUp ||
                         plane.alignment == PlaneAlignment.HorizontalDown) horizontal++;
            }
            badge.text = $"PLANES   H {horizontal}   V {vertical}   /   NOT FOR WEAR";
            Debug.Log($"[NeoXR] planes mode={planes.currentDetectionMode} horizontal={horizontal} vertical={vertical}");
        }

        private void LateUpdate()
        {
            if (schedule != null)
            {
                var before = schedule.Current;
                schedule.Step(Time.realtimeSinceStartupAsDouble, provider.StablePose.HasValue,
                    hands.Busy, Time.unscaledDeltaTime);
                bool scanning = schedule.Current == PerceptionSchedule.Phase.Scan;
                bool interacting = schedule.Current == PerceptionSchedule.Phase.Interact;
                if (!interacting && depth.enabled) depth.enabled = false;
                if (before != schedule.Current) planes.enabled = scanning;
                if (interacting && !depth.enabled && before != schedule.Current) depth.enabled = true;
                if (before != schedule.Current)
                {
                    nextPlaneReport = 0;
                    badge.text = interacting ? "INTERACT / NOT FOR WEAR" : "SCAN OR WAIT / NOT FOR WEAR";
                    Debug.Log($"[NeoXR] combined phase={schedule.Current}");
                }
                if (scanning) ReportPlanes();
                else if (interacting && !hands.enabled) badge.text = "HANDS UNAVAILABLE / NOT FOR WEAR";
            }
            else if (planes) ReportPlanes();
            if (!left) return;
            if (width != Screen.width || height != Screen.height) UpdateProjection();
            if (!rig.TryViews(control ? Pose.identity : provider.StablePose, out var l, out var r))
            {
                left.cullingMask = right.cullingMask = 0;
                return;
            }
            left.cullingMask = right.cullingMask = source.cullingMask;
            left.transform.SetPositionAndRotation(l.position, l.rotation);
            right.transform.SetPositionAndRotation(r.position, r.rotation);
            if (room) room.Present();
        }
    }
}
