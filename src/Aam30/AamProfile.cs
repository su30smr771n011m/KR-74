// Original vertex layout for the AAM-30, following the warm crossed sheets
// used by Ward-ER and the Resolute Lance booster. No donor mesh at runtime.
using System;

namespace KR74.Aam30
{
    internal sealed class AamProfile
    {
        internal const int Sides=20;
        internal const float Mouth=-1.809f, Radius=.068f;
        internal static float Mix(float a,float b,float t)=>a+(b-a)*t;
#if !IFRIT_RUNTIME
        // Keep the original sheets only for before/after comparisons.
        const int Sheets=3, Rows=23, Across=9, LipRows=4, Fronts=4;
        const int Body=Sheets*Rows*Across;
        const int Wing=5, Band=5;
        static readonly float[] S={-1f,-.81f,-.53f,-.23f,0f,.23f,.53f,.81f,1f};
        static readonly float[] Outer={0,.054f,.42f,.82f,1,.82f,.42f,.054f,0};
        static readonly float[] Inner={0,.044f,.36f,.88f,1,.88f,.36f,.044f,0};
        static readonly float[] Foot={0,.34f,1,.34f,0};
        static readonly float[] Rim={.47f,1,.68f,.63f,0};
        static readonly float[] X=new float[Sheets], Y=new float[Sheets], LipX=new float[Sides], LipY=new float[Sides];
        public readonly float[] Vertices, Colors;
        public readonly int[] Triangles;
        readonly bool core;
        static AamProfile()
        {
            for(int i=0;i<Sheets;i++){X[i]=Cos(i*Math.PI/Sheets);Y[i]=Sin(i*Math.PI/Sheets);}
            for(int i=0;i<Sides;i++){LipX[i]=Cos(i*2*Math.PI/Sides);LipY[i]=Sin(i*2*Math.PI/Sides);}
        }
        static float Cos(double x)=>(float)Math.Cos(x);
        static float Sin(double x)=>(float)Math.Sin(x);
        public AamProfile(bool core)
        {
            this.core=core;
            int extra=core ? Sheets*Fronts*2*Wing*Band : Sides*LipRows;
            int quads=Sheets*(Rows-1)*(Across-1)+(core ? Sheets*Fronts*2*(Wing-1)*(Band-1) : Sides*(LipRows-1));
            Vertices=new float[(Body+extra)*3];
            Colors=new float[(Body+extra)*4];
            Triangles=new int[quads*6];
            int pos=0;
            for(int j=0;j<Sheets;j++) Grid(ref pos,j*Rows*Across,Rows,Across,false);
            if(core)
                for(int i=0;i<Sheets*Fronts*2;i++) Grid(ref pos,Body+i*Wing*Band,Wing,Band,false);
            else Grid(ref pos,Body,LipRows,Sides,true);
        }
        void Grid(ref int pos,int start,int rows,int columns,bool wrap)
        {
            for(int y=0;y<rows-1;y++)
            for(int x=0;x<(wrap?columns:columns-1);x++)
            {
                int a=start+y*columns+x, b=start+y*columns+(x+1)%columns;
                Triangles[pos++]=a; Triangles[pos++]=a+columns; Triangles[pos++]=b;
                Triangles[pos++]=b; Triangles[pos++]=a+columns; Triangles[pos++]=b+columns;
            }
        }
        void Set(int index,float x,float y,float distance,float g,float b,float alpha)
        {
            int v=index*3,c=index*4;
            Vertices[v]=x; Vertices[v+1]=y; Vertices[v+2]=Mouth+.001f-distance;
            Colors[c]=1; Colors[c+1]=g; Colors[c+2]=b; Colors[c+3]=alpha;
        }
        public void Morph(float hot,float expansion,float clockSeconds)
        {
            // Scale from the measured aft aperture, not the maximum fin width.
            // The NO density curve expands the envelope, while ambient pressure
            // progressively suppresses the internal compression fronts.
            float thin=expansion*expansion;
            float length=Mix(1.84f,2.758f,hot)*(1f+.215f*expansion);
            float spread=.116f+.237f*thin;
            float gain=Mix(.69f,1f,hot);
            float phase=clockSeconds*26f;
            for(int j=0;j<Rows;j++)
            {
                float t=(float)j/(Rows-1), z=t*length, fade=1f-t;
                float widening=spread*z/(1f+t*t*t*(.12f+thin*.93f));
                float outer=.066f+widening;
                float width=core ? .041f+widening*.765f : outer;
                float wind=13.7f*z-phase;
                float drift=t*t*.105f*width;
                float dx=drift*Sin(wind*.51),dy=drift*Cos(wind*.72);
                float baseAlpha=(core ? .86f : .32f)*gain*fade*fade*(1f-.50f*expansion*t);
                for(int f=0;f<Sheets;f++)
                {
                    // Advect only the fine variation. The nozzle stays seated.
                    float wave=Sin(wind+f*2.1f)+.55f*Cos(1.83f*wind-f*.72f);
                    float w=width*(1f+t*(.1f*wave));
                    float light=baseAlpha*(1f+(.022f+.17f*t)*wave);
                    for(int k=0;k<Across;k++)
                    {
                        float r=S[k],q=w*r;
                        float g=core ? .97f-.25f*t : .58f-.17f*t-.23f*Math.Abs(r);
                        float b=core ? .84f-.60f*t : .103f-.08f*t-.02f*Math.Abs(r);
                        float a=light*(core?Inner:Outer)[k]*(1f+.15f*t*r*wave);
                        Set((f*Rows+j)*Across+k,dx+q*X[f],dy+q*Y[f],z,g,b,a);
                    }
                }
            }
            if(!core)
            {
                for(int j=0;j<LipRows;j++)
                {
                    float z=.092f*j,w=.066f+z*spread;
                    for(int k=0;k<Sides;k++)
                        Set(Body+j*Sides+k,w*LipX[k],w*LipY[k],z,.42f,.055f,.012f*gain*(1f-j/3f));
                }
                return;
            }
            // Soft oblique fronts over the continuous core. One pair on each
            // side of the axis per cell. No axial knots or filled diamonds.
            float strength=Math.Max(0f,1f-expansion/.60f);
            float step=Mix(.322f,.427f,hot)*(1f+expansion*.55f);
            float start=.048f;
            int index=Body;
            for(int n=0;n<Fronts;n++)
            {
                float peak=start+step*.46f;
                float radius=(.049f+spread*peak*.53f)*(1f-.096f*n);
                float weight=.207f*strength*strength*gain*(1f-.246f*n);
                float blur=.0185f+.0075f*n;
                for(int f=0;f<Sheets;f++)
                for(int side=-1;side<=1;side+=2)
                for(int j=0;j<Wing;j++)
                {
                    float q=side*radius*(1f-Math.Abs(j-2)*.5f);
                    float axis=start+step*(j<=2?j*.23f:.46f+(j-2)*.27f);
                    for(int k=0;k<Band;k++)
                        Set(index++,X[f]*q,Y[f]*q,axis+(k-2)*blur,.965f,.83f,Foot[k]*Rim[j]*weight);
                }
                start+=step;
                step*=.939f;
            }
        }
#endif
    }
}

