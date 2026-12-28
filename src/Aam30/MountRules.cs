using System;
using System.Collections.Generic;

namespace KR74.Aam30
{
    // The optional Flanker addon builds the selector's conflict tables before
    // Ifrit registers its Scythe variants. Keep those same rules on both sides.
    internal static class MountRules
    {
        internal static int Extend(object rules, Dictionary<string,string> keys)
        {
            var type=rules.GetType();
            var ia=type.GetField("setA");
            var ib=type.GetField("setB");
            var ka=type.GetField("mountA");
            var kb=type.GetField("mountB");
            if(!(ia?.GetValue(rules) is int[] a) || !(ib?.GetValue(rules) is int[] b) ||
               !(ka?.GetValue(rules) is string[] left) || !(kb?.GetValue(rules) is string[] right) ||
               a.Length!=b.Length || a.Length!=left.Length || a.Length!=right.Length)
                throw new InvalidOperationException("Unexpected SU30RLoadoutRules layout");

            var seen=new HashSet<(int,string,int,string)>();
            for(int i=0;i<a.Length;i++)seen.Add((a[i],left[i],b[i],right[i]));
            var extra=new List<(int,string,int,string)>();
            for(int i=0;i<a.Length;i++)
            {
                if(string.IsNullOrEmpty(left[i]) || string.IsNullOrEmpty(right[i]))continue;
                void Add(string x,string y)
                {
                    var entry=(a[i],x,b[i],y);
                    if(seen.Add(entry))extra.Add(entry);
                }
                if(keys.TryGetValue(left[i],out var x))Add(x,right[i]);
                if(keys.TryGetValue(right[i],out var y))Add(left[i],y);
                if(x!=null && y!=null)Add(x,y);
            }
            if(extra.Count==0)return 0;
            int n=a.Length, size=n+extra.Count;
            // Resize into new arrays so the source aircraft can never be changed
            // through an array shared by a prefab clone.
            Array.Resize(ref a,size); Array.Resize(ref b,size);
            Array.Resize(ref left,size); Array.Resize(ref right,size);
            foreach(var rule in extra)
            {
                (a[n],left[n],b[n],right[n])=rule;
                n++;
            }
            ia.SetValue(rules,a); ib.SetValue(rules,b);
            ka.SetValue(rules,left); kb.SetValue(rules,right);
            return extra.Count;
        }
    }
}
