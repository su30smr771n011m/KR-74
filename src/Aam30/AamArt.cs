using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace KR74.Aam30
{
    // The six conventional racks, rotary and flying round all use an AAM2
    // MeshFilter on the individual missile root. Keep their renderer, LOD,
    // pooled object lifetime, pivots and effect transforms intact.
    internal static class AamArt
    {
        const string Resource = "KR74.Aam30.Aam30.bin";
        static Mesh mesh,stowed,open;
        static Panel[] panels;
        internal static Bounds DeployedBounds { get; private set; }
        static Material material;
        static Texture2D color, normal, surface, cavity, iconTexture;
        static Sprite icon;

        static Texture2D ReadTexture(BinaryReader input, string tag, bool linear, bool mips = true)
        {
            var bytes = input.ReadBytes(input.ReadInt32());
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, mips, linear);
            texture.name = "AAM30_" + tag;
            texture.hideFlags = HideFlags.HideAndDontSave;
            if (!ImageConversion.LoadImage(texture, bytes, true))
                throw new InvalidDataException(texture.name + " decode failed");
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear;
            texture.anisoLevel = mips ? 4 : 1;
            return texture;
        }

        static void Load()
        {
            if (mesh && stowed && open && color && normal && surface && cavity && iconTexture) return;
            var stream = typeof(AamArt).Assembly.GetManifestResourceStream(Resource);
            if (stream == null) throw new InvalidDataException("Missing " + Resource);
            using (var reader = new BinaryReader(stream))
            {
                if (reader.ReadUInt32() != 0x30334D41u) throw new InvalidDataException(Resource);
                var count = reader.ReadInt32();
                var indices = new int[reader.ReadInt32()];
                var points = new Vector3[count];
                var normals = new Vector3[count];
                var uv = new Vector2[count];
                for (int i = 0; i < count; ++i)
                {
                    points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                }
                for (int i = 0; i < indices.Length; ++i) indices[i] = reader.ReadUInt16();
                var round = new Mesh { name = "AAM30", hideFlags = HideFlags.HideAndDontSave };
                round.vertices = points;
                round.normals = normals;
                round.uv = uv;
                round.triangles = indices;
                round.RecalculateBounds();
                round.RecalculateTangents();
                color = ReadTexture(reader, "Color", false);
                normal = ReadTexture(reader, "Normal", true);
                surface = ReadTexture(reader, "MetallicSmoothness", true);
                cavity = ReadTexture(reader, "Occlusion", true);
                iconTexture = ReadTexture(reader, "Icon", false, false);
                DeployedBounds=round.bounds;
                ReadPanels(reader,round,points,normals,uv,indices);
                material = null;
                icon = null;
            }
        }

        sealed class Panel
        {
            public Vector3 pivot,fold;
            public Mesh blade;
        }

        static Vector3 V(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());

        static void ReadPanels(BinaryReader input,Mesh round,Vector3[] points,Vector3[] normals,Vector2[] uv,int[] indices)
        {
            if(input.ReadInt32()!=8) throw new InvalidDataException("AAM-30 requires two banks of four panels");
            var panelsRead=new Panel[8];
            var ids=new int[points.Length];
            var folded=(Vector3[])points.Clone();
            var foldedNormals=(Vector3[])normals.Clone();
            var tangents=round.tangents;
            for(int n=0;n<panelsRead.Length;n++)
            {
                int start=input.ReadInt32(),count=input.ReadInt32();
                if(start<0 || count<3 || count>points.Length-start) throw new InvalidDataException("Panel span");
                var panel=panelsRead[n]=new Panel{pivot=V(input),fold=V(input)};
                var rot=Quaternion.Euler(panel.fold);
                var pos=new Vector3[count];
                var nrm=new Vector3[count];
                var u=new Vector2[count];
                var tan=new Vector4[count];
                for(int j=0;j<count;j++)
                {
                    int k=start+j;
                    if(ids[k]!=0) throw new InvalidDataException("Duplicate fin");
                    ids[k]=n+1;
                    pos[j]=points[k]-panel.pivot; nrm[j]=normals[k]; u[j]=uv[k]; tan[j]=tangents[k];
                    folded[k]=panel.pivot+rot*pos[j];
                    foldedNormals[k]=rot*normals[k];
                }
                var tris=new List<int>();
                foreach(int k in indices) if(ids[k]==n+1) tris.Add(k-start);
                if(tris.Count==0 || tris.Count%3!=0)throw new InvalidDataException("Unconnected fin");
                panel.blade=new Mesh{name="AAM30 blade "+(n+1),hideFlags=HideFlags.HideAndDontSave,
                    vertices=pos,normals=nrm,uv=u,tangents=tan,triangles=tris.ToArray()};
            }
            if(input.BaseStream.Position!=input.BaseStream.Length) throw new InvalidDataException("AAM-30 rig payload");
            var body=new List<int>();
            for(int i=0;i<indices.Length;i+=3)
            {
                int id=ids[indices[i]];
                if(ids[indices[i+1]]!=id || ids[indices[i+2]]!=id) throw new InvalidDataException("Triangle spans hinge");
                if(id!=0) continue;
                body.Add(indices[i]); body.Add(indices[i+1]); body.Add(indices[i+2]);
            }
            // One static renderer per stored round, independent of the eight
            // animated Transform references on each newly spawned projectile.
            var packed=new Mesh{name="AAM30 stowed",hideFlags=HideFlags.HideAndDontSave,
                vertices=folded,normals=foldedNormals,uv=uv,triangles=indices};
            packed.RecalculateTangents();
            open=UnityEngine.Object.Instantiate(round);
            open.name="AAM30 rail";
            open.hideFlags=HideFlags.HideAndDontSave;
            round.triangles=body.ToArray();
            round.bounds=DeployedBounds;
            mesh=round;
            stowed=packed;
            panels=panelsRead;
        }

        static void Rig(Missile missile, MeshRenderer source)
        {
            var fins=new Missile.FoldingFin[panels.Length];
            for(int i=0;i<panels.Length;i++)
            {
                Panel panel=panels[i];
                var child=new GameObject("AAM30 hinge "+(i+1)){layer=missile.gameObject.layer};
                var t=child.transform;
                t.SetParent(missile.transform,false);
                t.localPosition=panel.pivot;
                // Browser shows the deployed silhouette. StartMissile selects
                // the launch pose synchronously on the server and observers.
                t.localRotation=Quaternion.identity;
                child.AddComponent<MeshFilter>().sharedMesh=panel.blade;
                var r=child.AddComponent<MeshRenderer>();
                r.sharedMaterial=material;
                r.shadowCastingMode=source.shadowCastingMode;
                r.receiveShadows=source.receiveShadows;
                r.renderingLayerMask=source.renderingLayerMask;
                var fin=fins[i]=new Missile.FoldingFin();
                void Set(string key,object value)=>AccessTools.Field(typeof(Missile.FoldingFin),key).SetValue(fin,value);
                Set("fin",t); Set("foldAngle",panel.fold); Set("deployAngle",Vector3.zero);
                // Same deploySpeed across the array. Native UnfoldFins terminates
                // the entire animation when the last hinge reaches its stop.
                Set("deploySpeed",1f);
            }
            AccessTools.Field(typeof(Missile),"foldingFins").SetValue(missile,fins);
            AamFinClearance.Attach(missile,panels.Length);
        }

        internal static void Apply(GameObject root)
        {
            if (!root) throw new ArgumentNullException(nameof(root));
            var filter = root.GetComponent<MeshFilter>();
            var renderer = root.GetComponent<MeshRenderer>();
            if (!filter || !renderer || !renderer.sharedMaterial)
                throw new InvalidOperationException("Missing AAM2 renderer on " + root.name);
            Load();
            if (!material)
            {
                // Clone once. Never change the shared Weapons4 material.
                var m = new Material(renderer.sharedMaterial)
                {
                    name = "AAM30_Weapons4",
                    hideFlags = HideFlags.HideAndDontSave
                };
                m.SetTexture("_BaseMap", color);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", color);
                m.SetTexture("_BumpMap", normal);
                m.SetTexture("_MetallicGlossMap", surface);
                m.SetTexture("_OcclusionMap", cavity);
                m.EnableKeyword("_NORMALMAP");
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
                material = m;
            }
            var missile=root.GetComponent<Missile>();
            filter.sharedMesh = missile ? mesh : AamFinClearance.Forward(root.GetComponent<MountedMissile>()) ? open : stowed;
            renderer.sharedMaterial = material;
            if(missile)Rig(missile,renderer);
        }

        internal static Sprite Icon(Sprite source)
        {
            Load();
            if (!icon)
            {
                var rect = new Rect(0, 0, iconTexture.width, iconTexture.height);
                var pivot = source ? new Vector2(source.pivot.x / source.rect.width,
                                                  source.pivot.y / source.rect.height) : new Vector2(.5f, .5f);
                icon = Sprite.Create(iconTexture, rect, pivot,
                                     source ? source.pixelsPerUnit : 100f, 0, SpriteMeshType.FullRect);
                icon.name = "weaponIcon_AAM30";
                icon.hideFlags = HideFlags.HideAndDontSave;
            }
            return icon;
        }
    }
}

