using System;using System.Collections.Generic;using System.IO;using Newtonsoft.Json.Linq;using UnityEngine;using UnityEngine.Rendering;
namespace KR74 {
 /// Meshes, textures and settings that lie next to the DLL.
 static class Files {
  public static string Folder;public static JObject Data;
  static readonly Dictionary<string,Mesh> meshes=new Dictionary<string,Mesh>();static readonly Dictionary<string,Texture2D> cache=new Dictionary<string,Texture2D>();
  static T[] Raw<T>(BinaryReader r,int n,int size) where T:struct{var b=r.ReadBytes(n*size);var a=new T[n];var h=System.Runtime.InteropServices.GCHandle.Alloc(a,System.Runtime.InteropServices.GCHandleType.Pinned);try{System.Runtime.InteropServices.Marshal.Copy(b,0,h.AddrOfPinnedObject(),b.Length);}finally{h.Free();}return a;}
  public static void Load(){
   Data=JObject.Parse(File.ReadAllText(Path.Combine(Folder,"KR74.json")));
   using(var r=new BinaryReader(new MemoryStream(Kitchen.Meshes()))){
    if(new string(r.ReadChars(4))!="KR74")throw new InvalidDataException("KR74.mesh is not readable");
    for(int left=r.ReadInt32();left>0;left--){
     var name=System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));int nv=r.ReadInt32();bool two=r.ReadByte()!=0;int nt=r.ReadInt32();
     var m=new Mesh{name="KR74_"+name.Substring(name.LastIndexOfAny(new[]{'/',':'})+1),indexFormat=nv>65535?IndexFormat.UInt32:IndexFormat.UInt16,hideFlags=HideFlags.DontUnloadUnusedAsset};
     m.vertices=Raw<Vector3>(r,nv,12);m.normals=Raw<Vector3>(r,nv,12);m.uv=Raw<Vector2>(r,nv,8);m.colors32=Raw<Color32>(r,nv,4);if(two)m.uv2=Raw<Vector2>(r,nv,8);
     m.subMeshCount=nt;for(int i=0;i<nt;i++)m.SetTriangles(Raw<int>(r,r.ReadInt32()/1,4),i,false);
     m.RecalculateBounds();if(name[0]!='c')m.RecalculateTangents();meshes[name]=m;
    }}
  }
  public static Mesh Mesh(string n)=>meshes.TryGetValue(n,out var m)?m:throw new KeyNotFoundException("no mesh "+n);
  public static bool Has(string n)=>File.Exists(Path.Combine(Folder,n+".tex"));
  public static Texture2D Tex(string n,bool linear,TextureWrapMode wrap=TextureWrapMode.Repeat){
   if(cache.TryGetValue(n,out var t)&&t)return t;
   var a=Kitchen.Sheet(n);
   if(a==null){t=Kitchen.Later(n,linear);t.name=n;t.anisoLevel=8;t.wrapMode=wrap;t.filterMode=FilterMode.Trilinear;t.hideFlags=HideFlags.DontUnloadUnusedAsset;return cache[n]=t;}
   if(a[0]!='V'||a[1]!='T')throw new InvalidDataException(n+".tex is not readable");
   t=new Texture2D(BitConverter.ToUInt16(a,4),BitConverter.ToUInt16(a,6),(TextureFormat)BitConverter.ToUInt16(a,10),BitConverter.ToUInt16(a,8),linear){name=n,anisoLevel=8,wrapMode=wrap,filterMode=FilterMode.Trilinear,hideFlags=HideFlags.DontUnloadUnusedAsset};
   var h=System.Runtime.InteropServices.GCHandle.Alloc(a,System.Runtime.InteropServices.GCHandleType.Pinned);try{t.LoadRawTextureData(h.AddrOfPinnedObject()+12,a.Length-12);}finally{h.Free();}
   t.Apply(false,true);return cache[n]=t;}
  public static Sprite Pic(string file,bool mips=false){
   var t=new Texture2D(2,2,TextureFormat.RGBA32,mips){name=Path.GetFileNameWithoutExtension(file),wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
   if(!t.LoadImage(File.ReadAllBytes(Path.Combine(Folder,"Icons",Path.GetFileName(file))),true))throw new InvalidDataException(file);
   var s=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);s.name=t.name;return s;}
 }
}
