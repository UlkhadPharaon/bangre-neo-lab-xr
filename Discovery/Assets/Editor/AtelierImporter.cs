using UnityEditor.AssetImporters;
using UnityEngine;
using System.IO;

// One Blender collection becomes one immutable mesh and a prefab, in metres.
[ScriptedImporter(2,"bnl")]
public sealed class AtelierImporter : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext ctx)
    {
        using var r=new BinaryReader(File.OpenRead(ctx.assetPath));
        int n=r.ReadInt32(), count=r.ReadInt32();
        if(n<3 || n>65000 || count<3 || count%3!=0 || r.BaseStream.Length!=8+36L*n+count*4L)
            throw new InvalidDataException(ctx.assetPath);
        var p=new Vector3[n];var normal=new Vector3[n];var uv=new Vector2[n];var colors=new Color32[n];
        var indices=new int[count];
        for(int i=0;i<n;i++)
        {
            p[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            normal[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
            colors[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
            if(!float.IsFinite(p[i].sqrMagnitude+normal[i].sqrMagnitude+uv[i].sqrMagnitude) || p[i].magnitude>12)
                throw new InvalidDataException("Invalid vertex");
        }
        for(int i=0;i<count;i++)
            if((uint)(indices[i]=r.ReadInt32())>=n)throw new InvalidDataException("Invalid index");
        // Changing handedness when exporting (x,z,y) reverses triangle winding.
        for(int i=0;i<count;i+=3)(indices[i+1],indices[i+2])=(indices[i+2],indices[i+1]);
        string id=Path.GetFileNameWithoutExtension(ctx.assetPath);
        var mesh=new Mesh{name=id,vertices=p,normals=normal,uv=uv,colors32=colors,triangles=indices};
        mesh.RecalculateBounds();
        var obj=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer));
        obj.GetComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=obj.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        ctx.AddObjectToAsset("mesh",mesh);ctx.AddObjectToAsset("module",obj);ctx.SetMainObject(obj);
    }
}
