using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    // Diagnostic only. No depth from a previous frame is applied to a new camera image.
    [DefaultExecutionOrder(600)]
    public sealed class DepthBench : MonoBehaviour
    {
        AROcclusionManager manager;
        ProviderBench provider;
        Text caption;
        readonly RawProbe probe=new();
        double next, report;
        internal PerceptionSchedule Schedule { get; set; }

        public void Configure(AROcclusionManager occlusion, ProviderBench tracking, Text badge)
        {
            manager = occlusion;
            provider = tracking;
            caption = badge;
            manager.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;
            manager.environmentDepthTemporalSmoothingRequested = false;
            manager.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.NoOcclusion;
        }

        void LateUpdate()
        {
            if (!provider.StablePose.HasValue || !manager.isActiveAndEnabled)
            {
                if (Schedule == null) caption.text = "DEPTH PAUSED / NOT FOR WEAR";
                probe.Reset();
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < next || Schedule?.AllowDepth == false) return;
            next = now + .2;
            float z = probe.Read(manager,out int samples);
            if (Schedule == null)
                caption.text = float.IsFinite(z) ? $"RAW CENTER Z  {z:F2} m  /  n={samples}" : "NO FRESH DEPTH / NOT FOR WEAR";
            if (now < report) return;
            report = now + 1;
            Debug.Log($"[NeoXR] depth mode={manager.currentEnvironmentDepthMode} center_n={samples} z_m={z:F3}");
        }

    }
    internal sealed class RawProbe
    {
        readonly int[] center=new int[81];
        double previous;
        public void Reset()=>previous=0;
        public float Read(AROcclusionManager manager,out int count)
        {
            count = 0;
            if (!manager.TryAcquireRawEnvironmentDepthCpuImage(out var depth)) return float.NaN;
            using (depth)
            {
                if (!manager.TryAcquireEnvironmentDepthConfidenceCpuImage(out var confidence)) return float.NaN;
                using (confidence)
                {
                    if (depth.format != XRCpuImage.Format.DepthUint16 || confidence.format != XRCpuImage.Format.OneComponent8 ||
                        depth.width != confidence.width || depth.height != confidence.height || depth.width < 9 || depth.height < 9 ||
                        !PerceptionMath.NewPair(depth.timestamp, confidence.timestamp, previous)) return float.NaN;
                    previous = depth.timestamp;
                    var d = depth.GetPlane(0);
                    var c = confidence.GetPlane(0);
                    for (int y = depth.height/2-4; y <= depth.height/2+4; y++)
                    for (int x = depth.width/2-4; x <= depth.width/2+4; x++)
                    {
                        if (c.data[y*c.rowStride+x*c.pixelStride] < 128) continue;
                        int p = y*d.rowStride+x*d.pixelStride;
                        int mm = d.data[p] | (d.data[p+1] << 8);
                        if (mm > 0) center[count++] = mm;
                    }
                    return PerceptionMath.MedianMeters(center, count);
                }
            }
        }
    }
}
