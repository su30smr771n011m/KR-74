using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace KR74.Aam30
{
    // Each pair samples one radial lookup. Fractional altitude or the
    // short boost/sustain handoff blends the adjacent pair additively.
    internal sealed class AamConeRenderer
    {
        static Mesh lateral,axial;
        static Texture2D[] profiles;
        static readonly int map=Shader.PropertyToID("_BaseMap"),tint=Shader.PropertyToID("_BaseColor");
        readonly Transform root;
        readonly MeshRenderer side,rear,nextSide,nextRear;
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        bool active;
        float amount,blend;
        int low,high;
        internal MeshRenderer Core=>side;

        static Mesh MeshFor(AamVolume.Stack data,string name)
        {
            int count=data.vertices.Count/6;
            var positions=new Vector3[count];
            var uv=new Vector2[count];
            var colors=new Color[count];
            var v=data.vertices;
            for(int i=0;i<count;i++)
            {
                int j=i*6;
                positions[i]=new Vector3(v[j],v[j+1],v[j+2]);
                uv[i]=new Vector2(v[j+3],v[j+4]);
                colors[i]=new Color(1,1,1,v[j+5]);
            }
            var mesh=new Mesh {name=name,hideFlags=HideFlags.HideAndDontSave,
                vertices=positions,uv=uv,colors=colors,triangles=data.indices.ToArray()};
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal static void Prepare()
        {
            if(lateral && axial && profiles!=null && profiles[0]) return;
            lateral=MeshFor(AamVolume.Side(),"AAM30 radial slices");
            axial=MeshFor(AamVolume.Rear(),"AAM30 transverse slices");
            var tables=new Texture2D[2*(AamVolume.Levels+1)];
            var bytes=new byte[AamVolume.W*AamVolume.H*4];
            using(var source=typeof(AamConeRenderer).Assembly.GetManifestResourceStream("KR74.Aam30.Cone.bin"))
            using(var input=new GZipStream(source,CompressionMode.Decompress))
            {
                for(int i=0;i<tables.Length;i++)
                {
                    int n=0;
                    while(n<bytes.Length)
                    {
                        int chunk=input.Read(bytes,n,bytes.Length-n);
                        if(chunk==0) throw new InvalidDataException("Truncated AAM30 cone texture");
                        n+=chunk;
                    }
                    var tex=new Texture2D(AamVolume.W,AamVolume.H,TextureFormat.RGBA32,false,true){
                        name="AAM30 cone "+i,hideFlags=HideFlags.HideAndDontSave,
                        wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
                    };
                    tex.LoadRawTextureData(bytes);
                    tex.Apply(false,true);
                    tables[i]=tex;
                }
                if(input.ReadByte()!=-1) throw new InvalidDataException("Unexpected AAM30 profile count");
            }
            profiles=tables;
        }

        internal AamConeRenderer(Transform owner)
        {
            root=owner;
            side=AamEffectResources.Render(root,"AAM30 core",lateral,AamEffectResources.Glow);
            rear=AamEffectResources.Render(root,"AAM30 envelope",axial,AamEffectResources.Glow);
            nextSide=AamEffectResources.Render(root,"AAM30 blend lateral",lateral,AamEffectResources.Glow);
            nextRear=AamEffectResources.Render(root,"AAM30 blend axial",axial,AamEffectResources.Glow);
            Hide();
        }

        internal void Show(float brightness,float hot,float expansion,int layer)
        {
            amount=brightness;
            AamVolume.Resolve(hot,expansion,out low,out high,out blend);
            if(side.gameObject.layer!=layer)
                side.gameObject.layer=rear.gameObject.layer=nextSide.gameObject.layer=nextRear.gameObject.layer=layer;
            if(active) return;
            side.enabled=rear.enabled=nextSide.enabled=nextRear.enabled=true;
            side.forceRenderingOff=rear.forceRenderingOff=nextSide.forceRenderingOff=nextRear.forceRenderingOff=true;
            RenderPipelineManager.beginCameraRendering+=BeforeCamera;
            active=true;
        }

        void Draw(MeshRenderer part,int index,float gain)
        {
            bool skip=gain<.00001f;
            part.forceRenderingOff=skip;
            if(skip) return;
            block.SetTexture(map,profiles[index]);
            block.SetVector(tint,new Vector4(gain,gain,gain,1));
            part.SetPropertyBlock(block);
        }

        void BeforeCamera(ScriptableRenderContext context,Camera camera)
        {
            if(!root || !side || !rear || !nextSide || !nextRear) { Hide(); return; }
            if(!camera || (camera.cullingMask & (1<<side.gameObject.layer))==0) return;
            Vector3 view=camera.orthographic ? -camera.transform.forward :
                camera.transform.position-root.TransformPoint(0,0,AamProfile.Mouth-.48f);
            Vector3 local=root.InverseTransformDirection(view).normalized;
            AamVolume.Gain(local.z,amount,out float s,out float r);
            if(s>0)
            {
                var rotation=Quaternion.AngleAxis(Mathf.Atan2(local.y,local.x)*Mathf.Rad2Deg,Vector3.forward);
                side.transform.localRotation=rotation;
                if(blend>0) nextSide.transform.localRotation=rotation;
            }
            Draw(side,low,s*(1-blend)); Draw(rear,low,r*(1-blend));
            Draw(nextSide,high,s*blend); Draw(nextRear,high,r*blend);
        }

        internal void Hide()
        {
            if(active) RenderPipelineManager.beginCameraRendering-=BeforeCamera;
            active=false;
            if(side) side.enabled=false;
            if(rear) rear.enabled=false;
            if(nextSide) nextSide.enabled=false;
            if(nextRear) nextRear.enabled=false;
        }
    }
}
