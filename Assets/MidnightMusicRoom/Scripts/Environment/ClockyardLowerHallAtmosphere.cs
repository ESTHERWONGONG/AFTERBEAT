using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    // A local warm graze and one indoor reflection capture. No global grade or per-frame probe.
    [DisallowMultipleComponent]
    public sealed class ClockyardLowerHallAtmosphere : MonoBehaviour
    {
        ReflectionProbe probe;
        RenderTexture capturedRoom;
        bool qualityOverride,previousRealtimeProbes,capturePending;
        public bool ProbeCaptured {get;private set;}
        public int RenderId {get;private set;}=-1;
        public string CaptureFailure {get;private set;}
        public static void Attach(GameObject root)
        {if(root&&!root.GetComponent<ClockyardLowerHallAtmosphere>())root.AddComponent<ClockyardLowerHallAtmosphere>();}
        IEnumerator Start()
        {
            var lights=transform.Find("03_Lighting");if(!lights)yield break;
            Vector3 P(float x,float h,float z)=>ClockyardRouteGeometry.ExpandLocal(new Vector3(x*1.2f,h,z*1.2f));
            var key=new GameObject("V19_WarmStoneGrazingLight",typeof(Light)).GetComponent<Light>();key.transform.SetParent(lights,false);
            key.transform.localPosition=P(12.6f,4.65f,6.5f);key.transform.localRotation=Quaternion.LookRotation(P(16.2f,.35f,10.1f)-key.transform.localPosition);
            key.type=LightType.Spot;key.color=ClockyardEnvironment.Gold;key.intensity=11.5f;key.range=20;key.spotAngle=66;
            key.shadows=LightShadows.Soft;key.shadowStrength=.72f;key.shadowBias=.035f;key.shadowNormalBias=.18f;
            probe=new GameObject("V19_IndoorStoneReflection",typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();probe.transform.SetParent(lights,false);
            probe.transform.localPosition=ClockyardBossHallLayout.Local(62.6f,6.5f,53.4f);probe.size=new Vector3(29,15,21);probe.center=Vector3.zero;
            probe.mode=ReflectionProbeMode.Realtime;probe.refreshMode=ReflectionProbeRefreshMode.ViaScripting;probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution=128;probe.hdr=true;probe.boxProjection=true;probe.intensity=.62f;probe.importance=10;probe.blendDistance=1.2f;
            probe.clearFlags=ReflectionProbeClearFlags.SolidColor;probe.backgroundColor=ClockyardEnvironment.Shadow*.32f;probe.nearClipPlane=.15f;probe.farClipPlane=36;
            probe.cullingMask=Physics.DefaultRaycastLayers;
            // Allow BuildLevel, the surface finish and candle setup to settle before capturing.
            yield return null;
            if(!probe)yield break;
            capturedRoom=new RenderTexture(128,128,16,RenderTextureFormat.DefaultHDR)
            {
                name="V21_LowerHall_OwnedReflection",dimension=TextureDimension.Cube,
                useMipMap=true,autoGenerateMips=true,filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave
            };
            if(!capturedRoom.Create()){CaptureFailure="Indoor reflection allocation failed";ReleaseCapture();yield break;}
            previousRealtimeProbes=QualitySettings.realtimeReflectionProbes;
            qualityOverride=true;capturePending=true;
            try
            {
                // The project disables ongoing realtime probes. Enable only this bounded one-shot job.
                QualitySettings.realtimeReflectionProbes=true;
                yield return null;
                if(!probe||!isActiveAndEnabled)yield break;
                RenderId=probe.RenderProbe(capturedRoom);
                double deadline=Time.realtimeSinceStartupAsDouble+5;
                while(probe&&isActiveAndEnabled&&RenderId>=0&&!probe.IsFinishedRendering(RenderId)&&Time.realtimeSinceStartupAsDouble<deadline)
                    yield return null;
                if(!probe||!isActiveAndEnabled||RenderId<0||!probe.IsFinishedRendering(RenderId)||!capturedRoom||!capturedRoom.IsCreated())
                {CaptureFailure="Indoor reflection did not complete";yield break;}
                // This is our own cubemap, not the engine's temporary realtime texture.
                probe.customBakedTexture=capturedRoom;
                probe.mode=ReflectionProbeMode.Custom;
                ProbeCaptured=true;
            }
            finally
            {
                capturePending=false;RestoreQuality();
                if(!ProbeCaptured)ReleaseCapture();
            }
        }
        void RestoreQuality()
        {
            if(!qualityOverride)return;
            QualitySettings.realtimeReflectionProbes=previousRealtimeProbes;qualityOverride=false;
        }
        void ReleaseCapture()
        {
            if(probe){probe.enabled=false;probe.customBakedTexture=null;}
            if(capturedRoom){capturedRoom.Release();Destroy(capturedRoom);capturedRoom=null;}
        }
        void OnDisable()
        {
            StopAllCoroutines();RestoreQuality();
            if(capturePending||!ProbeCaptured){capturePending=false;ReleaseCapture();}
        }
        void OnDestroy(){RestoreQuality();ReleaseCapture();}
    }
}
