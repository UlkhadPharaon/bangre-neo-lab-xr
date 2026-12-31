using System;
using System.IO;
using NeoXR.Tracking;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    [DisallowMultipleComponent]
    public sealed class ProviderBench : MonoBehaviour
    {
        [SerializeField] private ARCameraManager cameraManager;
        [SerializeField] private Transform marker;
        [SerializeField] private GameObject pausedPanel;
        [SerializeField] private Text statusLabel;
        private MonoTrackingValidator validator;
        private BenchTrace trace;
        private long sequence;
        public long Frames { get; private set; }
        public bool Capture { get; set; } = true;
        public Pose? StablePose { get; private set; }
        public string Profile { get; set; } = "p1a";
        private bool sawProviderTracking;
        private bool placed;
        public bool RoomMode { get; set; }
        private ARAnchor roomAnchor;
        private bool roomPlaced, anchored;
        private string anchorState;
        private Quaternion previousAnchor = Quaternion.identity;
        private bool stopped;
        private string lastStatus;
        private bool cameraConfigurationLogged;

        public void Configure(ARCameraManager camera, Transform worldMarker, GameObject panel, Text label)
        {
            cameraManager = camera;
            marker = worldMarker;
            pausedPanel = panel;
            statusLabel = label;
        }

        private void OnEnable()
        {
            if (!cameraManager || !marker || !pausedPanel || !statusLabel)
            {
                Debug.LogError("[NeoXR] Invalid ProviderBench scene wiring.", this);
                enabled = false;
                return;
            }
            validator = new MonoTrackingValidator(Profile == "p1a" ? "unity-camera-v1" : Profile);
            sequence = 0;
            sawProviderTracking = placed = stopped = cameraConfigurationLogged = false;
            lastStatus = null;
            var fileName = $"neoxr-{Profile}-{DateTime.UtcNow:yyyyMMddTHHmmssfff}-{Guid.NewGuid():N}.csv";
            if (Capture) trace = new BenchTrace(Path.Combine(Application.persistentDataPath, fileName));
            cameraManager.frameReceived += OnCameraFrame;
            SetOutput(false, "Waiting for ARCore and a fresh camera image");
            Debug.Log($"[NeoXR] profile={Profile} trace={fileName}");
        }

        private void OnDisable()
        {
            StablePose = null;
            if (marker) marker.gameObject.SetActive(false);
            if (pausedPanel) pausedPanel.SetActive(true);
            if (cameraManager) cameraManager.frameReceived -= OnCameraFrame;
            trace?.Dispose();
            trace = null;
            validator = null;
        }

        private void OnApplicationPause(bool paused)
        {
            stopped = paused;
            if (validator == null) return;
            ResetGeneration();
            SetOutput(false, paused ? "Application paused" : "Waiting for fresh tracking");
        }

        private static long NowNs() => (long)(Time.realtimeSinceStartupAsDouble * 1_000_000_000d);

        private void OnCameraFrame(ARCameraFrameEventArgs args)
        {
            if (stopped || validator == null) return;
            var sample = validator.ObserveCamera(validator.Generation, ++sequence, args.timestampNs, NowNs());
            if (sample.IsUnique) Frames++;
            trace?.Write(sample.Stamp, sample.Reason);
            if (sample.IsUnique && !cameraConfigurationLogged && cameraManager.currentConfiguration is { } config)
            {
                cameraConfigurationLogged = true;
                Debug.Log($"[NeoXR] camera facing={cameraManager.currentFacingDirection} config={config}");
            }
            if (sample.Reason == InvalidReason.SourceTimestampReset || sample.Reason == InvalidReason.ObservationClockReset)
            {
                ResetGeneration();
                SetOutput(false, "Camera clock reset — waiting for fresh tracking");
            }
        }

        private void LateUpdate()
        {
            if (stopped || validator == null) return;
            var now = NowNs();
            var provider = ARSession.state == ARSessionState.SessionTracking;
            if (!provider && sawProviderTracking) ResetGeneration();
            sawProviderTracking = provider;
            // One observation per Unity frame; no invented catch-up samples after a stall.
            var t = cameraManager.transform;
            var pose = new Pose(t.position, t.rotation);
            if (placed && validator.GetValidityAt(now) != InvalidReason.None &&
                !validator.CanBridgeRenderGap(now)) ResetGeneration();
            var heartbeat = validator.ObserveHeartbeat(validator.Generation, ++sequence, now,
                provider ? ProviderTrackingState.Tracking : ProviderTrackingState.NotTracking,
                ARSession.notTrackingReason.ToString(), pose);
            trace?.Write(heartbeat.Stamp, heartbeat.Reason, heartbeat);
            if (Profile != "lab" && trace != null && (trace.Error != null || trace.Dropped > 0))
            {
                SetOutput(false, "Trace capture interrupted — run is not scorable");
                return;
            }
            if (!provider || !validator.TryGetPose(now, out var validPose))
            {
                // Without a fixture alignment check no previously shown marker may survive loss.
                if (placed) ResetGeneration();
                SetOutput(false, provider ? "Waiting for fresh camera and pose" : ARSession.state.ToString());
                return;
            }
            if (!placed && !validator.IsStableAt(now))
            {
                SetOutput(false, "Stabilizing ARCore tracking");
                return;
            }
            if (!placed)
            {
                if (!RoomMode || !roomPlaced)
                {
                    marker.position = validPose.position + validPose.rotation * Vector3.forward * 1.5f;
                    if (RoomMode)
                    {
                        roomPlaced = true;
                        RequestAnchor(new Pose(marker.position, Quaternion.identity));
                    }
                }
                placed = true;
            }
            // Only camera validity gates the eyes and hands. Never await an anchor here.
            StablePose = validPose;
            bool ready = roomAnchor && roomAnchor.isActiveAndEnabled &&
                         roomAnchor.trackingState == TrackingState.Tracking;
            if (RoomMode)
            {
                string state = ready ? "tracked" : anchored ? "lost" : "session-fixed";
                if (state != anchorState)
                {
                    anchorState = state;
                    Debug.Log($"[NeoXR] cube={state} pending={roomAnchor?.pending} position={marker.position:F3}");
                }
            }
            if (ready)
            {
                anchored = true;
                var anchor = roomAnchor.transform;
                marker.SetPositionAndRotation(anchor.position,
                    anchor.rotation * Quaternion.Inverse(previousAnchor) * marker.rotation);
                previousAnchor = anchor.rotation;
            }
            SetOutput(true, "Tracking", CubeVisible(true, anchored, ready));
        }

        public static bool CubeVisible(bool validPose, bool previouslyAnchored, bool ready)
            => validPose && (!previouslyAnchored || ready);

        private async void RequestAnchor(Pose pose)
        {
            try
            {
                var manager = cameraManager.transform.root.GetComponent<ARAnchorManager>();
                if (!manager || !manager.isActiveAndEnabled || manager.subsystem?.running != true)
                {
                    Debug.LogWarning("[NeoXR] Anchor subsystem unavailable, retaining session placement");
                    return;
                }
                var result = await manager.TryAddAnchorAsync(pose);
                if (!this) return;
                if (result.status.IsSuccess()) roomAnchor = result.value;
                Debug.Log($"[NeoXR] anchor result={result.status} id={roomAnchor?.trackableId} state={roomAnchor?.trackingState} pending={roomAnchor?.pending}");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[NeoXR] Anchor request failed, retaining session placement: " + e.Message);
            }
        }

        private void ResetGeneration()
        {
            validator.BeginGeneration();
            sawProviderTracking = false;
            placed = false;
            cameraConfigurationLogged = false;
        }

        private void SetOutput(bool tracking, string status, bool showMarker = true)
        {
            if (!tracking) StablePose = null;
            bool visible = tracking && showMarker;
            if (marker.gameObject.activeSelf != visible) marker.gameObject.SetActive(visible);
            if (pausedPanel.activeSelf == tracking) pausedPanel.SetActive(!tracking);
            if (status == lastStatus) return;
            lastStatus = status;
            statusLabel.text = status;
            Debug.Log($"[NeoXR] epoch={validator.WorldEpoch} observed_ns={NowNs()} tracking={tracking} status={status}");
        }
    }
}
