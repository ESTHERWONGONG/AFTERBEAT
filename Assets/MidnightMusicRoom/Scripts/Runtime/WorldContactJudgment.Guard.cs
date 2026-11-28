using System;
using UnityEngine;
using Enemy = MidnightMusicRoom.FreeRhythmCombatController.FreeEnemy;

namespace MidnightMusicRoom
{
    public sealed partial class WorldContactJudgment
    {
        sealed class GuardSign
        {
            public Card left, right, centre, beatOne, beatTwo;
            public void Hide()
            {
                left.renderer.enabled = right.renderer.enabled = centre.renderer.enabled = false;
                beatOne.renderer.enabled = beatTwo.renderer.enabled = false;
            }
        }

        GuardSign[] guardSigns;
        Texture2D guardLeaf, guardShield, echoNote;
        double counterAt = double.NegativeInfinity;

        void PrepareGuardSigns(Transform group)
        {
            guardLeaf = Load("GuardLeaf");
            guardShield = Load("GuardShield");
            echoNote = Resources.Load<Texture2D>("MidnightHUD/note_eighth");
            guardSigns = new GuardSign[game.Enemies.Count];
            for (int i=0;i<guardSigns.Length;i++)
            {
                var root = new GameObject("PuppetBeatCue" + (i+1)).transform;
                root.SetParent(group,false);
                guardSigns[i] = new GuardSign {
                    left=NewCard("LeftInlay",root),right=NewCard("RightInlay",root),
                    centre=NewCard("GuardEmblem",root),beatOne=NewCard("EchoFirst",root),beatTwo=NewCard("EchoSecond",root)
                };
                var sign=guardSigns[i];
                sign.left.image=sign.right.image=guardLeaf;
                sign.centre.image=guardShield;
                sign.beatOne.image=sign.beatTwo.image=echoNote;
            }
        }

        void HideGuardSigns()
        {
            counterAt=double.NegativeInfinity;
            if (guardSigns!=null) foreach (var sign in guardSigns) sign.Hide();
        }

        void TickGuardSigns(Transform view, double now)
        {
            if (guardSigns==null) return;
            int incoming = game.NextGuardBeat;
            bool active=game.HasStarted && !game.Paused && !game.Rules.Dead && !game.Rules.Won;
            for (int i=0;i<guardSigns.Length;i++)
            {
                var enemy=game.Enemies[i];
                var sign=guardSigns[i];
                sign.Hide();
                if (!active || enemy==null || !enemy.IsAlive || !enemy.Root) continue;
                bool echo = enemy==game.EchoOpponent;
                // Normal guard/counter is read on the moving limbs; keep this score only for Echo.
                if(!echo) continue;
                bool riposte = !echo && enemy==game.LastParriedEnemy && now>=counterAt
                    && now-counterAt<game.musicTrack.Interval(game.Clock.CurrentBeat);
                bool guard = incoming>=0 && game.AdvertisesGuard(enemy) && enemy.ResolveBeat==incoming;
                if (!guard && !echo && !riposte) continue;
                var point=enemy.Root.position + Vector3.up*(enemy.HeadHeight+.28f);
                if (echo&&!game.EchoListening) point=game.PlayerPosition+Vector3.up*1.57f;
                var camera=game.ActiveCamera;
                var projected=camera.WorldToViewportPoint(point);
                if (projected.z<=camera.nearClipPlane || projected.x<0 || projected.x>1 || projected.y<0 || projected.y>1) continue;
                // Match screen weight over a useful distance while keeping real depth/occlusion.
                float unit = Mathf.Clamp(Vector3.Distance(point,camera.ViewportToWorldPoint(
                    new Vector3(projected.x,projected.y+.05f,projected.z))),.17f,.48f);
                point-=view.forward*.035f;
                float t=echo?game.DuelProgress:riposte?1:Mathf.Clamp01((float)(1-(game.musicTrack.BeatTime(incoming)-now)/game.musicTrack.Interval(incoming)));
                float ease=t*t*(3-2*t);
                float gap=unit*Mathf.Lerp(.92f,.38f,ease);
                var gold=new Color(1.62f,1.22f,.64f,1);
                var blue=new Color(.49f,1.02f,1.44f,.93f);
                Color outside=echo?blue:gold;
                float angle=riposte?24f:Mathf.Lerp(16f,0,ease);
                DrawCard(sign.left,point-view.right*gap,view.rotation*Quaternion.Euler(0,0,angle),unit*.73f,outside);
                DrawCard(sign.right,point+view.right*gap,view.rotation*Quaternion.Euler(0,180,-angle),unit*.73f,outside);
                if(echo)
                {
                    int played=game.EchoListening?game.EchoCueCount:game.EchoStep;
                    Color dim = new Color(.62f,.89f,1.21f,.65f);
                    DrawCard(sign.beatOne,point-view.right*(unit*.23f),view.rotation,unit*.88f,played>=1?gold:dim);
                    DrawCard(sign.beatTwo,point+view.right*(unit*.23f),view.rotation,unit*.88f,played>=2?gold:dim);
                }
                else
                {
                    sign.centre.image=riposte?spark:guardShield;
                    float width=unit*(riposte?1.07f:.82f+.23f*ease);
                    DrawCard(sign.centre,point,view.rotation,width,Color.Lerp(new Color(1.05f,.81f,.56f,.81f),gold,ease));
                }
            }
        }
    }
}
