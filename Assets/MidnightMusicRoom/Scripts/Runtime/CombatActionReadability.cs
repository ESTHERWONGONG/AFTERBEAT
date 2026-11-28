using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    // Limb-attached presentation of the existing guard and one-use counter opportunity.
    // Never creates a defence window, changes a judgment, or applies damage.
    [DefaultExecutionOrder(925)]
    public sealed class CombatActionReadability : MonoBehaviour
    {
        FreeRhythmCombatController game;
        Transform leftHand, rightHand;
        Material ink;
        LineRenderer shield, leftCharge, rightCharge;
        readonly Vector3[] shieldPoints=new Vector3[9], chargePoints=new Vector3[24];
        MaterialPropertyBlock shieldTint, chargeTint;
        static readonly Vector2[] ShieldShape={new Vector2(0,-.32f),new Vector2(-1,-.13f),new Vector2(-1,.20f),new Vector2(-.55f,.25f),new Vector2(0,.32f),new Vector2(.55f,.25f),new Vector2(1,.20f),new Vector2(1,-.13f),new Vector2(0,-.32f)};
        double guardAt=-100, successAt=-100;
        public bool CounterReadyVisible { get; private set; }
        public bool GuardContactVisible { get; private set; }
        public int GuardContactsPresented { get; private set; }

        public static CombatActionReadability Attach(FreeRhythmCombatController owner)
        {
            var fx=owner.GetComponent<CombatActionReadability>();if(fx)return fx;
            fx=owner.gameObject.AddComponent<CombatActionReadability>();fx.game=owner;fx.shieldTint=new MaterialPropertyBlock();fx.chargeTint=new MaterialPropertyBlock();
            fx.ink=new Material(Resources.Load<Shader>("MidnightHUD/WorldBeatNotes")){name="GuardContactGold"};
            fx.shield=fx.Line("ForearmGuardContact");fx.leftCharge=fx.Line("LeftCounterCharge");fx.rightCharge=fx.Line("RightCounterCharge");
            owner.GameplayEvent+=fx.Event;return fx;
        }
        LineRenderer Line(string name)
        {
            var l=new GameObject(name).AddComponent<LineRenderer>();l.transform.SetParent(transform,false);
            l.sharedMaterial=ink;l.useWorldSpace=true;l.positionCount=0;l.numCapVertices=3;l.numCornerVertices=3;
            l.shadowCastingMode=ShadowCastingMode.Off;l.receiveShadows=false;return l;
        }
        void Event(string kind)
        {
            if(kind=="GuardAttempt")guardAt=game.Clock.AudioElapsed;
            else if(kind=="Parry"){successAt=game.Clock.AudioElapsed;GuardContactsPresented++;}
            else if(kind=="Hurt"||kind=="Restart"||kind=="Lost"||kind=="Won")
            {guardAt=successAt=-100;Clear();if(kind=="Restart")GuardContactsPresented=0;}
        }
        void Clear(){if(shield)shield.positionCount=0;if(leftCharge)leftCharge.positionCount=0;if(rightCharge)rightCharge.positionCount=0;CounterReadyVisible=GuardContactVisible=false;}
        void LateUpdate()
        {
            if(!game||game.Clock==null)return;
            if(!game.HasStarted||game.Paused||game.Rules.Dead||game.Rules.Won||!game.ActiveCamera||game.TutorialCameraActive||game.TutorialTransitionActive)
            {Clear();return;}
            if(!leftHand||!rightHand)
                foreach(var t in game.PlayerRoot.GetComponentsInChildren<Transform>(true))
                {if(t.name=="LeftHand")leftHand=t;if(t.name=="RightHand")rightHand=t;}
            if(!leftHand||!rightHand){Clear();return;}
            double now=game.Clock.AudioElapsed;float age=(float)(now-successAt), readyAge=(float)(now-guardAt);
            bool contact=age>=0&&age<.26f, bracing=readyAge>=0&&readyAge<.19f;
            GuardContactVisible=contact;
            if(contact||bracing)
            {
                var center=(leftHand.position+rightHand.position)*.5f+game.PlayerFacing*.07f;
                var view=game.ActiveCamera.transform;var right=view.right;var up=Vector3.up;
                float release=contact?Mathf.Clamp01(age/.26f):0;
                float width=contact?.25f+.065f*release:.22f;
                // A single shield silhouette at the actual forearms; no emblem above the enemy.
                for(int i=0;i<ShieldShape.Length;i++)shieldPoints[i]=center+right*(ShieldShape[i].x*width)+up*ShieldShape[i].y;
                shield.positionCount=shieldPoints.Length;shield.SetPositions(shieldPoints);shield.startWidth=shield.endWidth=contact?.019f*(1-release*.65f):.008f;
                float a=contact?(1-release)*(1-release):.32f;
                shieldTint.SetColor("_Tint",new Color(contact?2.3f:1.1f,contact?1.95f:.88f,contact?1.22f:.52f,a));shield.SetPropertyBlock(shieldTint);
            }
            else shield.positionCount=0;
            CounterReadyVisible=game.CounterAvailable&&!game.EchoActive&&game.ActiveAttack==null;
            if(CounterReadyVisible)
            {
                float f=game.CounterWindowFraction;
                float pulse=.72f+.28f*(1-game.Clock.Phase);
                chargeTint.SetColor("_Tint",new Color(1.75f,1.40f,.67f,Mathf.Min(1,f*6)*pulse));
                Charge(leftCharge,leftHand.position,now,f);Charge(rightCharge,rightHand.position,now+.2,f);
            }
            else leftCharge.positionCount=rightCharge.positionCount=0;
        }
        void Charge(LineRenderer line,Vector3 point,double now,float remaining)
        {
            var view=game.ActiveCamera.transform;float span=Mathf.Lerp(70,270,remaining);
            for(int i=0;i<chargePoints.Length;i++)
            {
                float a=(float)(now*110)+span*i/(chargePoints.Length-1);a*=Mathf.Deg2Rad;
                chargePoints[i]=point+view.right*(Mathf.Cos(a)*.10f)+view.up*(Mathf.Sin(a)*.12f)-view.forward*.018f;
            }
            line.positionCount=chargePoints.Length;line.SetPositions(chargePoints);line.startWidth=.003f;line.endWidth=.016f;
            line.startColor=new Color(1,1,1,0);line.endColor=Color.white;line.SetPropertyBlock(chargeTint);
        }
        void OnDisable()=>Clear();
        void OnDestroy(){if(game)game.GameplayEvent-=Event;if(shield)Destroy(shield.gameObject);if(leftCharge)Destroy(leftCharge.gameObject);if(rightCharge)Destroy(rightCharge.gameObject);if(ink)Destroy(ink);}
    }
}
