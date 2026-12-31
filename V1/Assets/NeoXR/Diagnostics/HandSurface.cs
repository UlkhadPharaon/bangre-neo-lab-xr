using UnityEngine;
using UnityEngine.UI;

namespace NeoXR.Diagnostics
{
    // Projected landmark envelope, not a segmentation mask. Composite before
    // reprojection so colour and hand tint receive exactly the same disparity.
    public sealed class HandSurface : MaskableGraphic
    {
        readonly Vector2[] points = new Vector2[21];
        static readonly int[] rim = { 1, 2, 5, 9, 13, 17 };
        double until;
        bool detail;

        internal static HandSurface InViewport(RectTransform parent)
        {
            var g=new GameObject("Hand silhouette",typeof(RectTransform),typeof(CanvasRenderer));
            var s=g.AddComponent<HandSurface>();
            s.rectTransform.SetParent(parent,false);
            s.rectTransform.anchorMin=Vector2.zero;
            s.rectTransform.anchorMax=Vector2.one;
            s.rectTransform.offsetMin=s.rectTransform.offsetMax=Vector2.zero;
            s.raycastTarget=false;
            s.detail=true;
            s.enabled=false;
            return s;
        }

        public static HandSurface Create(Camera camera)
        {
            var canvas = new GameObject("Hand tint", typeof(Canvas)).GetComponent<Canvas>();
            canvas.gameObject.layer = 28;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = .2f;
            var g = new GameObject("Palm and fingers", typeof(RectTransform), typeof(CanvasRenderer));
            g.layer = 28;
            var surface = g.AddComponent<HandSurface>();
            surface.raycastTarget = false;
            var rect = surface.rectTransform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = rect.anchoredPosition = Vector2.zero;
            surface.enabled = false;
            return surface;
        }

        public void Show(Vector2[] uv, bool held, double expiry,bool reliable=true)
        {
            uv.CopyTo(points, 0);
            color = !reliable ? new Color(.65f,.76f,.9f,.32f) : held ? new Color(1,.65f,.05f,.65f) : new Color(.04f,.95f,.85f,.52f);
            until = expiry;
            enabled = true;
            SetVerticesDirty();
        }

        void Update() { if (Time.realtimeSinceStartupAsDouble >= until) enabled = false; }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            Vector2 P(int i) => rect.min + Vector2.Scale(points[i], rect.size);
            void Add(Vector2 p) => vh.AddVert(p, color, Vector2.zero);
            float width = Mathf.Max(Vector2.Distance(P(5), P(17)),Vector2.Distance(P(0),P(9))*.54f);
            if (width < 2) return;
            Vector2 across = (P(5) - P(17)) * .38f;
            Add(P(0) - across);
            Add(P(0) + across);
            foreach (int i in rim) Add(P(i));
            for (int i = 1; i < 7; i++) vh.AddTriangle(0, i, i+1);
            for (int finger = 0; finger < 5; finger++)
            {
                int first = 1 + finger*4;
                float radius = width * (finger == 0 ? .17f : finger == 4 ? .105f : .135f);
                for (int i = first; i <= first+3; i++)
                {
                    var prev=P(Mathf.Max(first,i-1));
                    var next=P(Mathf.Min(i+1,first+3));
                    var axis=((P(i)-prev).normalized+(next-P(i)).normalized).normalized;
                    if(axis.sqrMagnitude<.1f) axis=(P(i)-prev).normalized;
                    var side = new Vector2(-axis.y,axis.x) * radius;
                    int n = vh.currentVertCount;
                    Add(P(i)-side);
                    Add(P(i)+side);
                    if (i > first)
                    {
                        vh.AddTriangle(n-2,n-1,n);
                        vh.AddTriangle(n,n-1,n+1);
                    }
                    if (i == first+3)
                    {
                        float cap=detail?Mathf.Min(radius*.48f,Vector2.Distance(prev,P(i))*.32f):radius;
                        for (int j=1; j<12; j++)
                        {
                            float angle = Mathf.PI*j/12;
                            Add(P(i) + side*Mathf.Cos(angle) + axis*(cap*Mathf.Sin(angle)));
                            vh.AddTriangle(n,n+j,n+j+1);
                        }
                    }
                    radius *= .9f;
                }
            }
            if(!detail) return;
            // A continuous bone chain keeps the hand readable on light and dark surfaces.
            Color ink=new Color(.01f,.10f,.18f,.82f);
            for(int i=0;i<21;i++)
            {
                Vector2 p=P(i);
                if(i>0)
                {
                    Vector2 q=P(i%4==1?0:i-1);
                    var diff=p-q;
                    var side=new Vector2(-diff.y,diff.x).normalized*1.6f;
                    int start=vh.currentVertCount;
                    vh.AddVert(q-side,ink,Vector2.zero); vh.AddVert(q+side,ink,Vector2.zero);
                    vh.AddVert(p-side,ink,Vector2.zero); vh.AddVert(p+side,ink,Vector2.zero);
                    vh.AddTriangle(start,start+1,start+2); vh.AddTriangle(start+2,start+1,start+3);
                }
                float radius=Mathf.Clamp(width*.021f,1.8f,4f)*(i==8?1.8f:i%4==0?1.25f:1);
                int center=vh.currentVertCount;
                vh.AddVert(p,Color.white,Vector2.zero);
                // Feather the bright joint into a contrasting rim. Give each tip a fine halo.
                int rings=i>0 && i%4==0 ? 4 : 3;
                for(int ring=0;ring<rings;ring++)
                for(int j=0;j<=16;j++)
                {
                    float angle=j*(Mathf.PI/8);
                    float r=ring==0?radius:ring==1?radius+1:ring==2?radius+2:radius+3;
                    Color tint=ring==0?Color.white:ring==1?ink:ring==rings-1?Color.clear:color;
                    int v=vh.currentVertCount;
                    vh.AddVert(p+r*new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)),tint,Vector2.zero);
                    if(j==0) continue;
                    if(ring==0) vh.AddTriangle(center,v-1,v);
                    else { vh.AddTriangle(v-18,v-1,v); vh.AddTriangle(v-18,v,v-17); }
                }
            }
        }
    }
}
