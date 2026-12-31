using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeoXR.Diagnostics
{
    internal enum Command
    {
        None, Home, Guide, Offline, Allow, Retry, VR, MR, VRHands, MRHands, Aim, Focus,
        One,Two,Three,Advance,Hint,Repeat,Replay,Freeze,Contents,Prev,Next,Jump,Begin,Volume,Source,Inspect,Back,Review,CalHand,Compare,
        TubeA,TubeB,TubeC,Microscope,Oxygen,Sodium,Particle,Diagnostics,ResetTrial,
        Change, Quality, Split, Log, Stats, Pause, Resume, Center, Specimen,
        Rotate, Move, Scale, Smaller, Bigger, Fact, Left, Right, Up, Down, Turn, Calibrate, Minus, Plus, Parameter, ToggleMode, Hands, Place, Mask, Probe, Shadow, Nearer, Farther, ExitLesson, Light, Learn, Phone, Headset, Options, Drop, Tools, Close, Settings, Swap, ToggleHud, Ask, Demo, Proceed, Explain, Example, Reason, Write, Validation, TestClick, PredictA, PredictB, PredictC, Unsure, ContinueNote, Recall, Reflect, Motion, Mentor, Instructions
    }

    internal sealed class LabHud
    {
        sealed class Item
        {
            public Rect rect;
            public Command action;
            public Image image;
            public Text text;
            public Image edge;public Fascia weave;public float intensity;
            public Color color;
        }
        readonly List<Item> items = new();
        readonly RectTransform clip, deck, cursor, progress;
        readonly Font font = Resources.Load<Font>("Lato-Regular");
        readonly Font heading=Resources.Load<Font>("Lato-Bold");
        readonly RawImage emblem;
        static readonly Color Sand=new Color32(255,226,184,255),Ivory=new Color32(255,249,239,255),Graphite=new Color32(11,23,47,255);
        readonly HandSurface surface, alternate;
        readonly Text[] pointers=new Text[2];
        readonly Text[] labels=new Text[12];
        int labelCount;
        float reach=1;
        readonly Texture2D corners;
        readonly Sprite shape;

        int used;
        readonly RectTransform world;
        Camera eye;
        bool anchored;
        public Vector2 Shift;
        public Vector2 Center;
        public Vector2 Size;
        readonly RectTransform[] bars=new RectTransform[4];
        public static readonly Color Ink = new Color32(7,20,36,246), Tile = new Color32(25,49,69,251),
            Accent = new Color32(105,230,214,255), Mint = new Color32(155,233,224,255);
        static RectTransform Box(Transform parent,string name)
        {
            var rect = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            return rect;
        }
        static RectTransform Dot(Transform parent, float w,float h,Color color)
        {
            var dot = Box(parent,"Signal");
            dot.sizeDelta = new Vector2(w,h);
            dot.gameObject.AddComponent<Image>().color=color;
            return dot;
        }
        public LabHud(Transform parent)
        {
            // One tiny nine-slice per viewport. No per-button texture or mesh refresh.
            corners=new Texture2D(32,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var alpha=new Color[1024];
            for(int i=0;i<alpha.Length;i++)
            {
                var q=new Vector2(i%32-15.5f,i/32-15.5f);
                alpha[i]=new Color(1,1,1,Mathf.Clamp01(15.7f-q.magnitude));
            }
            corners.SetPixels(alpha); corners.Apply(false,true);
            shape=Sprite.Create(corners,new Rect(0,0,32,32),Vector2.one*.5f,100,0,
                SpriteMeshType.FullRect,new Vector4(15,15,15,15));
            for(int i=0;i<4;i++) bars[i]=Dot(parent,1,1,Color.black);
            clip=Box(parent,"Viewport");
            clip.gameObject.AddComponent<RectMask2D>();
            deck=Box(clip,"Controls");
            var logo=Box(deck,"Bangre");
            logo.sizeDelta=new Vector2(61,61);
            emblem=logo.gameObject.AddComponent<RawImage>();
            emblem.texture=Resources.Load<Texture2D>("Marque");
            emblem.uvRect=new Rect(.28f,.410f,.44f,.44f);
            emblem.gameObject.SetActive(false);
            world=Box(null,"Lab console");
            world.gameObject.AddComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            world.sizeDelta=new Vector2(1000,660);
            world.gameObject.SetActive(false);
            surface=HandSurface.InViewport(clip);
            alternate=HandSurface.InViewport(clip);
            for(int i=0;i<2;i++)
            {
                var dot=Box(clip,"Index");
                dot.sizeDelta=new Vector2(29,29);
                var ring=dot.gameObject.AddComponent<Image>();
                ring.sprite=shape;
                var label=Box(dot,"Côté");
                label.sizeDelta=dot.sizeDelta;
                var t=pointers[i]=label.gameObject.AddComponent<Text>();
                t.font=font;t.alignment=TextAnchor.MiddleCenter;t.fontSize=17;
                dot.gameObject.SetActive(false);
            }
            cursor=Dot(clip,12,12,Color.white);
            progress=Dot(clip,40,40,new Color(.35f,1,.84f,.72f));
            var pie=progress.GetComponent<Image>();pie.sprite=shape;pie.type=Image.Type.Filled;pie.fillMethod=Image.FillMethod.Radial360;
            cursor.GetComponent<Image>().sprite=shape;cursor.SetAsLastSibling();
        }
        public void Dispose()
        {
            // Scene unload can destroy this standalone canvas before the director.
            if(world)Object.Destroy(world.gameObject);
            Object.Destroy(shape);Object.Destroy(corners);
        }
        // A single console for both eyes. Masks, labels and pointers stay in the overlay.
        public void Anchor(Camera camera,Pose pose,bool useWorld,float metresPerUnit)
        {
            anchored=useWorld;
            eye=camera;
            if(deck.parent!=(anchored?world:clip))
            {
                deck.SetParent(anchored?world:clip,false);
                deck.SetAsFirstSibling();
            }
            world.gameObject.SetActive(anchored);
            if(!anchored)return;
            world.SetPositionAndRotation(pose.position,pose.rotation);
            world.localScale=Vector3.one*metresPerUnit;
        }
        public void Begin(bool split,int eye,float scale,float reachScale=1)
        {
            used=labelCount=0;
            showLogo=false;
            clip.gameObject.SetActive(split||eye==0);
            float w=Screen.width/(split?2f:1f);
            var mid=new Vector2(w*(eye==0?-.5f:.5f),0);
            clip.anchoredPosition=split?Center:Vector2.zero;
            for(int i=0;i<4;i++)
            {
                var bar=bars[i];
                bar.gameObject.SetActive(split);
                if(!split) continue;
                int k=i/2;
                float side=i%2==0?-1:1;
                Vector2 size=new Vector2(w,Screen.height), pos=mid;
                float edge=mid[k]+side*size[k]*.5f;
                float inner=Center[k]+side*Size[k]*.5f;
                size[k]=Mathf.Abs(edge-inner)+1;
                pos[k]=(edge+inner)*.5f;
                bar.anchoredPosition=pos;
                bar.sizeDelta=size;
            }
            clip.localScale=Vector3.one*scale;
            clip.sizeDelta=(split?Size:new Vector2(w,Screen.height))/scale;
            reach=reachScale;
            deck.localScale=Vector3.one*reach;
            deck.anchoredPosition=Shift;
        }
        bool showLogo;
        public void Brand(float x,float y)
        {
            showLogo=true;
            emblem.rectTransform.anchoredPosition=new Vector2(x,y);
            if(emblem.transform.GetSiblingIndex()!=deck.childCount-1)emblem.transform.SetAsLastSibling();
        }
        public void Put(Command command,string label,float x,float y,float w,float h,int size,Color color,bool highlight=false)
        {
            if(used==items.Count)
            {
                var edge=Box(deck,"Contour").gameObject.AddComponent<Image>();
                edge.sprite=shape;edge.type=Image.Type.Sliced;
                var box=Box(deck,"Panel");
                var caption=Box(box,"Caption");
                caption.anchorMin=Vector2.zero; caption.anchorMax=Vector2.one;
                caption.sizeDelta=new Vector2(-12,-4);
                var text=caption.gameObject.AddComponent<Text>();
                text.alignment=TextAnchor.MiddleCenter;
                text.font=font; text.resizeTextForBestFit=true; text.resizeTextMinSize=14;
                text.supportRichText=false;
                var image=box.gameObject.AddComponent<Image>();
                image.sprite=shape; image.type=Image.Type.Sliced;
                items.Add(new Item{image=image,text=text,edge=edge});
            }
            var item=items[used++];
            var bounds=new Rect(x-w/2,y-h/2,w,h);
            var ink=color==Accent?Graphite:highlight?Mint:size>=35?Sand:Ivory;
            if(item.image.gameObject.activeSelf && item.action==command && item.rect==bounds &&
                item.color==color && item.text.text==label && item.text.fontSize==size &&
                item.text.color==ink) return;
            item.image.gameObject.SetActive(true);
            if(command!=item.action)item.intensity=0;
            bool decorated=command==Command.None && h>360 && color.a>.1f;
            if(decorated && !item.weave){
                item.weave=Box(item.image.transform,"Lisière").gameObject.AddComponent<Fascia>();
                item.weave.raycastTarget=false;
            }
            if(item.weave){
                item.weave.gameObject.SetActive(decorated);
                if(decorated)item.weave.rectTransform.sizeDelta=new Vector2(w,h);
            }
            item.edge.gameObject.SetActive(color.a>.1f && w>40 && h>24);
            item.edge.rectTransform.anchoredPosition=new Vector2(x,y);
            item.edge.rectTransform.sizeDelta=new Vector2(w+3,h+3);
            item.edge.color=h>360?new Color(.91f,.65f,.39f,.72f):new Color(.54f,.74f,.81f,.225f);
            item.rect=bounds;
            item.action=command;
            item.color=color;
            item.image.rectTransform.anchoredPosition=new Vector2(x,y);
            item.image.rectTransform.sizeDelta=new Vector2(w,h);
            item.text.font=size>=30 || color==Accent?heading:font;
            item.text.resizeTextMaxSize=size;
            item.text.fontSize=size;
            item.text.color=ink;
            item.text.text=label;
        }
        internal void ValidateLayout()
        {
            for(int i=0;i<used;i++)
            {
                Rect r=items[i].rect;
                if(r.xMin< -500 || r.xMax>500 || r.yMin< -330 || r.yMax>330)
                    throw new System.Exception("Out of bounds "+items[i].text.text);
                if(items[i].action==Command.None) continue;
                for(int j=i+1;j<used;j++)
                    if(items[j].action!=Command.None && r.Overlaps(items[j].rect))
                        throw new System.Exception("Overlap "+items[i].text.text+" / "+items[j].text.text);
            }
        }
        public Command Hit(Vector2 p)
        {
            if(anchored)
            {
                var ray=eye.ViewportPointToRay(p/clip.sizeDelta+Vector2.one*.5f);
                if(!new Plane(world.forward,world.position).Raycast(ray,out float d) ||
                   Vector3.Dot(ray.direction,world.forward)<=0)return Command.None;
                p=world.InverseTransformPoint(ray.GetPoint(d));
            }
            return LocalHit((p-Shift)/reach);
        }
        internal Command LocalHit(Vector2 p)
        {
            Command nearest=Command.None;
            float best=9*9;
            for(int i=used-1;i>=0;i--)
            {
                var item=items[i];
                if(item.action==Command.None)continue;
                if(item.rect.Contains(p))return item.action;
                var q=Vector2.Max(item.rect.min,Vector2.Min(p,item.rect.max));
                float d=(q-p).sqrMagnitude;
                if(Mathf.Abs(d-best)<.01f)nearest=Command.None;
                else if(d<best){nearest=item.action;best=d;}
            }
            return nearest;
        }
        internal void DrawHand(int slot,HandBench hand,Vector2[] joints,bool held,bool pressing,bool owner,bool ready,bool leftSide)
        {
            var mesh=slot==0?surface:alternate;
            var text=pointers[slot];
            var dot=(RectTransform)text.transform.parent;
            bool show=ready && hand && hand.GestureReady;
            dot.gameObject.SetActive(show);
            if(!show){mesh.enabled=false;return;}
            mesh.Show(joints,held,hand.Expiry,hand.GestureReady);
            // Same parent, same measured landmark, independent of the floating menu.
            dot.anchoredPosition=IndexPoint(joints,clip.sizeDelta);
            text.text=PlayerPrefs.GetInt("lang")==1?(leftSide?"L":"R"):(leftSide?"G":"D");
            text.color=owner || pressing || held?Color.white:Graphite;
            dot.GetComponent<Image>().color=!ready?Color.gray:owner?new Color(.05f,.42f,.76f):
                pressing || held?new Color(.8f,.43f,.02f):Accent;
        }
        internal static Vector2 IndexPoint(Vector2[] joints,Vector2 size) =>
            Vector2.Scale(joints[8]-Vector2.one*.5f,size);
        // Positions are projected separately in each eye. These labels never
        // participate in menu hit testing or inherit the menu transform.
        public void Label(Vector2 point,string value,float width=78,float height=30,bool front=false)
        {
            var text=labels[labelCount];
            if(!text)
            {
                var panel=Box(clip,"Repère");
                panel.SetSiblingIndex(0);
                var bg=panel.gameObject.AddComponent<Image>();
                bg.sprite=shape;bg.type=Image.Type.Sliced;bg.color=new Color(.02f,.13f,.17f,.94f);
                var caption=Box(panel,"Texte");
                caption.anchorMin=Vector2.zero;caption.anchorMax=Vector2.one;caption.sizeDelta=new Vector2(-6,-2);
                labels[labelCount]=text=caption.gameObject.AddComponent<Text>();
                text.font=font;text.fontSize=18;text.alignment=TextAnchor.MiddleCenter;text.color=Mint;
                text.resizeTextForBestFit=true;text.resizeTextMinSize=11;text.resizeTextMaxSize=18;
            }
            labelCount++;
            var rect=(RectTransform)text.transform.parent;
            if(front && rect.GetSiblingIndex()!=clip.childCount-1)rect.SetAsLastSibling();
            rect.gameObject.SetActive(true);
            rect.sizeDelta=new Vector2(width,height);
            rect.anchoredPosition=point;text.text=value;
        }
        public void End(Command hover,float amount,bool gaze,Vector2 aim,Command success=Command.None)
        {
            if(emblem.gameObject.activeSelf!=showLogo)emblem.gameObject.SetActive(showLogo);
            for(int i=labelCount;i<labels.Length && labels[i];i++)labels[i].transform.parent.gameObject.SetActive(false);
            for(int i=0;i<items.Count;i++)
            {
                var item=items[i];
                if(i>=used) { item.image.gameObject.SetActive(false);item.edge.gameObject.SetActive(false);continue; }
                bool focus=hover!=Command.None && hover==item.action;
                bool confirm=success!=Command.None && success==item.action;
                item.intensity=Mathf.MoveTowards(item.intensity,focus?1:0,Time.unscaledDeltaTime*9);
                if(item.action!=Command.None)
                    item.edge.color=Color.Lerp(new Color(.6f,.81f,.87f,.25f),confirm?Sand:Mint,confirm?1:item.intensity);
                if(item.action!=Command.None || item.image.rectTransform.localScale!=Vector3.one)
                {
                    var size=Vector3.one*(confirm?.967f:1+.026f*item.intensity);
                    item.image.rectTransform.localScale=size;
                    item.edge.rectTransform.localScale=size;
                }
                item.image.color=confirm?(item.color==Accent?Sand:new Color(.05f,.39f,.33f)):
                    Color.Lerp(item.color,item.color==Accent?Ivory:new Color(.08f,.32f,.41f),item.intensity);
            }
            cursor.gameObject.SetActive(gaze);
            cursor.anchoredPosition=aim;
            progress.gameObject.SetActive(gaze && amount>0);
            progress.anchoredPosition=aim;
            progress.GetComponent<Image>().fillAmount=amount;
        }
    }
}
