using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    // Two narrow illuminated score lines show the committed path without covering the stone floor.
    public sealed class BossRushLanePresentation : MonoBehaviour
    {
        readonly LineRenderer[] lines = new LineRenderer[7];
        Material material;
        public bool Visible {get;private set;}

        public static BossRushLanePresentation Create(Transform owner)
        {
            var root=new GameObject("BossRush_GoldenScoreLane");
            root.transform.SetParent(owner,false);
            var result=root.AddComponent<BossRushLanePresentation>();
            result.Initialize();return result;
        }
        void Initialize()
        {
            material=new Material(Resources.Load<Shader>("MidnightHUD/WorldBeatNotes")){name="BossRush_ChampagneScoreLight"};
            material.SetTexture("_MainTex",Texture2D.whiteTexture);
            material.SetColor("_Tint",new Color(1.55f,1.05f,.47f,.65f));
            for(int i=0;i<lines.Length;i++)
            {
                var child=new GameObject(i<2?"ScoreRail_"+i:i<5?"TimingDiamond_"+(i-2):"RushEndCap_"+(i-5));child.transform.SetParent(transform,false);
                var line=child.AddComponent<LineRenderer>();lines[i]=line;
                line.sharedMaterial=material;line.useWorldSpace=true;line.loop=i>=2&&i<5;
                line.positionCount=i<2?25:i<5?4:25;line.numCapVertices=3;line.numCornerVertices=3;
                line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.enabled=false;
            }
        }
        public void Show(Vector3 start,Vector3 direction,float distance,float halfWidth,float progress,float phase)
        {
            direction=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            Vector3 side=Vector3.Cross(Vector3.up,direction);start.y+=.04f;
            float pulse=Mathf.Exp(-Mathf.Clamp01(phase)*8);
            material.SetColor("_Tint",new Color(1.55f+progress*.5f,1.05f+progress*.35f,.47f+progress*.2f,.45f+progress*.22f));
            for(int rail=0;rail<2;rail++)
            {
                var line=lines[rail];line.enabled=true;line.startWidth=line.endWidth=.018f+.012f*progress+.008f*pulse;
                for(int k=0;k<25;k++)
                {
                    float t=k/24f;
                    line.SetPosition(k,start+direction*(distance*t)+side*((rail==0?-1:1)*halfWidth));
                }
            }
            for(int i=2;i<5;i++)
            {
                var line=lines[i];line.enabled=true;line.startWidth=line.endWidth=.018f+.012f*pulse;
                Vector3 centre=start+direction*(distance*(i-1)/3);
                float radius=.10f+.045f*pulse;
                line.SetPosition(0,centre+direction*radius*1.8f);line.SetPosition(1,centre+side*radius*.55f);
                line.SetPosition(2,centre-direction*radius*1.8f);line.SetPosition(3,centre-side*radius*.55f);
            }
            for(int cap=0;cap<2;cap++)
            {
                var line=lines[5+cap];line.enabled=true;line.startWidth=line.endWidth=.018f+.012f*progress+.008f*pulse;
                Vector3 centre=start+direction*(cap==0?0:distance);
                for(int k=0;k<25;k++)
                {
                    float a=Mathf.PI*k/24f;
                    line.SetPosition(k,centre+side*(Mathf.Cos(a)*halfWidth)+direction*(Mathf.Sin(a)*halfWidth*(cap==0?-1:1)));
                }
            }
            Visible=true;
        }
        public void Hide(){foreach(var line in lines)if(line)line.enabled=false;Visible=false;}
        void OnDisable(){Hide();}
        void OnDestroy(){if(material)Destroy(material);}
    }
}
