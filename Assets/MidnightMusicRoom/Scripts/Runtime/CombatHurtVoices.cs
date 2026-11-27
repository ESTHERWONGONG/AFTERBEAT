using System;
using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController { CombatHurtVoices combatHurtVoices; }

    // CC0 real vocal takes. Triggered only by the authoritative damage paths, never by animations or visual hit events.
    public sealed partial class CombatHurtVoices : MonoBehaviour
    {
        sealed class Voice
        {
            public AudioSource Source;
            public double LastAt=-100;
            public int Selection;
        }
        FreeRhythmCombatController game;
        RhythmAudio audioMix;
        readonly Dictionary<Transform,Voice> voices=new Dictionary<Transform,Voice>();
        AudioClip[] playerLight,playerHeavy,puppetLight,puppetHeavy;
        public int PlayerVoiceCount {get;private set;}
        public int EnemyVoiceCount {get;private set;}
        public int SuppressedByCooldown {get;private set;}
        public string LastClipName {get;private set;}="";
        public bool ClipsReady => Valid(playerLight)&&Valid(playerHeavy)&&Valid(puppetLight)&&Valid(puppetHeavy);
        public AudioSource PlayerVoiceSource => game!=null&&voices.TryGetValue(game.PlayerRoot,out var voice)?voice.Source:null;
        public AudioSource EnemyVoiceSource(Transform actor) => actor!=null&&voices.TryGetValue(actor,out var voice)?voice.Source:null;
        static bool Valid(AudioClip[] clips){if(clips==null||clips.Length==0)return false;foreach(var clip in clips)if(clip==null)return false;return true;}
        static AudioClip[] Load(params string[] names)
        {
            var result=new AudioClip[names.Length];
            for(int i=0;i<names.Length;i++)result[i]=Resources.Load<AudioClip>("Audio/CombatVoices/"+names[i]);
            return result;
        }
        public static CombatHurtVoices Attach(FreeRhythmCombatController owner)
        {
            var component=owner.GetComponent<CombatHurtVoices>();
            if(component)return component;
            component=owner.gameObject.AddComponent<CombatHurtVoices>();component.Initialize(owner);return component;
        }
        void Initialize(FreeRhythmCombatController owner)
        {
            game=owner;audioMix=owner.GetComponent<RhythmAudio>();
            playerLight=LoadV22("PlayerLightA","PlayerLightB");playerHeavy=LoadV22("PlayerHeavyA","PlayerHeavyB");
            InitializeAttackEffort();
            puppetLight=Load("Puppet03","Puppet04","Puppet06","Puppet02");puppetHeavy=Load("Puppet05","Puppet01");
            if(!ClipsReady)Debug.LogError("The CC0 combat voice takes are missing; import Audio/CombatVoices before playing.");
            game.GameplayEvent+=OnGameEvent;
        }
        public void PlayerHurt(bool heavy,bool fatal)
        {
            if(Play(game.PlayerRoot,playerLight,playerHeavy,heavy||fatal,1f,heavy||fatal?.58f:.48f,.92f,.16f))
            { PlayerVoiceCount++; StopAttackEffort(); }
        }
        public void EnemyHurt(FreeRhythmCombatController.FreeEnemy enemy,int damage,bool heavy,bool fatal)
        {
            if(enemy==null||damage<=0)return;
            float height=enemy.PuppetMotion!=null?enemy.PuppetMotion.modelHeight:1.65f;
            float size=Mathf.InverseLerp(1.3f,2.8f,height);
            float pitch=enemy.IsBoss?.78f:enemy.DesignId==1?.94f:1.08f;
            float gain=Mathf.Lerp(.60f,.98f,size)*(heavy||fatal?1.22f:1);
            if(enemy.IsBoss)gain*=1.12f;
            if(Play(enemy.Root,puppetLight,puppetHeavy,heavy||fatal,pitch,gain,height*.73f,.78f))EnemyVoiceCount++;
        }
        bool Play(Transform actor,AudioClip[] light,AudioClip[] heavy,bool weight,float pitch,float gain,float height,float spatial)
        {
            if(game==null||!game.HasStarted||game.Paused||actor==null||!Valid(light)||!Valid(heavy))return false;
            if(!voices.TryGetValue(actor,out var voice))
            {
                var go=new GameObject("RecordedHurtVoice");go.transform.SetParent(actor,false);go.transform.localPosition=Vector3.up*height;
                var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=false;source.dopplerLevel=0;
                source.spatialBlend=spatial;source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=1.5f;source.maxDistance=16;source.priority=80;
                voice=new Voice{Source=source};voices.Add(actor,voice);
            }
            double now=game.Clock.AudioElapsed;
            if(now>=voice.LastAt&&now-voice.LastAt<.12){SuppressedByCooldown++;return false;}
            var clips=weight?heavy:light;
            int pick=voice.Selection++%clips.Length;
            voice.LastAt=now;
            voice.Source.Stop();voice.Source.clip=clips[pick];
            voice.Source.pitch=actor==game.PlayerRoot?1f:pitch*(weight?.97f:1)*(1+(pick%3-1)*.025f);
            voice.Source.volume=Mathf.Clamp01((audioMix!=null?audioMix.SfxGain:.45f)*gain);
            voice.Source.Play();LastClipName=voice.Source.clip.name;return true;
        }
        void OnGameEvent(string message)
        {
            HandleAttackEffortEvent(message);
            if(message=="Restart"){StopAll();PlayerVoiceCount=EnemyVoiceCount=SuppressedByCooldown=0;LastClipName="";return;}
            if(message!="Paused"&&message!="Resumed")return;
            foreach(var voice in voices.Values)if(voice.Source){if(message=="Paused")voice.Source.Pause();else voice.Source.UnPause();}
        }
        void StopAll(){StopAttackEffort();foreach(var voice in voices.Values){if(voice.Source)voice.Source.Stop();voice.LastAt=-100;voice.Selection=0;}}
        void OnDisable(){StopAll();}
        void OnDestroy(){if(game!=null)game.GameplayEvent-=OnGameEvent;StopAll();}
    }
}
