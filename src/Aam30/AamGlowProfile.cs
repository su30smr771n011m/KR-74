using System;

namespace KR74.Aam30
{
    // Fraction of the screen occupied by the actual bright centre is close
    // to the Scythe's 0.001 floor. The wider, dim part is a soft shoulder.
    internal static class AamGlowProfile
    {
        internal const int Size = 64;
        internal const float CenterZ = AamProfile.Mouth - .22f;

        internal static byte Alpha(int x,int y)
        {
            double u=(2*x+1.0)/Size-1, v=(2*y+1.0)/Size-1;
            double r2=u*u+v*v;
            if (r2>=1) return 0;
            double a=(.81*Math.Exp(-9*r2)+.19*Math.Exp(-3*r2))*(1-r2*r2);
            return (byte)Math.Round(255*a);
        }

        // Vertical projection scale (m11) works with zoom and off-axis views.
        // The mesh itself remains in the scene, with ordinary depth testing.
        internal static float Sample(float depth,float range,float projection,int height,
                                     float aspect,float brightness,float hot,out float span)
        {
            span=0;
            if (!(brightness>0 && depth>0 && range>0 && range<40000 && projection>0 && height>0))
                return 0;
            float pixelsPerMetre=.5f*height*projection/depth;
            float openingPixels=2*AamProfile.Radius*pixelsPerMetre;
            float unresolved=AamEnvelope.Smooth((3f-openingPixels)/2.25f);
            if (unresolved<=0) return 0;
            span=Math.Min(7.5f,Math.Max(4.5f,height*.0042f))/pixelsPerMetre;
            float d=range/15500f;
            float attenuation=(1-AamEnvelope.Smooth((range-25000)/15000))/(1+d*d);
            // Strongest from the rear. A nose-on view sees only the soft spill.
            float view=.40f+.60f*AamEnvelope.Smooth(.5f+.5f*aspect);
            return brightness*AamProfile.Mix(3.4f,5f,hot)*unresolved*attenuation*view;
        }
    }
}
