using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>Small inlaid stage marks distinguish a landing or entrance from an attack radius.</summary>
    public sealed class StageSpotMark : MonoBehaviour
    {
        Mesh mesh;
        LineRenderer signal;
        MeshRenderer ink;
        MaterialPropertyBlock block;
        public void Initialize(LineRenderer cue, float radius, bool entrance, Material material)
        {
            signal=cue;signal.forceRenderingOff=true;
            var v=new List<Vector3>();var c=new List<Color32>();var t=new List<int>();
            void Flare(Vector2 origin,Vector2 direction,float length,float width,Color32 shade)
            {
                var n=new Vector2(-direction.y,direction.x)*width;
                var a=origin+direction*length*.25f;
                var positions=new[]{origin,a+n,origin+direction*length,a-n};
                int j=v.Count;
                foreach(var p in positions){v.Add(new Vector3(p.x*radius,0,p.y*radius));c.Add(shade);}
                t.Add(j);t.Add(j+1);t.Add(j+2);t.Add(j);t.Add(j+2);t.Add(j+3);
            }
            Color32 gold=new Color32(237,189,117,209), ivory=new Color32(252,225,165,216);
            if(entrance)
            {
                // Open staff ends and a small north-pointing sign, leaving the doorway clear.
                for(int side=-1;side<=1;side+=2)
                {
                    var inward=Vector2.left*side;
                    for(int n=0;n<2;n++)
                        Flare(new Vector2(.91f*side,n*.095f),inward,.49f-.10f*n,.014f,gold);
                    Flare(new Vector2(.28f*side,-.12f),new Vector2(-side*.77f,.64f),.33f,.018f,ivory);
                }
            }
            else
            {
                for(int k=0;k<4;k++)
                {
                    float a=(45+90*k)*Mathf.Deg2Rad;
                    var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    var cross=new Vector2(-d.y,d.x);
                    var center=d*.68f;
                    Flare(center-d*.11f,d,.22f,.037f,ivory);
                    Flare(center-cross*.105f,cross,.21f,.016f,gold);
                    Flare(d*.83f+cross*.012f,cross,.14f,.010f,gold);
                }
            }
            mesh=new Mesh{name=entrance?"Entrance_staff_inlay":"Landing_position_pins"};
            mesh.SetVertices(v);mesh.SetColors(c);mesh.SetTriangles(t,0);mesh.RecalculateBounds();
            var child=new GameObject("BrassStageInlay",typeof(MeshFilter),typeof(MeshRenderer));
            child.transform.SetParent(transform,false);child.GetComponent<MeshFilter>().sharedMesh=mesh;
            ink=child.GetComponent<MeshRenderer>();ink.sharedMaterial=material;ink.shadowCastingMode=ShadowCastingMode.Off;ink.receiveShadows=false;
            block=new MaterialPropertyBlock();
        }
        void LateUpdate()
        {
            if(!ink)return;
            if(!signal || block==null){ink.enabled=false;return;}
            ink.enabled=signal.enabled;
            float pulse=Mathf.Clamp01((signal.widthMultiplier-.80f)*1.2f);
            block.SetColor("_Tint",new Color(1.02f+.38f*pulse,.96f+.15f*pulse,.83f,1));
            ink.SetPropertyBlock(block);
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
