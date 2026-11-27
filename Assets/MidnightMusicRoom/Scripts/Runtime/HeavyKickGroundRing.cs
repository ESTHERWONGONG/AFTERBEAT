using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>The four brass inlays share one ground surface with the heavy-action cue.</summary>
    public sealed class HeavyKickGroundRing : MonoBehaviour
    {
        readonly RaycastHit[] groundHits = new RaycastHit[16];
        Mesh quad;
        Material material;
        Camera viewCamera;
        MeshRenderer ring;
        MaterialPropertyBlock properties;
        int previous = -1, newSegment = -1;
        double gainAt = -100, releaseAt = -100;
        bool spending;

        public bool Visible => ring && ring.enabled;
        public float Progress { get; private set; }
        public int LitSegments { get; private set; }
        public float GainPulse { get; private set; }
        public float ReleasePulse { get; private set; }

        void Awake()
        {
            var shader = Resources.Load<Shader>("MidnightHUD/MidnightHUDGroundRing");
            if (!shader) throw new System.InvalidOperationException("Missing ground ring shader.");
            quad = new Mesh { name = "FourBeatGroundRing" };
            quad.vertices = new[] { new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f) };
            quad.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            quad.triangles = new[] { 0,1,2,0,2,3 };
            quad.RecalculateBounds();
            var layer = new GameObject("BrassEnergyDial",typeof(MeshFilter),typeof(MeshRenderer));
            layer.transform.SetParent(transform,false);
            layer.GetComponent<MeshFilter>().sharedMesh = quad;
            ring = layer.GetComponent<MeshRenderer>();
            material = new Material(shader) { name = "FourFilaments_GoldLight" };
            ring.sharedMaterial = material;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.lightProbeUsage = LightProbeUsage.Off;
            ring.reflectionProbeUsage = ReflectionProbeUsage.Off;
            properties = new MaterialPropertyBlock();
            Hide();
        }

        public void Render(Vector3 foot, bool heavy, bool powered, float windup, float recovery,
            float beatPhase, int energy, double songTime)
        {
            if (!heavy || recovery > 0) { Hide(); return; }
            LitSegments = powered ? 4 : Mathf.Clamp(energy,0,4);
            if (previous >= 0 && LitSegments > previous && !spending)
            {
                newSegment = LitSegments - 1;
                gainAt = songTime;
            }
            if (powered && !spending)
            {
                releaseAt = songTime;
                gainAt = -100;
            }
            spending = powered;
            previous = LitSegments;
            GainPulse = 1 - Mathf.Clamp01((float)((songTime-gainAt)/.35));
            ReleasePulse = 1 - Mathf.Clamp01((float)((songTime-releaseAt)/.58));
            Progress = heavy ? Mathf.Clamp01(windup) * (1 - Mathf.Clamp01(recovery)) : 0;
            properties.SetVector("_Charge",new Vector4(LitSegments,newSegment,GainPulse,ReleasePulse));
            properties.SetVector("_Rhythm",new Vector4(Mathf.Exp(-Mathf.Clamp01(beatPhase)*8),Progress,powered ? 1 : 0,Mathf.Clamp01(beatPhase)));
            ring.SetPropertyBlock(properties);
            // The character root is the controller's ground anchor, independent of the model's kick arc.
            int count = Physics.RaycastNonAlloc(foot + Vector3.up*.42f,Vector3.down,groundHits,3f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            int best=-1;
            for(int i=0;i<count;i++)
            {
                var h=groundHits[i];
                if(h.normal.y < .55f || h.collider is CharacterController) continue;
                if(best<0 || h.distance<groundHits[best].distance) best=i;
            }
            ring.enabled = best>=0;
            if(!ring.enabled) return;
            var hit=groundHits[best];
            if (!viewCamera) viewCamera = Camera.main;
            var heading=Vector3.ProjectOnPlane(viewCamera?viewCamera.transform.forward:Vector3.forward,hit.normal);
            if(heading.sqrMagnitude<.0001f)heading=Vector3.ProjectOnPlane(Vector3.right,hit.normal);
            transform.SetPositionAndRotation(hit.point+hit.normal*.024f,Quaternion.LookRotation(heading,hit.normal));
            ring.transform.localScale = Vector3.one*(1.55f+.15f*Progress+.12f*ReleasePulse);
        }

        public void Hide()
        {
            if (ring) ring.enabled=false;
            LitSegments=0; Progress=GainPulse=ReleasePulse=0; previous=newSegment=-1;
            gainAt=releaseAt=-100; spending=false;
        }

        void OnDestroy()
        {
            if (quad) Destroy(quad);
            if (material) Destroy(material);
        }
    }
}
