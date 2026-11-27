using System;
using System.Collections.Generic;
using MidnightMusicRoom.Core;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Visual-only resonance on an already installed Rodin hand guard. No placeholder geometry.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(860)]
    public sealed class GauntletGlowPresentation : MonoBehaviour
    {
        sealed class Surface
        {
            public Renderer renderer;
            public Material[] original, owned;
            public Color[] resting;
            public bool[] emissive;
        }
        readonly List<Surface> surfaces=new List<Surface>();
        FreeRhythmCombatController game;
        Transform socket;
        Light fill;
        double impactAt=-100;
        float impactWeight, impactLife;
        bool subscribed;
        public bool SocketBound => socket && surfaces.Count>0;
        public float GlowWeight {get;private set;}
        public int HitPulseCount {get;private set;}

        // Call only after the real imported prop is parented to BellstrikeSocket.
        public static GauntletGlowPresentation Attach(FreeRhythmCombatController controller, Transform realSocket)
        {
            if(!controller || !realSocket || realSocket.name!="BellstrikeSocket")return null;
            var existing=realSocket.GetComponent<GauntletGlowPresentation>();
            if(existing)return existing;
            var fx=realSocket.gameObject.AddComponent<GauntletGlowPresentation>();
            if(fx.Bind(controller,realSocket))return fx;
            Destroy(fx);return null;
        }

        public bool Bind(FreeRhythmCombatController controller, Transform realSocket)
        {
            if(game || !controller || !realSocket || realSocket.name!="BellstrikeSocket")return false;
            // An empty locator must never create an invented gauntlet or a floating glow.
            var renderers=realSocket.GetComponentsInChildren<Renderer>(true);
            foreach(var renderer in renderers)
            {
                if(!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))continue;
                if(renderer is MeshRenderer && (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh))continue;
                if(renderer is SkinnedMeshRenderer skin && !skin.sharedMesh)continue;
                var source=renderer.sharedMaterials;
                if(source.Length==0)continue;
                var part=new Surface{renderer=renderer,original=source,owned=new Material[source.Length],
                    resting=new Color[source.Length],emissive=new bool[source.Length]};
                for(int i=0;i<source.Length;i++)
                {
                    if(!source[i])continue;
                    var material=new Material(source[i]){name=source[i].name+"_BellstrikeGlow_Runtime"};
                    part.owned[i]=material;
                    if(!material.HasProperty("_EmissionColor") || source[i].name.Contains("Leather"))continue;
                    part.emissive[i]=true;
                    part.resting[i]=material.GetColor("_EmissionColor");
                    material.EnableKeyword("_EMISSION");
                    // The native colour texture keeps dark leather much dimmer than pale brass.
                    if(material.HasProperty("_EmissionMap"))
                    {
                        Texture painted=material.HasProperty("_BaseMap")?material.GetTexture("_BaseMap"):material.mainTexture;
                        if(painted)material.SetTexture("_EmissionMap",painted);
                    }
                }
                renderer.sharedMaterials=part.owned;
                surfaces.Add(part);
            }
            if(surfaces.Count==0)return false;
            game=controller;socket=realSocket;
            var lightObject=new GameObject("Bellstrike_LocalWarmGlint",typeof(Light));
            lightObject.transform.SetParent(socket,false);
            fill=lightObject.GetComponent<Light>();fill.type=LightType.Point;
            fill.color=new Color(1,.66f,.20f);fill.range=.28f;fill.intensity=0;
            fill.shadows=LightShadows.None;fill.renderMode=LightRenderMode.ForceVertex;
            game.GameplayEvent+=OnEvent;subscribed=true;
            SetGlow(0);return true;
        }

        void OnEvent(string evt)
        {
            if(!game || game.Clock==null)return;
            if(evt=="Restart" || evt=="Hurt" || evt=="Lost" || evt=="Won" || evt=="AttackCancelled")
            {impactAt=-100;impactWeight=0;SetGlow(0);if(evt=="Restart")HitPulseCount=0;return;}
            if(evt=="LightImpact" || evt=="HeavyImpact" || evt=="BeatHit")
            {
                bool heavy=evt=="HeavyImpact";
                impactAt=game.Clock.AudioElapsed;
                impactLife=evt=="BeatHit"?.18f:heavy?.22f:.12f;
                impactWeight=evt=="BeatHit"?.90f:heavy?(game.PoweredAttackActive?1.30f:1f):.60f;
                HitPulseCount++;
            }
            else if(evt=="Miss") {impactAt=-100;impactWeight=0;}
        }

        void LateUpdate()
        {
            if(!SocketBound || !game || game.Clock==null)return;
            if(game.Paused)return;
            if(!game.HasStarted || game.Rules==null || game.Rules.Dead || game.Rules.Won)
            {SetGlow(0);return;}
            double now=game.Clock.AudioElapsed;
            float weight=0;
            var plan=game.ActiveAttack;
            if(plan!=null && now>=plan.StartSongTime && now<plan.ContactSongTime)
            {
                bool heavy=plan.Kind==RhythmAttackKind.Heavy;
                float lead=heavy?.25f:.13f;
                float extension=Mathf.Clamp01(1-(float)(plan.ContactSongTime-now)/lead);
                // Right-hand equipment can resonate on either light punch; heavy contact remains at the foot.
                weight=extension*extension*(heavy?(game.PoweredAttackActive?.43f:.30f):.16f);
            }
            float age=(float)(now-impactAt);
            if(age>=0 && age<impactLife)
            {
                float t=age/impactLife;
                weight=Mathf.Max(weight,impactWeight*(1-t)*(1-t));
            }
            SetGlow(weight);
        }

        void SetGlow(float value)
        {
            GlowWeight=Mathf.Clamp(value,0,1.30f);
            var gold=new Color(2.25f,1.35f,.30f)*GlowWeight;
            foreach(var part in surfaces)
                for(int i=0;i<part.owned.Length;i++)
                    if(part.owned[i] && part.emissive[i])part.owned[i].SetColor("_EmissionColor",part.resting[i]+gold);
            if(fill)fill.intensity=.72f*GlowWeight;
        }
        void OnDisable(){SetGlow(0);impactAt=-100;impactWeight=0;}
        void OnDestroy()
        {
            if(subscribed && game)game.GameplayEvent-=OnEvent;
            foreach(var part in surfaces)
            {
                if(part.renderer)part.renderer.sharedMaterials=part.original;
                foreach(var material in part.owned)if(material)Destroy(material);
            }
            surfaces.Clear();
            if(fill)Destroy(fill.gameObject);
        }
    }
}
