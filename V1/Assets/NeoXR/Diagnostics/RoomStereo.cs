using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    // One ARCore background rendered to a landscape texture. Each eye sees a
    // half-width central crop with inverse depth-dependent horizontal parallax.
    public sealed class RoomStereo : MonoBehaviour
    {
        Camera source, left, right;
        ARCameraManager manager;
        AROcclusionManager depth;
        Material leftImage, rightImage;
        RenderTexture feed;
        Matrix4x4 display;
        double frameTime = -1, depthTime = -1;
        int world;
        bool hadDepth;
        public bool DepthActive => hadDepth;

        public static Matrix4x4 Crop(Matrix4x4 p)
        {
            p.SetRow(0, p.GetRow(0) * 2);
            return p;
        }

        public void Setup(Camera camera, Camera l, Camera r)
        {
            source = camera;
            left = l;
            right = r;
            world = camera.cullingMask & ~(7 << 28);
            source.cullingMask = 1 << 28;
            source.depth = -10;
            source.allowHDR = source.allowMSAA = false;
            manager = source.GetComponent<ARCameraManager>();
            manager.frameReceived += Frame;
            depth = source.gameObject.AddComponent<AROcclusionManager>();
            depth.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;
            depth.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.NoOcclusion;
            depth.frameReceived += OnDepth;
            leftImage = MakeImage(left, 29);
            rightImage = MakeImage(right, 30);
            Resize();
        }

        void OnDepth(AROcclusionFrameEventArgs args) => depthTime = Time.realtimeSinceStartupAsDouble;

        void Frame(ARCameraFrameEventArgs args)
        {
            if (args.displayMatrix is not Matrix4x4 matrix) return;
            display = matrix;
            frameTime = Time.realtimeSinceStartupAsDouble;
        }

        static Material MakeImage(Camera eye, int layer)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.layer = layer;
            quad.transform.SetParent(eye.transform, false);
            quad.transform.localPosition = Vector3.forward;
            var material = new Material(Resources.Load<Shader>("RoomFeed"));
            quad.GetComponent<MeshRenderer>().sharedMaterial = material;
            return material;
        }

        void Resize()
        {
            if (feed) { source.targetTexture = null; feed.Release(); Destroy(feed); }
            feed = new RenderTexture(Screen.width, Screen.height, 24);
            source.targetTexture = feed;
            leftImage.mainTexture = rightImage.mainTexture = feed;
        }

        public void Present()
        {
            if (feed.width != Screen.width || feed.height != Screen.height) Resize();
            left.cullingMask = world | (1 << 29);
            right.cullingMask = world | (1 << 30);
            var p = source.projectionMatrix;
            left.projectionMatrix = right.projectionMatrix = Crop(p);
            Texture texture = null;
            var now = Time.realtimeSinceStartupAsDouble;
            if (now - frameTime < .15 && now - depthTime < .15 && depth.isActiveAndEnabled)
                depth.TryGetEnvironmentDepthTexture(out texture);
            if (hadDepth != (texture != null))
            {
                hadDepth = texture != null;
                Debug.Log("[NeoXR] room depth reprojection=" + hadDepth);
            }
            SetEye(leftImage, texture, -.032f, p.m00);
            SetEye(rightImage, texture, .032f, p.m00);
        }

        void SetEye(Material m, Texture texture, float offset, float fx)
        {
            m.SetTexture("_DepthTex", texture);
            m.SetMatrix("_Display", display);
            m.SetFloat("_Shift", texture ? .5f * fx * offset : 0);
        }

        void OnDestroy()
        {
            if (manager) manager.frameReceived -= Frame;
            if (depth) depth.frameReceived -= OnDepth;
            if (source) source.targetTexture = null;
            if (feed) { feed.Release(); Destroy(feed); }
            Destroy(leftImage);
            Destroy(rightImage);
        }
    }
}
