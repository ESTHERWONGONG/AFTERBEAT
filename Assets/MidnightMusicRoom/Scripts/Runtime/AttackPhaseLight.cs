using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>Short anticipation, impact wave and delayed glints. No damage, clock or input authority.</summary>
    internal sealed class AttackPhaseLight : MonoBehaviour
    {
        FreeRhythmCombatController game;
        Material goldInk,blueInk;
        MaterialPropertyBlock anticipationTint;
        readonly LineRenderer[] wave=new LineRenderer[6];
        readonly Vector3[] samples=new Vector3[25];
        LineRenderer preparation;
        MeshRenderer spark;
        Mesh sparkMesh;
        MaterialPropertyBlock sparkProperties;
        float scale=1, strength=1, impactScale=1;
        Vector3 contact;
        Quaternion contactRotation;
        double impactAt=-100;
        bool heavy,successful,coolEcho=true;
        public static AttackPhaseLight Create(Transform parent,FreeRhythmCombatController owner,float bodyScale)
        {
            var obj=new GameObject("AttackPhraseLight");obj.transform.SetParent(parent,false);
            var f=obj.AddComponent<AttackPhaseLight>();f.game=owner;f.anticipationTint=new MaterialPropertyBlock();f.scale=Mathf.Clamp(bodyScale,.55f,1.8f);
            var shader=Resources.Load<Shader>("MidnightHUD/WorldBeatNotes");
            f.goldInk=new Material(shader){name="PhraseWarmGold"};f.goldInk.SetColor("_Tint",new Color(1.65f,1.13f,.42f,1));
            f.blueInk=new Material(shader){name="PhraseCoolEcho"};f.blueInk.SetColor("_Tint",new Color(.27f,.55f,.77f,1));
            for(int i=0;i<6;i++)f.wave[i]=f.MakeLine("WaveArc"+i,i<3?f.goldInk:f.blueInk);
            f.preparation=f.MakeLine("LimbAnticipation",f.goldInk);
            var star=new GameObject("PointedContactSpark");star.transform.SetParent(obj.transform,false);
            f.sparkMesh=CombatImpactPresentation.MakeDirectionalSparkMesh();star.AddComponent<MeshFilter>().sharedMesh=f.sparkMesh;
            f.spark=star.AddComponent<MeshRenderer>();f.spark.sharedMaterial=f.goldInk;
            f.spark.shadowCastingMode=ShadowCastingMode.Off;f.spark.receiveShadows=false;f.spark.enabled=false;
            f.sparkProperties=new MaterialPropertyBlock();return f;
        }
        LineRenderer MakeLine(string label,Material material)
        {
            var line=new GameObject(label).AddComponent<LineRenderer>();line.transform.SetParent(transform,false);
            line.sharedMaterial=material;line.useWorldSpace=true;line.positionCount=0;
            line.receiveShadows=false;line.shadowCastingMode=ShadowCastingMode.Off;line.numCapVertices=2;
            line.startColor=line.endColor=Color.white;return line;
        }
        internal void Anticipation(Vector3 point,float progress,bool isHeavy,bool unblockable=false,float secondsToContact=float.PositiveInfinity)
        {
            if(!game.ActiveCamera)return;
            float p=Mathf.Clamp01(progress);
            float flash=1-Mathf.Clamp01(Mathf.Abs(secondsToContact-.035f)/.105f);
            float radius=scale*(unblockable?.24f:isHeavy?.20f:.16f)*Mathf.Lerp(1.25f,.8f,p);
            var q=game.ActiveCamera.transform.rotation;
            for(int i=0;i<samples.Length;i++)
            {
                float a=Mathf.Lerp(unblockable?-145:-170,unblockable?145:170,i/(float)(samples.Length-1))*Mathf.Deg2Rad;
                samples[i]=point+q*new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,0);
            }
            preparation.positionCount=samples.Length;preparation.SetPositions(samples);
            preparation.startWidth=scale*(unblockable?.009f:.004f);preparation.endWidth=scale*(.015f+.022f*flash);
            float alpha=.30f+.35f*p+.32f*flash;preparation.startColor=new Color(1,1,1,unblockable?alpha*.65f:0);preparation.endColor=new Color(1,1,1,alpha);
            anticipationTint.SetColor("_Tint",unblockable?new Color(2.0f,.16f,.065f,1):Color.Lerp(new Color(1.65f,1.13f,.42f,1),new Color(2.5f,2.25f,1.65f,1),flash));
            preparation.SetPropertyBlock(anticipationTint);
        }
        internal void ClearAnticipation(){if(preparation)preparation.positionCount=0;}
        internal void Contact(Vector3 point,Vector3 direction,bool isHeavy,bool hit,bool guarded=false,bool addSpark=false,float contactScale=1,bool blueEcho=true)
        {
            if(!game.ActiveCamera)return;
            contact=point;heavy=isHeavy;coolEcho=blueEcho;successful=hit||guarded;strength=guarded?.72f:1;impactScale=scale*Mathf.Clamp(contactScale,.55f,1.8f);
            impactAt=game.Clock.AudioElapsed;
            var view=game.ActiveCamera.transform;
            float angle=Mathf.Atan2(Vector3.Dot(direction,view.up),Vector3.Dot(direction,view.right))*Mathf.Rad2Deg;
            contactRotation=view.rotation*Quaternion.Euler(0,0,angle);
            ClearAnticipation();
            spark.enabled=successful&&addSpark;
            if(spark.enabled)spark.transform.SetPositionAndRotation(point-view.forward*.02f,contactRotation);
            Tick();
        }
        internal void Tick()
        {
            if(!game||game.Clock==null)return;
            float age=(float)(game.Clock.AudioElapsed-impactAt);
            float duration=heavy?.34f:.20f;
            if(!successful||age<0||age>=duration){foreach(var l in wave)l.positionCount=0;if(spark)spark.enabled=false;return;}
            float t=age/duration;
            if(spark.enabled)
            {
                float life=heavy?.15f:.10f,fade=1-Mathf.Clamp01(age/life);
                spark.transform.localScale=Vector3.one*impactScale*(heavy?.54f:.34f)*(.7f+.5f*t);
                sparkProperties.SetColor("_Tint",new Color(2.05f,1.36f,.39f,fade));spark.SetPropertyBlock(sparkProperties);
                if(fade<=0)spark.enabled=false;
            }
            for(int i=0;i<wave.Length;i++)
            {
                bool echo=i>=3;if(echo&&!coolEcho){wave[i].positionCount=0;continue;}float delayed=age-(echo?.055f:0);
                if(delayed<0){wave[i].positionCount=0;continue;}
                float p=Mathf.Clamp01(delayed/duration),radius=impactScale*Mathf.Lerp(.06f,heavy?1.18f:.46f,1-Mathf.Pow(1-p,2));
                float alpha=(1-p)*(1-p)*strength*(echo?.26f:.78f);
                float from=(i%3)*120+8,to=from+103;
                for(int j=0;j<samples.Length;j++)
                {
                    float a=Mathf.Lerp(from,to,j/(float)(samples.Length-1))*Mathf.Deg2Rad;
                    float corrugation=1+.035f*Mathf.Sin(a*9-p*6);
                    samples[j]=contact+contactRotation*new Vector3(Mathf.Cos(a)*radius*corrugation,Mathf.Sin(a)*radius*corrugation,-.01f);
                }
                wave[i].positionCount=samples.Length;wave[i].SetPositions(samples);
                wave[i].startWidth=impactScale*(heavy?.024f:.012f)*(1-p);wave[i].endWidth=wave[i].startWidth*.30f;
                wave[i].startColor=new Color(1,1,1,alpha);wave[i].endColor=new Color(1,1,1,alpha*.32f);
            }
        }
        internal void ResetLights(){impactAt=-100;successful=false;ClearAnticipation();foreach(var l in wave)if(l)l.positionCount=0;if(spark)spark.enabled=false;}
        void OnDisable()=>ResetLights();
        void OnDestroy(){if(goldInk)Destroy(goldInk);if(blueInk)Destroy(blueInk);if(sparkMesh)Destroy(sparkMesh);}
    }
}
