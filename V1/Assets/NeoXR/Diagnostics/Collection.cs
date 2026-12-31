using UnityEngine;
namespace NeoXR.Diagnostics
{
    public sealed partial class LabSpecimen
    {
        readonly System.Collections.Generic.Dictionary<string,Material> crafted=new();
        Transform Decor(string key,Transform parent,Vector3 position,float angle=0,float size=1)
        {
            if(!crafted.TryGetValue(key,out var finish))
            {
                finish=new Material(Resources.Load<Shader>("CollectionLit")){name=key,enableInstancing=true};
                finish.SetTexture("_BaseMap",Resources.Load<Texture2D>("Collection/"+key+"Base"));
                finish.SetTexture("_Relief",Resources.Load<Texture2D>("Collection/"+key+"Relief"));
                crafted.Add(key,finish);
            }
            var go=Object.Instantiate(Resources.Load<GameObject>("Collection/"+key),parent,false);
            go.name=key;
            go.GetComponent<MeshRenderer>().sharedMaterial=finish;
            go.transform.SetLocalPositionAndRotation(position,Quaternion.Euler(0,angle,0));
            go.transform.localScale=Vector3.one*size;
            var bound=go.GetComponent<MeshFilter>().sharedMesh.bounds;
            // Query geometry only. Hand collision and the chemistry ledger remain deterministic.
            var box=go.AddComponent<BoxCollider>();
            box.center=bound.center;box.size=bound.size;box.isTrigger=true;
            go.layer=2;
            if(key=="Ogive"){
                box.size=V(.28f,2.1f,.42f);box.center=V(-1.15f,1.05f);
                var right=go.AddComponent<BoxCollider>();right.isTrigger=true;right.size=box.size;right.center=V(1.15f,1.05f);
            }
            return go.transform;
        }
        Transform architecture;
        void Bay(Transform bay,int i)
        {
            var arch=Decor("Ogive",bay,V(0,-1.51f,4.45f));
            arch.localScale=V(.948f,1.087f,.69f);
            var capital=Decor("Pilier",bay,V(1.09f,-1.52f,4.05f));
            capital.localScale=V(.49f,1.14f,.49f);
            if(i==6)return;
            switch(i)
            {
                case 0:break;
                case 1:case 11:Decor("Vase",bay,V(i==1?.58f:-.58f,-.4825f,4.32f),0,.85f);break;
                case 2:case 10:Decor("Fontaine",bay,V(0,-.4825f,4.36f),i==2?15:-15);break;
                case 3:case 9:Decor("Banc",bay,V(0,-1.52f,3.52f),0,1.28f);break;
                case 4:Decor("Lectrice",bay,V(0,-.4825f,4.35f));break;
                case 8:Decor("Portrait",bay,V(0,-.4825f,4.35f));break;
                default:Decor("Borne",bay,V(0,-1.52f,3.68f));break;
            }
        }
        internal void Background(bool virtualRoom)
        {
            if(architecture.gameObject.activeSelf!=virtualRoom)architecture.gameObject.SetActive(virtualRoom);
        }
        static Transform Anchor(Transform parent,string name,Vector3 p)
        {
            var a=new GameObject(name).transform;
            a.SetParent(parent,false);a.localPosition=p;return a;
        }
    }
}
