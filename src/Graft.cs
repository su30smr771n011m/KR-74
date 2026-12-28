using System;using System.Collections;using System.Collections.Generic;using System.Linq;using System.Reflection;using Newtonsoft.Json.Linq;using UnityEngine;
using Obj=UnityEngine.Object;
namespace KR74 {
 /// Reads and writes the game's serialized fields by name, also deep inside lists, from the values in KR74.json.
 static class Graft {
  const BindingFlags BF=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
  public static FieldInfo Field(Type t,string n){for(;t!=null&&t!=typeof(object);t=t.BaseType){var f=t.GetField(n,BF);if(f!=null)return f;}throw new MissingFieldException("the game has no field "+n);}
  public static T Get<T>(object o,string n)=>(T)Field(o.GetType(),n).GetValue(o);
  public static void Set(object o,string n,object v){var f=Field(o.GetType(),n);f.SetValue(o,v);}
  static IEnumerable<FieldInfo> Fields(Type t){for(;t!=null&&t!=typeof(object)&&t!=typeof(MonoBehaviour)&&t!=typeof(ScriptableObject);t=t.BaseType)foreach(var f in t.GetFields(BF))if(!f.IsNotSerialized&&!f.IsInitOnly&&(f.IsPublic||f.GetCustomAttribute<SerializeField>()!=null))yield return f;}
  public static T Clone<T>(T src,GameObject to) where T:Component{var c=(T)to.AddComponent(src.GetType());foreach(var f in Fields(src.GetType()))f.SetValue(c,f.GetValue(src));return c;}
  static object Twin(object o){if(o==null||o is Obj||o is string||o.GetType().IsValueType)return o;var t=Activator.CreateInstance(o.GetType());foreach(var f in Fields(o.GetType()))f.SetValue(t,f.GetValue(o));return t;}
  /// path like joints[0].breakForce
  public static void Put(object o,string path,JToken v,Func<string,GameObject> find)=>Step(o,path.Replace("[",".[").Split('.'),0,v,find);
  static object Step(object o,string[] p,int i,JToken v,Func<string,GameObject> find){
   if(p[i][0]=='['){var l=(IList)o;int k=int.Parse(p[i].Trim('[',']'));l[k]=i==p.Length-1?Make(l[k]?.GetType(),v,l[k],find):Step(l[k],p,i+1,v,find);return o;}
   var f=Field(o.GetType(),p[i]);var e=f.GetValue(o);f.SetValue(o,i==p.Length-1?Make(f.FieldType,v,e,find):Step(e,p,i+1,v,find));return o;}
  static object Make(Type t,JToken v,object old,Func<string,GameObject> find){
   if(v.Type==JTokenType.Null)return null;
   if(typeof(Obj).IsAssignableFrom(t)){var s=((string)v).Split(':');var g=find(s[0]);if(t==typeof(GameObject))return g;if(t==typeof(Transform))return g.transform;var c=g.GetComponent(t);if(!c)throw new MissingComponentException(s[0]+" has no "+t.Name);return c;}
   if(t.IsEnum)return v.Type==JTokenType.String?Enum.Parse(t,(string)v):Enum.ToObject(t,(int)v);
   if(t==typeof(bool))return v.Type==JTokenType.Boolean?(bool)v:(int)v!=0;
   if(t==typeof(Vector3))return V(v);
   if(t.IsPrimitive||t==typeof(string))return v.ToObject(t);
   bool array=t.IsArray;if(array||typeof(IList).IsAssignableFrom(t)){
    var et=array?t.GetElementType():t.GetGenericArguments()[0];var a=(JArray)v;var was=old as IList;
    var r=array?(IList)Array.CreateInstance(et,a.Count):(IList)Activator.CreateInstance(t);
    for(int i=0;i<a.Count;i++){object tpl=was!=null&&was.Count>0?was[Math.Min(i,was.Count-1)]:null;var e=Make(et,a[i],Twin(tpl),find);if(array)r[i]=e;else r.Add(e);}return r;}
   var x=old??Activator.CreateInstance(t);foreach(var q in (JObject)v){var f=Field(t,q.Key);f.SetValue(x,Make(f.FieldType,q.Value,f.GetValue(x),find));}return x;}
  public static Vector3 V(JToken v)=>v is JArray?new Vector3((float)v[0],(float)v[1],(float)v[2]):new Vector3((float)v["x"],(float)v["y"],(float)v["z"]);
  public static Quaternion Q(JToken v)=>new Quaternion((float)v[0],(float)v[1],(float)v[2],(float)v[3]);
 }
}
