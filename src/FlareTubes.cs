using UnityEngine;using Obj=UnityEngine.Object;
namespace KR74 {
/// The 60 big flare tubes on each side, under the doors on the engines. They are painted, and the texture changes: a tube that has fired is empty.
/// So all tubes are painted on flat plates. A tube is one square of the plate, and when its flare is gone the square shows the picture of the empty tube, which lies beside the loaded one on the same sheet. Front row first, like the mesh.
public sealed class FlareTubes:MonoBehaviour {
 public MeshFilter left,right;public float cells=60,jump=.3828125f;      // squares on each side, 4 points each and first in the mesh; how far the empty picture lies to the right
 FlareEjector box;int shown;readonly Mesh[] own=new Mesh[2];readonly Vector2[][] full=new Vector2[2][];
 void Start(){box=GetComponent<FlareEjector>();enabled=box;}
 void LateUpdate(){
  int most=box.GetMaxAmmo(),gone=most>0?Mathf.Clamp(most-box.GetAmmo(),0,most):0;if(gone==shown)return;shown=gone;      // the game takes left and right in turn, left first
  Show(0,left,(gone+1)/2);Show(1,right,gone/2);}
 void Show(int k,MeshFilter f,int n){
  if(!f)return;if(!own[k]){own[k]=Obj.Instantiate(f.sharedMesh);full[k]=own[k].uv;f.sharedMesh=own[k];}                   // the first flare gives this aircraft its own copy of the plates
  var uv=(Vector2[])full[k].Clone();n=Mathf.Min(n,(int)cells);for(int i=0;i<n*4;i++)uv[i].x+=jump;own[k].uv=uv;}
 void OnDestroy(){foreach(var m in own)if(m)Destroy(m);}
}
}
