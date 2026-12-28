using System;
using UnityEngine;

namespace KR74.Aam30
{
    internal static class BayLayouts
    {
        // Millimetres in each stock hardpoint frame. Keep the triple and its
        // child order intact. The outboard tails need the extra room forward.
        // The aft bay's center nose has to stay behind the divider.
        static Vector3 Mm(int x,int y,int z) => new Vector3(x,y,z)/1000f;
        // The open forward doors narrow the exit near the tails. Five can
        // stow here but cannot leave independently with stock door travel.
        static readonly Vector3[][] Forward = {
            new[] { Mm(-325,-212,318), Mm(325,-212,318), Mm(0,-180,166) },
            new[] { Mm(-375,-200,315), Mm(375,-200,315), Mm(-125,-200,190), Mm(125,-200,190) }
        };
        static readonly Vector3[][] Aft = {
            new[] { Mm(-325,-212,318), Mm(325,-212,318), Mm(0,-270,166) },
            new[] { Mm(-350,-235,212), Mm(350,-235,212), Mm(-120,-235,185), Mm(120,-235,185) },
            new[] { Mm(-460,-235,224), Mm(460,-235,224), Mm(-230,-235,202), Mm(230,-235,202), Mm(0,-270,155) }
        };
        static Vector3[][] Rows(int bay)
        {
            if (bay != 1 && bay != 2) throw new ArgumentOutOfRangeException(nameof(bay));
            return bay == 1 ? Forward : Aft;
        }
        internal static int CountLimit(int bay) => 2 + Rows(bay).Length;
        internal static Vector3 Position(int bay,int count,int index)
        {
            if (count<3 || count>CountLimit(bay)) throw new ArgumentOutOfRangeException(nameof(count));
            return Rows(bay)[count-3][index];
        }
    }
}
