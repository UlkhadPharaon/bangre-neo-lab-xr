using UnityEngine;

namespace BangreNeoLab.Hands
{
    // A palm the detector found, in the detector input's normalized coordinates: 0 to 1 across and
    // down the square input.
    public struct Palm
    {
        public float score;
        public Vector2 center;
        public Vector2 size;
        public Vector2 wrist;
        public Vector2 middleKnuckle;
    }

    // Decodes MediaPipe's BlazePalm detector output. Each of 2016 SSD anchors over the 192-pixel
    // input has a score logit and 18 values: the box center and size, then seven keypoints, as
    // offsets in input pixels.
    public static class PalmDecoder
    {
        public const int InputSize = 192;
        public const int AnchorCount = 2016;
        public const int ValuesPerAnchor = 18;
        // Keypoint 0 is the wrist and keypoint 2 the middle finger's knuckle.
        const int k_WristOffset = 4;
        const int k_MiddleKnuckleOffset = 8;

        // MediaPipe's anchor layout for this model: a 24x24 grid (stride 8) with 2 anchors per cell,
        // then a 12x12 grid (stride 16) with 6, each anchor at its cell's center. Anchors all have
        // unit size, so offsets are only scaled by the input size.
        public static Vector2[] CreateAnchors()
        {
            var anchors = new Vector2[AnchorCount];
            var i = 0;
            foreach (var (grid, perCell) in new[] { (24, 2), (12, 6) })
            {
                for (var y = 0; y < grid; y++)
                {
                    for (var x = 0; x < grid; x++)
                    {
                        var center = new Vector2((x + 0.5f) / grid, (y + 0.5f) / grid);
                        for (var a = 0; a < perCell; a++)
                            anchors[i++] = center;
                    }
                }
            }
            return anchors;
        }

        // The highest-scoring palm, if its score reaches minScore. boxes holds AnchorCount *
        // ValuesPerAnchor values and scores AnchorCount logits.
        public static bool TryDecodeBest(float[] boxes, float[] scores, Vector2[] anchors, float minScore, out Palm palm)
        {
            palm = default;
            var best = 0;
            for (var i = 1; i < AnchorCount; i++)
            {
                if (scores[i] > scores[best])
                    best = i;
            }
            var score = Sigmoid(scores[best]);
            if (score < minScore)
                return false;

            palm = Decode(boxes, anchors, best, score);
            return true;
        }

        // Bounded greedy suppression: at most two passes, no candidate allocation or sort.
        // Output order is score order, not anatomical handedness.
        public static int DecodeUpToTwo(float[] boxes, float[] scores, Vector2[] anchors, float minScore,
            float maxOverlap, out Palm first, out Palm second)
        {
            first = second = default;
            var firstIndex = FindCandidate(boxes, scores, anchors, minScore, maxOverlap, -1, default, out first);
            if (firstIndex < 0)
                return 0;
            return FindCandidate(boxes, scores, anchors, minScore, maxOverlap, firstIndex, first, out second) < 0
                ? 1 : 2;
        }

        static int FindCandidate(float[] boxes, float[] scores, Vector2[] anchors, float minScore,
            float maxOverlap, int excluded, Palm existing, out Palm best)
        {
            var index = -1;
            var bestLogit = float.NegativeInfinity;
            best = default;
            for (var i = 0; i < AnchorCount; i++)
            {
                var logit = scores[i];
                if (i == excluded || !Finite(logit) || logit <= bestLogit)
                    continue;
                var score = Sigmoid(logit);
                if (score < minScore)
                    continue;
                var palm = Decode(boxes, anchors, i, score);
                if (!Finite(palm.center) || !Finite(palm.size) || !Finite(palm.wrist) ||
                    !Finite(palm.middleKnuckle) || palm.size.x <= 0f || palm.size.y <= 0f ||
                    (excluded >= 0 && IntersectionOverUnion(existing, palm) > maxOverlap))
                    continue;
                index = i;
                bestLogit = logit;
                best = palm;
            }
            return index;
        }

        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        static bool Finite(Vector2 v) => Finite(v.x) && Finite(v.y);

        static float IntersectionOverUnion(Palm a, Palm b)
        {
            var min = Vector2.Max(a.center - a.size * 0.5f, b.center - b.size * 0.5f);
            var max = Vector2.Min(a.center + a.size * 0.5f, b.center + b.size * 0.5f);
            var overlap = Vector2.Max(Vector2.zero, max - min);
            var area = overlap.x * overlap.y;
            return area / (a.size.x * a.size.y + b.size.x * b.size.y - area);
        }

        static Palm Decode(float[] boxes, Vector2[] anchors, int best, float score)
        {
            var anchor = anchors[best];
            var o = best * ValuesPerAnchor;
            return new Palm
            {
                score = score,
                center = anchor + new Vector2(boxes[o], boxes[o + 1]) / InputSize,
                size = new Vector2(boxes[o + 2], boxes[o + 3]) / InputSize,
                wrist = anchor + new Vector2(boxes[o + k_WristOffset], boxes[o + k_WristOffset + 1]) / InputSize,
                middleKnuckle = anchor + new Vector2(boxes[o + k_MiddleKnuckleOffset], boxes[o + k_MiddleKnuckleOffset + 1]) / InputSize,
            };
        }

        public static float Sigmoid(float x) => 1f / (1f + Mathf.Exp(-x));
    }
}
