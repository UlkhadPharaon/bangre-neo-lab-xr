using NUnit.Framework;
using UnityEngine;
using NeoXR.Diagnostics;
using UnityEditor;

public class AtelierTests
{
    [Test]
    public void PrefabsAndShadersAreImported()
    {
        foreach(var id in new[]{"Cour","Borosilicate","Lab","CollectionLit","Solution"})
        {
            var s=Resources.Load<Shader>(id);
            Assert.IsNotNull(s,id);
            Assert.IsFalse(ShaderUtil.ShaderHasError(s),id);
        }
        foreach(var id in new[]{"Awa","Optique","Tube","Cuve","Paillasse","Travee","Visage","Jardin","Paroi","Progression"})
        {
            var go=Resources.Load<GameObject>("Atelier/"+id);
            Assert.IsNotNull(go,id);
            var m=go.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(m.vertexCount,m.uv.Length);
            Assert.AreEqual(m.vertexCount,m.colors32.Length);
            Assert.Less(m.vertexCount,65000);
            if(id=="Tube")Assert.AreEqual(.363f,m.bounds.size.y,.002f);
            if(id=="Optique")Assert.AreEqual(.874f,m.bounds.size.y,.005f);
        }
        var f=Resources.Load<Font>("Lato-Regular");
        Assert.IsNotNull(f);Assert.IsTrue(f.HasCharacter('é'));
    }

    [Test]
    public void MixRetainsMassAndVolume()
    {
        var b=new BathLedger();
        b.Add(.75f,3);b.Add(.25f,12);
        Assert.AreEqual(10,b.Ml);Assert.AreEqual(52.5f,b.Milligrams);
        Assert.AreEqual(5.25f,b.Concentration);
        b.Add(0,8);Assert.AreEqual(10,b.Ml);
    }

    [Test]
    public void ClosedLiquidTracksDoseAtTilt()
    {
        var obj=new GameObject("test",typeof(MeshFilter));
        var mesh=new Mesh();obj.GetComponent<MeshFilter>().sharedMesh=mesh;
        try
        {
            var fluid=new LabSpecimen.FluidSurface(obj.transform,0x2589DA);
            foreach(float tilt in new[]{0,40,70,90,120,180})
            foreach(float fraction in new[]{.11f,.57f,1f})
            {
                obj.transform.localScale=new Vector3(1,fraction,1);
                obj.transform.rotation=Quaternion.Euler(0,0,tilt);
                fluid.Level(fraction,Vector3.up,false);
                var pts=mesh.vertices;var tris=mesh.triangles;
                float volume=0;
                foreach(var p in pts)
                {
                    Assert.That(p.y*fraction,Is.InRange(-.0001f,.3341f));
                    Assert.LessOrEqual(p.x*p.x+p.z*p.z,.0481f*.0481f);
                }
                for(int i=0;i<tris.Length;i+=3)
                    volume+=Vector3.Dot(pts[tris[i]],Vector3.Cross(pts[tris[i+1]],pts[tris[i+2]]))*fraction/6;
                float expected=Mathf.PI*.048f*.048f*.257f*fraction;
                Assert.AreEqual(expected,volume,expected*.035f,$"{tilt} degrees {fraction}");
            }
        }
        finally{Object.DestroyImmediate(mesh);Object.DestroyImmediate(obj);}
    }
}

