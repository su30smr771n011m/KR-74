// Stage gain logic adapted from Resolute 0.8.4 LanceExhaustStage.
// Copyright (c) 2026 RValeWorks, MIT. See LICENSE.Resolute.txt.
using UnityEngine;
using static KR74.Aam30.AamProfile;

namespace KR74.Aam30
{
    internal sealed class AamPlume
    {
        readonly Transform owner;
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        readonly MeshRenderer liner,cavity;
        readonly Mesh outlet;
        readonly AamConeRenderer volume;
        readonly AamDistantGlow distant;
        float previousHot=-1f,previousLight=-1f;
        int layer=-1;
        public bool Visible => volume.Core && volume.Core.enabled;

        internal static void Prepare() { AamEffectResources.Prepare(); AamConeRenderer.Prepare(); }

        internal AamPlume(Transform root)
        {
            owner=root;
            outlet=Recess();
            liner=AamEffectResources.Render(root,"AAM30 cavity",outlet,AamEffectResources.Backing);
            cavity=AamEffectResources.Render(root,"AAM30 cavity glow",outlet,AamEffectResources.Glow);
            volume=new AamConeRenderer(root);
            distant=new AamDistantGlow(root,volume.Core);
            Hide();
        }

        private static Mesh Recess()
        {
            // Follow Art/geometry.py's nozzle wall inward from its 68 mm
            // mouth. Keep the outer lip and its metal finish visible when lit.
            var points=new Vector3[Sides*3];
            var colors=new Color[points.Length];
            for(int i=0;i<Sides;i++)
            {
                float a=i*(2f*Mathf.PI/Sides);
                var xy=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0f);
                points[i]=xy*.066f+Vector3.forward*(Mouth+.001f);
                points[i+Sides]=xy*.059f+Vector3.forward*(Mouth+.021f);
                points[i+2*Sides]=xy*.001f+Vector3.forward*(Mouth+.090f);
                colors[i]=new Color(.32f,.32f,.32f,1);
                colors[i+Sides]=new Color(.71f,.71f,.71f,1);
                colors[i+2*Sides]=Color.white;
            }
            var mesh=new Mesh {name="AAM30 inset throat",vertices=points,colors=colors,triangles=Triangles(3)};
            mesh.RecalculateBounds();
            return mesh;
        }

        static int[] Triangles(int cells)
        {
            var indices=new int[(cells-1)*Sides*6];
            int cursor=0;
            for(int j=0;j<cells-1;j++)
                for(int i=0;i<Sides;i++)
                {
                    int a=j*Sides+i,b=j*Sides+(i+1)%Sides;
                    indices[cursor++]=a; indices[cursor++]=b; indices[cursor++]=b+Sides;
                    indices[cursor++]=a; indices[cursor++]=b+Sides; indices[cursor++]=a+Sides;
                }
            return indices;
        }

        void Gain(MeshRenderer r,Color tint,float gain)
        {
            block.Clear();
            block.SetColor("_BaseColor",new Color(tint.r*gain,tint.g*gain,tint.b*gain,1f));
            r.SetPropertyBlock(block);
            r.enabled=true;
        }
        internal void Update(float amount,float hot,float expansion)
        {
            if(amount<=0f){ Hide(); return; }
            if(layer!=owner.gameObject.layer)
            {
                layer=owner.gameObject.layer;
                liner.gameObject.layer=cavity.gameObject.layer=layer;
            }
            bool stageChanged=hot!=previousHot;
            distant.Show(amount,hot,layer);
            volume.Show(amount,hot,expansion,layer);
            if(stageChanged || previousLight!=amount)
            {
                Gain(liner,Color.white,.06f);
                Gain(cavity,new Color(1f,.92f,.74f),Mix(1.45f,2.1f,hot)*amount);
                previousLight=amount;
                previousHot=hot;
            }
        }
        internal void Hide()
        {
            distant.Hide();
            if(liner)liner.enabled=false;
            if(cavity)cavity.enabled=false;
            volume.Hide();
            previousLight=-1f;
        }
        internal void Dispose()
        {
            distant.Hide();
            if(outlet)Object.Destroy(outlet);
            volume.Hide();
        }
    }
}


