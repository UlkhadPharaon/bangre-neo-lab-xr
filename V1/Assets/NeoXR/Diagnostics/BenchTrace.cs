using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using NeoXR.Tracking;

namespace NeoXR.Diagnostics
{
    internal sealed class BenchTrace : IDisposable
    {
        private const int Capacity = 1024;
        // Snapshot values only. The writer never touches live Unity objects.
        private readonly BlockingCollection<(ObservationStamp stamp, InvalidReason reason, PoseHeartbeat? heartbeat)> rows = new(Capacity);
        private volatile string error;
        private int dropped;
        public string Error => error;
        public int Dropped => dropped;

        internal BenchTrace(string path)
        {
            var thread = new Thread(() => Drain(path)) { IsBackground = true, Name = "NeoXR Bench Trace" };
            thread.Start();
        }

        internal void Write(ObservationStamp stamp, InvalidReason reason, PoseHeartbeat? heartbeat = null)
        {
            if (error != null || rows.IsAddingCompleted)
                return;
            if (!rows.TryAdd((stamp, reason, heartbeat))) Interlocked.Increment(ref dropped);
        }

        private static string Format(ObservationStamp stamp, InvalidReason reason, PoseHeartbeat? heartbeat)
        {
            var pose = heartbeat?.ValidSessionPose;
            var expiry = heartbeat?.ValidThroughMonotonicNs;
            var time = stamp.SourceTimeNs?.ToString(CultureInfo.InvariantCulture) ?? "";
            var until = expiry?.ToString(CultureInfo.InvariantCulture) ?? "";
            var state = heartbeat?.ProviderState.ToString() ?? "";
            var providerReason = heartbeat?.ProviderReason ?? "";
            var poseColumns = pose.HasValue ? PositionColumns(pose.Value) : ",,,,,,";
            return FormattableString.Invariant(
                $"{stamp.Generation},{stamp.WorldEpoch},{stamp.Source},{stamp.SourceSequence},{time},{stamp.SourceClock},{stamp.ObservedMonotonicNs},{stamp.ObservationClock},{stamp.CalibrationVersion},{state},{providerReason},{reason},{until},{poseColumns}");

        }

        private static string PositionColumns(UnityEngine.Pose p) => FormattableString.Invariant(
            $"{p.position.x:R},{p.position.y:R},{p.position.z:R},{p.rotation.x:R},{p.rotation.y:R},{p.rotation.z:R},{p.rotation.w:R}");

        private void Drain(string path)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 32768);
                using var output = new StreamWriter(stream, new UTF8Encoding(false), 32768);
                output.WriteLine("generation,epoch,source,sequence,source_time_ns,source_clock,observed_ns,observation_clock,calibration,provider_state,provider_reason,validity,valid_through_ns,x_m,y_m,z_m,qx,qy,qz,qw");
                var flushClock = System.Diagnostics.Stopwatch.StartNew();
                while (!rows.IsCompleted)
                {
                    if (rows.TryTake(out var row, 250))
                        output.WriteLine(Format(row.stamp, row.reason, row.heartbeat));
                    if (flushClock.ElapsedMilliseconds >= 250)
                    {
                        output.Flush();
                        flushClock.Restart();
                    }
                }
                if (dropped > 0) output.WriteLine($"# dropped={dropped}");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is FormatException)
            {
                error = ex.Message;
            }
        }

        // Signal without joining the filesystem worker on the Unity main thread.
        public void Dispose() => rows.CompleteAdding();
    }
}
