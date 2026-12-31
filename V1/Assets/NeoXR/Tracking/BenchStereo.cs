using System;
using UnityEngine;

namespace NeoXR.Tracking
{
    // Off-axis tabletop views. No optical warp or claims about a physical viewer.
    public readonly struct BenchStereo
    {
        private readonly Pose mount;
        private readonly float halfBaseline;
        public readonly Matrix4x4 LeftProjection, RightProjection;
        public const float Near = 0.05f, Far = 20f;

        public BenchStereo(Pose cameraToMount, float baseline, float aspect, float screenDistance)
        {
            if (!(baseline > 0 && baseline < 0.2f && aspect > 0 && aspect < 10 &&
                  screenDistance > Near && screenDistance < Far))
                throw new ArgumentOutOfRangeException(nameof(baseline), "Invalid bench frustum");
            mount = cameraToMount;
            halfBaseline = baseline * 0.5f;
            float h = Near * Mathf.Tan(35f * Mathf.Deg2Rad);
            float w = h * aspect;
            float shift = Near * halfBaseline / screenDistance;
            LeftProjection = Matrix4x4.Frustum(-w + shift, w + shift, -h, h, Near, Far);
            RightProjection = Matrix4x4.Frustum(-w - shift, w - shift, -h, h, Near, Far);
        }

        public bool TryViews(Pose? validCamera, out Pose left, out Pose right)
        {
            left = right = default;
            if (!validCamera.HasValue) return false;
            Pose head = mount.GetTransformedBy(validCamera.Value);
            Vector3 offset = head.rotation * (Vector3.right * halfBaseline);
            left = new Pose(head.position - offset, head.rotation);
            right = new Pose(head.position + offset, head.rotation);
            return true;
        }
    }
}
