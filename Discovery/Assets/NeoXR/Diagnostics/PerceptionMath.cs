using UnityEngine;

namespace NeoXR.Diagnostics
{
    public static class PerceptionMath
    {
        public static bool TryScreen(Matrix4x4 m, Vector2 image, out Vector2 screen)
        {
            screen = default;
            float det = m.m00 * m.m11 - m.m01 * m.m10;
            if (!float.IsFinite(det) || Mathf.Abs(det) < 1e-6f) return false;
            float x = image.x - m.m20, y = image.y - m.m21;
            screen = new Vector2((m.m11*x - m.m10*y)/det, (m.m00*y - m.m01*x)/det);
            return float.IsFinite(screen.x) && float.IsFinite(screen.y);
        }

        public static bool NewPair(double depth, double confidence, double previous) =>
            double.IsFinite(depth) && depth > 0 && depth > previous && depth == confidence;

        // Scratch contains only nonzero, confident axial measurements in millimeters.
        public static float MedianMeters(int[] scratch, int count)
        {
            if (count < 3 || count > scratch.Length) return float.NaN;
            System.Array.Sort(scratch, 0, count);
            return (scratch[(count-1)/2] + scratch[count/2]) * .0005f;
        }
    }
}
