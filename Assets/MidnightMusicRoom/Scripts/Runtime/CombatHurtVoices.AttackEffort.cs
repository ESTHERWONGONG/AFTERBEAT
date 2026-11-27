using MidnightMusicRoom.Core;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class CombatHurtVoices
    {
        AudioClip[] effortLight,effortHeavy;
        AudioSource effortSource;
        long lastEffortPlan=-1;
        int lastEffortReplyBeat=-1;
        int lightEffortSelection;
        double lastEffortAt=-100;
        public int AttackEffortCount {get;private set;}
        public int SuppressedAttackEfforts {get;private set;}
        public string LastEffortClipName {get;private set;}="";
        public long LastEffortPlanId=>lastEffortPlan;
        public double LastEffortInputSongTime {get;private set;}=-100;
        public double LastEffortPlayedSongTime {get;private set;}=-100;
        public AudioSource AttackEffortSource=>effortSource;
        public bool EffortClipsReady=>Valid(effortLight)&&Valid(effortHeavy);

        static AudioClip[] LoadV22(params string[] names)
        {
            var clips=new AudioClip[names.Length];
            for(int i=0;i<names.Length;i++)clips[i]=Resources.Load<AudioClip>("Audio/CombatVoicesV22/"+names[i]);
            return clips;
        }
        void InitializeAttackEffort()
        {
            effortLight=LoadV22("PlayerEffortA","PlayerEffortB");effortHeavy=LoadV22("PlayerEffortHeavy");
            if(!EffortClipsReady)Debug.LogError("The short CC0 attack efforts are missing from Audio/CombatVoicesV22.");
        }
        void HandleAttackEffortEvent(string message)
        {
            if(message=="Restart")
            {
                StopAttackEffort();lastEffortPlan=-1;lastEffortReplyBeat=-1;lastEffortAt=-100;lightEffortSelection=0;
                AttackEffortCount=SuppressedAttackEfforts=0;LastEffortClipName="";LastEffortInputSongTime=LastEffortPlayedSongTime=-100;
            }
            else if(message=="AttackCancelled"||message=="Lost"||message=="Won")StopAttackEffort();
            else if(message=="Paused"){if(effortSource)effortSource.Pause();}
            else if(message=="Resumed"){if(effortSource)effortSource.UnPause();}
        }
        public void NotifyAcceptedAttack(RhythmAttackRequestResult request)
        {
            // Confirms the input at acceptance, including a buffered link. Waiting for Started
            // would delay this by the previous recovery. Accuracy is the sequencer's snapshot;
            // neither a second timing window nor an impact event participates here.
            var plan=request.RequestedPlan;
            if(!request.Accepted||plan==null||plan.Id<=lastEffortPlan||game==null||!game.HasStarted||game.Paused||
                game.Rules.Dead||game.Rules.Won||!plan.OnBeat||!EffortClipsReady||
                !game.OnboardingAbilitiesUnlocked||!game.HasNearbyCombatEnemy())return;
            lastEffortPlan=plan.Id;
            PlayAcceptedEffort(plan.Kind==RhythmAttackKind.Heavy,plan.InputSongTime);
        }
        public void NotifyAcceptedBeatHit(int beat,double inputSongTime)
        {
            // The controller has accepted the existing response window already; no second timing judgement.
            if(beat<=lastEffortReplyBeat||game==null||!game.HasStarted||game.Paused||game.Rules.Dead||game.Rules.Won||
                !EffortClipsReady||!game.HasNearbyCombatEnemy())return;
            lastEffortReplyBeat=beat;PlayAcceptedEffort(false,inputSongTime);
        }
        void PlayAcceptedEffort(bool heavy,double inputSongTime)
        {
            double now=game.Clock.AudioElapsed;
            if(now-lastEffortAt<.32||(PlayerVoiceSource!=null&&PlayerVoiceSource.isPlaying))
            { SuppressedAttackEfforts++;return; }
            if(effortSource==null)
            {
                var go=new GameObject("ShortAttackEffortVoice");go.transform.SetParent(game.PlayerRoot,false);
                go.transform.localPosition=Vector3.up*.92f;
                effortSource=go.AddComponent<AudioSource>();effortSource.playOnAwake=false;
                effortSource.loop=false;effortSource.dopplerLevel=0;effortSource.spatialBlend=.12f;
                effortSource.rolloffMode=AudioRolloffMode.Linear;effortSource.minDistance=1.5f;
                effortSource.maxDistance=12;effortSource.priority=96;
            }
            effortSource.Stop();effortSource.clip=heavy?effortHeavy[0]:effortLight[lightEffortSelection++%effortLight.Length];
            effortSource.pitch=1;
            effortSource.volume=(audioMix!=null?audioMix.SfxGain:.45f)*(heavy?.36f:.28f);
            effortSource.Play();lastEffortAt=now;LastEffortClipName=effortSource.clip.name;
            LastEffortInputSongTime=inputSongTime;LastEffortPlayedSongTime=now;AttackEffortCount++;
        }
        void StopAttackEffort(){if(effortSource)effortSource.Stop();}
    }
}
