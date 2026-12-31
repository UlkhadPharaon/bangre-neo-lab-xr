using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("BangreNeoLab.Stereo.Tests")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("NeoXR.Tracking.EditModeTests")]

namespace BangreNeoLab.Hands
{
    // Single-caller inference backend. Inputs and decoded scratch are private; each returned observation
    // is a value copy. No camera, scene, or interaction ownership belongs to this class.
    sealed class DualHandInference : IDisposable
    {
        const int k_LandmarkSize = 224;
        const float k_ReferencePalmMeters = 0.055f; // Diagnostic fit only; not a user calibration.
        readonly Worker m_Detector, m_Landmarker;
        readonly Tensor<float> m_DetectorInput, m_LandmarkInput;
        readonly float[] m_DetectorPixels = new float[PalmDecoder.InputSize * PalmDecoder.InputSize * 3];
        readonly float[] m_LandmarkPixels = new float[k_LandmarkSize * k_LandmarkSize * 3];
        readonly float[] m_Boxes = new float[PalmDecoder.AnchorCount * PalmDecoder.ValuesPerAnchor];
        readonly float[] m_Scores = new float[PalmDecoder.AnchorCount];
        readonly float[] m_ImageValues = new float[HandGeometry.JointCount * 3];
        readonly float[] m_MetricValues = new float[HandGeometry.JointCount * 3];
        readonly float[] m_Presence = new float[1], m_Handedness = new float[1];
        readonly Vector2[] m_Anchors = PalmDecoder.CreateAnchors();
        readonly Vector2[] m_Pixels = new Vector2[HandGeometry.JointCount];
        internal float ShapeGap => Vector3.Distance(m_Metric[4],m_Metric[8])/k_ReferencePalmMeters;
        readonly Vector3[] m_Metric = new Vector3[HandGeometry.JointCount];
        bool m_DisposalSafe = true;
        readonly bool cpu;
        NativeArray<float> palmPixels, jointPixels;

        IntPtr detectorHandle,landmarkHandle;
        internal bool Native => landmarkHandle!=IntPtr.Zero;
        [DllImport("neohand")] static extern IntPtr neo_open(byte[] bytes,int length,int palm);
        [DllImport("neohand")] static extern void neo_close(IntPtr handle);
        [DllImport("neohand")] static extern int neo_run(IntPtr handle,[In] float[] input,int size,
            [Out] float[] a,[Out] float[] b,[Out] float[] c,[Out] float[] d);

        DualHandInference()
        {
            cpu=true;
            palmPixels=new NativeArray<float>(m_DetectorPixels.Length,Allocator.Persistent);
            jointPixels=new NativeArray<float>(m_LandmarkPixels.Length,Allocator.Persistent);
        }

        internal static async Task<DualHandInference> OpenNative(byte[] palm,byte[] joints)
        {
            var m=new DualHandInference();
            try
            {
                await Task.Run(() => {
                    m.detectorHandle=neo_open(palm,palm.Length,1);
                    m.landmarkHandle=neo_open(joints,joints.Length,0);
                    if(!m.Native || m.detectorHandle==IntPtr.Zero) throw new InvalidOperationException("Hand model init failed");
                    m.Infer(true);
                    m.Infer(false);
                });
                return m;
            }
            catch { m.Dispose(); throw; }
        }

        internal double NativeMs {get;private set;}
        void Infer(bool detector)
        {
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            int ok=detector ? neo_run(detectorHandle,m_DetectorPixels,PalmDecoder.InputSize,m_Boxes,m_Scores,null,null)
                : neo_run(landmarkHandle,m_LandmarkPixels,k_LandmarkSize,m_ImageValues,m_Presence,m_Handedness,m_MetricValues);
            NativeMs=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            if(ok!=1) throw new InvalidOperationException("Unexpected native hand outputs");
        }

        public bool Prepare(UnityEngine.XR.ARSubsystems.XRCpuImage image, HandRegion? crop,out float light)
        {
            int size=crop.HasValue?k_LandmarkSize:PalmDecoder.InputSize;
            return HandPixels.TrySample(image,crop,size,crop.HasValue?jointPixels:palmPixels,out light);
        }

        // These are consecutive wall-clock phases. Readback includes queued GPU work,
        // transfer and wait for continuation; it is not exclusive GPU execution time.
        public readonly struct PassTiming
        {
            public readonly double PrepareMs, SubmitMs, ReadbackMs, DecodeMs;

            public PassTiming(double prepareMs, double submitMs, double readbackMs, double decodeMs)
            {
                PrepareMs = prepareMs;
                SubmitMs = submitMs;
                ReadbackMs = readbackMs;
                DecodeMs = decodeMs;
            }

            public static PassTiming operator +(PassTiming a, PassTiming b) => new(
                a.PrepareMs + b.PrepareMs, a.SubmitMs + b.SubmitMs,
                a.ReadbackMs + b.ReadbackMs, a.DecodeMs + b.DecodeMs);
        }

        public PassTiming LastDetectorTiming { get; private set; }
        public PassTiming LastLandmarkTiming { get; private set; }

        public readonly struct Observation
        {
            public readonly bool Valid;
            public readonly HandRegion Region;
            public readonly float Handedness, Presence, FitError, Depth;

            public Observation(HandRegion region, float handedness, float presence, float fitError, float depth)
            {
                // FitPosition can return a zero origin or infinite residual for a degenerate
                // projection. Keep the diagnostics, but never count it as a tracked ROI.
                Valid = float.IsFinite(fitError) && fitError >= 0f && float.IsFinite(depth) && depth > 0f;
                Region = region;
                Handedness = handedness;
                Presence = presence;
                FitError = fitError;
                Depth = depth;
            }
        }

        public DualHandInference(ModelAsset detector, ModelAsset landmarker, bool useCpu=false)
        {
            cpu=useCpu;
            if (!cpu && (!SystemInfo.supportsComputeShaders || !SystemInfo.supportsAsyncGPUReadback || !SystemInfo.supportsGraphicsFence))
                throw new NotSupportedException("The GPUCompute probe needs compute, async GPU readback and graphics fences.");
            var detectorModel = ModelLoader.Load(detector);
            var landmarkModel = ModelLoader.Load(landmarker);
            RequireOutputs(detectorModel, 2);
            RequireOutputs(landmarkModel, 4);
            try
            {
                var backend=cpu ? BackendType.CPU : BackendType.GPUCompute;
                m_Detector = new Worker(detectorModel, backend);
                m_Landmarker = new Worker(landmarkModel, backend);
                m_DetectorInput = new Tensor<float>(new TensorShape(1, PalmDecoder.InputSize, PalmDecoder.InputSize, 3));
                m_LandmarkInput = new Tensor<float>(new TensorShape(1, k_LandmarkSize, k_LandmarkSize, 3));
                if(cpu)
                {
                    palmPixels=new NativeArray<float>(m_DetectorPixels.Length,Allocator.Persistent);
                    jointPixels=new NativeArray<float>(m_LandmarkPixels.Length,Allocator.Persistent);
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        static void RequireOutputs(Model model, int count)
        {
            if (model.outputs.Count != count)
                throw new InvalidOperationException("Unexpected hand model output count.");
            for (var index = 0; index < count; index++)
            {
                var name = index == 0 ? "Identity" : $"Identity_{index}";
                if (!model.outputs.Exists(output => output.name == name))
                    throw new InvalidOperationException($"Missing hand model output {name}.");
            }
        }

        public async Task<(int count, HandRegion first, HandRegion second)> Detect(
            NativeArray<byte> rgba, int width, int height,HandRegion? tracked=null)
        {
            var start = Time.realtimeSinceStartupAsDouble;
            var letterbox = Letterbox.Fit(width, height, PalmDecoder.InputSize);
            if(!rgba.IsCreated && Native) palmPixels.CopyTo(m_DetectorPixels);
            else if(!rgba.IsCreated && cpu) m_DetectorInput.Upload(palmPixels);
            else
            {
                ImageSampler.SampleLetterbox(rgba, width, height, letterbox, m_DetectorPixels);
                if(!Native) m_DetectorInput.Upload(m_DetectorPixels);
            }
            var prepared = Time.realtimeSinceStartupAsDouble;
            double submitted;
            if(Native)
            {
                submitted=prepared;
                await Task.Run(()=>Infer(true));
            }
            else
            try
            {
                await Submit(m_Detector,m_DetectorInput);
                submitted = Time.realtimeSinceStartupAsDouble;
                if(cpu)
                {
                    await CopyCpu(m_Detector,"Identity",m_Boxes);
                    await CopyCpu(m_Detector,"Identity_1",m_Scores);
                }
                else await Task.WhenAll(CopyOutput(m_Detector, "Identity", m_Boxes),
                    CopyOutput(m_Detector, "Identity_1", m_Scores));
            }
            catch
            {
                await DrainAfterFailure();
                throw;
            }
            var readback = Time.realtimeSinceStartupAsDouble;
            // Exclude the measured palm before ranking candidates, not after
            // taking the two highest logits (often two crops of the same hand).
            if(tracked.HasValue){
                var known=tracked.Value;
                for(int a=0;a<m_Scores.Length;a++){
                    if(m_Scores[a]<-1)continue;
                    var index=a*PalmDecoder.ValuesPerAnchor;
                    var uv=m_Anchors[a]+new Vector2(m_Boxes[index],m_Boxes[index+1])/PalmDecoder.InputSize;
                    var point=known.ImageToCrop(letterbox.ToImage(uv));
                    if((point-new Vector2(.50f,.62f)).sqrMagnitude<.22f*.22f)m_Scores[a]=-100;
                }
            }
            var count = PalmDecoder.DecodeUpToTwo(m_Boxes, m_Scores, m_Anchors, tracked.HasValue?.38f:.45f, 0.3f, out var first, out var second);
            var result = (count, count > 0 ? HandRegion.FromPalm(first, letterbox) : default,
                count > 1 ? HandRegion.FromPalm(second, letterbox) : default);
            LastDetectorTiming = Measure(start, prepared, submitted, readback);
            return result;
        }

        public async Task<Observation> Landmark(NativeArray<byte> rgba, int width, int height,
            HandRegion region, Vector2 focal, Vector2 principal, Vector3[] cameraJoints = null)
        {
            var start = Time.realtimeSinceStartupAsDouble;
            if(!rgba.IsCreated && Native) jointPixels.CopyTo(m_LandmarkPixels);
            else if(!rgba.IsCreated && cpu) m_LandmarkInput.Upload(jointPixels);
            else
            {
                ImageSampler.SampleRegion(rgba, width, height, region, k_LandmarkSize, m_LandmarkPixels);
                if(!Native) m_LandmarkInput.Upload(m_LandmarkPixels);
            }
            var prepared = Time.realtimeSinceStartupAsDouble;
            double submitted;
            if(Native)
            {
                submitted=prepared;
                await Task.Run(()=>Infer(false));
            }
            else
            try
            {
                await Submit(m_Landmarker,m_LandmarkInput);
                submitted = Time.realtimeSinceStartupAsDouble;
                if(cpu)
                {
                    await CopyCpu(m_Landmarker,"Identity_3",m_MetricValues);
                    await CopyCpu(m_Landmarker,"Identity",m_ImageValues);
                    await CopyCpu(m_Landmarker,"Identity_1",m_Presence);
                    await CopyCpu(m_Landmarker,"Identity_2",m_Handedness);
                }
                else await Task.WhenAll(CopyOutput(m_Landmarker, "Identity", m_ImageValues),
                    CopyOutput(m_Landmarker, "Identity_1", m_Presence),
                    CopyOutput(m_Landmarker, "Identity_2", m_Handedness),
                    CopyOutput(m_Landmarker, "Identity_3", m_MetricValues));
            }
            catch
            {
                await DrainAfterFailure();
                throw;
            }
            var readback = Time.realtimeSinceStartupAsDouble;
            var result = Decode(region, width, height, focal, principal, cameraJoints);
            LastLandmarkTiming = Measure(start, prepared, submitted, readback);
            return result;
        }

        static PassTiming Measure(double start, double prepared, double submitted, double readback) => new(
            (prepared - start) * 1000, (submitted - prepared) * 1000, (readback - submitted) * 1000,
            (Time.realtimeSinceStartupAsDouble - readback) * 1000);

        Observation Decode(HandRegion region, int width, int height, Vector2 focal, Vector2 principal, Vector3[] cameraJoints)
        {
            var presence = Probability(m_Presence[0]);
            var handedness = Probability(m_Handedness[0]);
            if (!(presence >= 0.5f) || !float.IsFinite(handedness))
                return default;
            for (var i = 0; i < HandGeometry.JointCount; i++)
            {
                var j = i * 3;
                var pixel = region.CropToImage(new Vector2(m_ImageValues[j], m_ImageValues[j + 1]) / k_LandmarkSize);
                var relative = HandRegion.Rotate(new Vector2(m_MetricValues[j], m_MetricValues[j + 1]), region.rotation);
                if (!float.IsFinite(pixel.x) || !float.IsFinite(pixel.y) ||
                    !float.IsFinite(relative.x) || !float.IsFinite(relative.y) || !float.IsFinite(m_MetricValues[j + 2]))
                    return default;
                m_Pixels[i] = pixel;
                m_Metric[i] = new Vector3(relative.x, relative.y, m_MetricValues[j + 2]);
            }
            var roi = HandRegion.FromLandmarks(m_Pixels);
            var palmSize = HandGeometry.PalmSize(m_Metric);
            if (!(palmSize > 1e-5f) || !float.IsFinite(palmSize) || !float.IsFinite(roi.size) ||
                !(roi.size >= 4f && roi.size <= 2f * Mathf.Max(width, height)))
                return default;
            var scale = k_ReferencePalmMeters / palmSize;
            for (var i = 0; i < m_Metric.Length; i++)
                m_Metric[i] *= scale;
            var position = HandGeometry.FitPosition(m_Pixels, m_Metric, HandGeometry.Palm, focal, principal, out var error);
            var observation = new Observation(roi, handedness, presence, error, position.z);
            if (observation.Valid && cameraJoints != null)
                HandGeometry.PlaceJoints(m_Pixels, m_Metric, position.z, focal, principal, cameraJoints);
            return observation;
        }

        static float Probability(float value) => !float.IsFinite(value) ? float.NaN
            : value < 0f || value > 1f ? PalmDecoder.Sigmoid(value) : value;

        async Awaitable Submit(Worker worker,Tensor input)
        {
            if(!cpu) { worker.Schedule(input); return; }
            var layers=worker.ScheduleIterable(input);
            double start=Time.realtimeSinceStartupAsDouble;
            while(layers.MoveNext())
            {
                if(Time.realtimeSinceStartupAsDouble-start<.005) continue;
                Unity.Jobs.JobHandle.ScheduleBatchedJobs();
                await Awaitable.NextFrameAsync();
                start=Time.realtimeSinceStartupAsDouble;
            }
            Unity.Jobs.JobHandle.ScheduleBatchedJobs();
        }

        static async Awaitable CopyCpu(Worker worker,string name,float[] target)
        {
            if (worker.PeekOutput(name) is not Tensor<float> output || output.count != target.Length)
                throw new InvalidOperationException($"Hand model output {name} has an unexpected type or size.");
            while(!output.IsReadbackRequestDone()) await Awaitable.NextFrameAsync();
            CopyReady(output,target);
        }

        static void CopyReady(Tensor<float> output,float[] target) => output.AsReadOnlySpan().CopyTo(target);

        static async Task CopyOutput(Worker worker,string name,float[] target)
        {
            if(worker.PeekOutput(name) is not Tensor<float> output || output.count!=target.Length)
                throw new InvalidOperationException("Unexpected GPU hand tensor");
            using var copy = (Tensor<float>)await output.ReadbackAndCloneAsync();
            for (var i = 0; i < target.Length; i++)
                target[i] = copy[i];
        }

        async Task DrainAfterFailure()
        {
            if(cpu) return;
            // All armed output tasks are terminal when WhenAll completes. A fence also covers
            // queued work without a readback, e.g. if scheduling failed after some dispatches.
            m_DisposalSafe = false;
            var fence = Graphics.CreateGraphicsFence(GraphicsFenceType.AsyncQueueSynchronisation,
                SynchronisationStageFlags.AllGPUOperations);
            var deadline = Time.realtimeSinceStartupAsDouble + 2;
            while (!fence.passed && Time.realtimeSinceStartupAsDouble < deadline)
                await Awaitable.NextFrameAsync();
            m_DisposalSafe = fence.passed;
        }

        public void Dispose()
        {
            if (!m_DisposalSafe)
                return; // The caller quarantines this instance until process restart.
            if(detectorHandle!=IntPtr.Zero) neo_close(detectorHandle);
            if(landmarkHandle!=IntPtr.Zero) neo_close(landmarkHandle);
            detectorHandle=landmarkHandle=IntPtr.Zero;
            m_Detector?.Dispose();
            m_Landmarker?.Dispose();
            m_DetectorInput?.Dispose();
            m_LandmarkInput?.Dispose();
            if(palmPixels.IsCreated) palmPixels.Dispose();
            if(jointPixels.IsCreated) jointPixels.Dispose();
        }

        public bool CanDispose => m_DisposalSafe;
    }
}
