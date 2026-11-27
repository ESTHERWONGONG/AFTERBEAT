using System;
using System.Collections.Generic;
using UnityEngine;
using Enemy = MidnightMusicRoom.FreeRhythmCombatController.FreeEnemy;
namespace MidnightMusicRoom
{
    /// <summary>One entrance-triggered wave. Music owns drop and approach timing; the controller retains combat.</summary>
    public sealed class FreeDollEncounterDirector : IDisposable
    {
        public enum SpawnStage { Waiting, Warning, Falling, Active }
        sealed class Entry
        {
            public bool InWave=true; public Vector3 FixedPoint; public Enemy Enemy; public SpawnStage Stage; public Vector3 Landing; public LineRenderer Marker;
            public bool Stepping; public long LastStepBar; public int HalfCycle, StepCount;
            public double StepStartBeat, LandBeat; public Vector3 StepFrom, StepTo; public float StepPhase;
        }
        readonly FreeRhythmCombatController owner;
        readonly Dictionary<Enemy, Entry> entries = new Dictionary<Enemy, Entry>();
        readonly List<Entry> ordered = new List<Entry>();
        readonly System.Random random;
        readonly GameObject visuals;
        readonly Material markerMaterial;
        readonly LineRenderer entranceMarker;
        double dropStartBeat, landBeat, nowBeat;
        bool mappedWave;
        Bounds approachBounds;
        static readonly Bounds EntranceBounds = new Bounds(new Vector3(0,0,2.1f),new Vector3(4.8f,2,1.4f));
        static readonly Bounds FirstArena = new Bounds(new Vector3(0,0,3),new Vector3(10.8f,8,16.8f));
        public Bounds TriggerBounds { get; private set; }
        public bool Triggered { get; private set; }
        public bool AllLanded { get { foreach (var e in ordered) if (e.InWave && e.Stage != SpawnStage.Active) return false; return Triggered; } }
        public int LandedCount { get { int n = 0; foreach (var e in ordered) if (e.Stage == SpawnStage.Active) n++; return n; } }
        public int StepStarts { get; private set; }
        public float StepDistance = .28f;
        public float StopDistance = 1.15f;
        public float DropHeight = 6f;
        public event Action TriggeredEvent;
        public event Action<Enemy> Landed;

        public FreeDollEncounterDirector(FreeRhythmCombatController controller, int seed = 0)
        {
            owner = controller; random = seed == 0 ? new System.Random() : new System.Random(seed);
            TriggerBounds = EntranceBounds;
            visuals = new GameObject("EntranceWave_Markers");
            markerMaterial=new Material(Resources.Load<Shader>("MidnightHUD/WorldBeatNotes")){name="EntranceAndDrop_BrassInlay"};
            markerMaterial.SetTexture("_MainTex",Texture2D.whiteTexture);
            markerMaterial.SetColor("_Tint",Color.white);
            entranceMarker = Ring("EntranceCue", .9f); entranceMarker.transform.position = new Vector3(0, .025f, 1.65f);
            foreach (var enemy in owner.Enemies)
            {
                var e = new Entry { Enemy = enemy, Marker = Ring("DropCue_" + enemy.Root.name, .52f) };
                ordered.Add(e); entries.Add(enemy, e);
            }
            Reset();
        }
        LineRenderer Ring(string name, float radius)
        {
            var go = new GameObject(name); go.transform.SetParent(visuals.transform, false);
            var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = markerMaterial; line.useWorldSpace = false;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
            line.loop = true; line.positionCount = 48; line.startWidth = line.endWidth = .035f;
            for (int i = 0; i < 48; i++) { float a = i * Mathf.PI * 2 / 48; line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius)); }
            go.AddComponent<StageSpotMark>().Initialize(line,radius,name=="EntranceCue",markerMaterial);
            return line;
        }
        public void Reset()
        {
            mappedWave=false;TriggerBounds=EntranceBounds;approachBounds=FirstArena;
            entranceMarker.transform.position=new Vector3(0,.025f,1.65f);
            Triggered = false; StepStarts = 0; nowBeat = dropStartBeat = landBeat = 0;
            entranceMarker.gameObject.SetActive(true);
            foreach (var e in ordered)
            {
                e.InWave=true; e.Enemy.GuardIdle?.StopAndRestore(); e.Enemy.Body.enabled = false;
                e.Enemy.Root.gameObject.SetActive(false); e.Enemy.Warning.enabled = false;
                e.Stage = SpawnStage.Waiting; e.Stepping = false; e.StepCount = e.HalfCycle = 0; e.StepPhase = 1;
                e.LastStepBar = long.MinValue; e.Marker.gameObject.SetActive(false); e.Marker.transform.localScale = Vector3.one;
            }
        }
        public void SetMappedWave(Bounds entrance, Bounds arena, IList<Vector3?> landings)
        {
            Reset();
            mappedWave=true; TriggerBounds=entrance;approachBounds=arena;
            entranceMarker.transform.position=entrance.center+Vector3.up*.025f;
            for(int i=0;i<ordered.Count;i++)
            {
                var e=ordered[i]; e.InWave=i<landings.Count && landings[i].HasValue;
                if (e.InWave) e.FixedPoint=landings[i].Value;
            }
        }

        public SpawnStage StageOf(Enemy enemy) => entries.TryGetValue(enemy, out var e) ? e.Stage : SpawnStage.Active;
        public bool IsCombatActive(Enemy enemy) => !entries.TryGetValue(enemy, out var e) || e.Stage == SpawnStage.Active;
        public bool IsVisible(Enemy enemy) => !entries.TryGetValue(enemy, out var e) || e.Stage == SpawnStage.Falling || e.Stage == SpawnStage.Active;
        public float VisualBaseOffset(Enemy enemy)
        {
            if (!entries.TryGetValue(enemy, out var e) || e.Stage != SpawnStage.Active) return 0;
            float restSole = enemy.GuardIdle != null ? enemy.GuardIdle.RestFloorLocalY : -.005f;
            return Mathf.Clamp(e.Landing.y - enemy.Root.position.y - restSole, -.08f, .04f);
        }
        public Vector3 LandingPoint(Enemy enemy) => entries.TryGetValue(enemy, out var e) ? e.Landing : enemy.Spawn;
        public int StepCount(Enemy enemy) => entries.TryGetValue(enemy, out var e) ? e.StepCount : 0;
        public void Tick(double beatPosition, float localTime)
        {
            nowBeat = beatPosition;
            if (owner.Paused || owner.Rules == null || owner.Rules.Dead || owner.Rules.Won) return;
            if (!Triggered)
            {
                entranceMarker.widthMultiplier = 1 + .15f * Mathf.Cos((float)beatPosition * Mathf.PI * 2);
                Vector3 p = owner.PlayerPosition; if(Mathf.Abs(p.y-TriggerBounds.center.y)>1.1f)return; p.y = TriggerBounds.center.y;
                if (owner.HasStarted && owner.Clock.CurrentBeat >= 4 && TriggerBounds.Contains(p)) Begin(beatPosition);
                return;
            }
            foreach (var e in ordered)
            {
                if (!e.InWave) continue;
                if (!e.Enemy.IsAlive) { e.Stepping = false; e.Marker.gameObject.SetActive(false); continue; }
                if (e.Stage == SpawnStage.Warning && beatPosition >= dropStartBeat)
                {
                    e.Stage = SpawnStage.Falling; e.Enemy.Root.position = e.Landing + Vector3.up * (DropHeight + e.Enemy.Body.skinWidth);
                    e.Enemy.Root.gameObject.SetActive(true); e.Enemy.Body.enabled = false;
                    e.Enemy.Visual.localPosition = Vector3.zero; e.Enemy.Visual.localRotation = Quaternion.identity; e.Enemy.Visual.localScale = Vector3.one;
                }
                if (e.Stage == SpawnStage.Falling)
                {
                    float t = Mathf.Clamp01((float)((beatPosition - dropStartBeat) / (landBeat - dropStartBeat)));
                    e.Enemy.Root.position = e.Landing + Vector3.up * (e.Enemy.Body.skinWidth + DropHeight * (1 - t * t));
                    e.Marker.widthMultiplier = 1 + .5f * t;
                    if (beatPosition >= landBeat) Activate(e, beatPosition, localTime);
                }
                else if (e.Stage == SpawnStage.Active)
                {
                    float sinceLand = (float)(beatPosition - e.LandBeat);
                    if (sinceLand >= .45f) e.Marker.gameObject.SetActive(false);
                    else e.Marker.transform.localScale = Vector3.one * (1 + Mathf.Clamp01(sinceLand / .45f) * 1.3f);
                    if (e.Enemy.Telegraphing || localTime < e.Enemy.StaggerUntil || localTime < e.Enemy.KnockbackUntil || localTime - e.Enemy.HurtAt < .22f || localTime - e.Enemy.SwingAt < .24f)
                    { e.Stepping = false; e.LastStepBar = (long)Math.Floor(beatPosition / 4); }
                }
            }
        }
        public bool TryStartMappedWave(double beatPosition)
        {
            if (!mappedWave || Triggered || owner.Paused || !owner.HasStarted || !owner.OnboardingAbilitiesUnlocked || owner.Rules.Dead || owner.Rules.Won) return false;
            if (Mathf.Abs(owner.PlayerPosition.y-TriggerBounds.center.y)>1.1f) return false;
            Begin(beatPosition); return true;
        }

        void Begin(double beatPosition)
        {
            var chosen = new List<Vector3>();
            foreach (var e in ordered)
            {
                if (!e.InWave) continue;
                Vector3 p;
                if (mappedWave) p=e.FixedPoint;
                else if (!FindLanding(chosen, out p)) return;
                e.Landing = p; chosen.Add(p);
            }
            Triggered = true; dropStartBeat = Math.Floor(beatPosition) + 1; landBeat = dropStartBeat + 1;
            entranceMarker.gameObject.SetActive(false);
            foreach (var e in ordered)
            {
                if (!e.InWave) continue;
                e.Stage = SpawnStage.Warning;
                Vector3 facePlayer = owner.PlayerPosition - e.Landing; facePlayer.y = 0;
                if (facePlayer.sqrMagnitude > .001f) e.Enemy.Root.rotation = Quaternion.LookRotation(facePlayer);
                e.Marker.transform.position = e.Landing + Vector3.up * .025f;
                e.Marker.gameObject.SetActive(true); e.Enemy.Body.enabled = false;
            }
            TriggeredEvent?.Invoke();
        }
        bool FindLanding(List<Vector3> reserved, out Vector3 point)
        {
            for (int attempt = 0; attempt < 80; attempt++)
            {
                Vector3 p = new Vector3((float)(random.NextDouble() * 6.6 - 3.3), 0, (float)(3.5 + random.NextDouble() * 5));
                if (ValidateLanding(p, reserved, out point)) return true;
            }
            foreach (var p in new[] { new Vector3(-2.2f,0,4.5f), new Vector3(2.2f,0,4.5f), new Vector3(0,0,6.7f), new Vector3(-1.8f,0,8), new Vector3(1.8f,0,8) })
                if (ValidateLanding(p, reserved, out point)) return true;
            point = Vector3.zero; return false;
        }
        bool ValidateLanding(Vector3 candidate, List<Vector3> reserved, out Vector3 point)
        {
            point = candidate;
            if (Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(owner.PlayerPosition.x, owner.PlayerPosition.z)) < 1.8f) return false;
            foreach (var p in reserved) if (Vector3.Distance(candidate, p) < 1.15f) return false;
            if (!Physics.Raycast(candidate + Vector3.up * 12, Vector3.down, out RaycastHit hit, 24, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < .9f || Mathf.Abs(hit.point.y) > .1f) return false;
            point.y = hit.point.y;
            return !Physics.CheckCapsule(point + Vector3.up * .30f, point + Vector3.up * .86f, .27f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
        void Activate(Entry e, double beatPosition, float localTime)
        {
            // The visible fall always finishes at its announced point. If the player entered
            // that point, use a short damage-free ground slide rather than teleporting the drop.
            Vector3 away = e.Landing - owner.PlayerPosition; away.y = 0;
            float separation = away.magnitude;
            e.Enemy.Root.position = e.Landing + Vector3.up * e.Enemy.Body.skinWidth;
            e.Enemy.Body.enabled = true; e.Enemy.Body.Move(Vector3.down * .001f);
            if (separation < .85f && Mathf.Abs(e.Landing.y-owner.PlayerPosition.y)<=1.1f)
            {
                if (away.sqrMagnitude < .0001f) away = Vector3.forward;
                float slide = Mathf.Clamp(.9f - separation, .1f, .8f);
                e.Enemy.BeginPush(away, slide, .2f, localTime, false);
                e.Enemy.StaggerUntil = localTime + .25f;
            }
            e.Stage = SpawnStage.Active; e.LandBeat = beatPosition; e.LastStepBar = (long)Math.Floor(beatPosition / 4);
            e.Enemy.NextAttackBeat = Math.Max(e.Enemy.NextAttackBeat, (int)Math.Floor(beatPosition) + 2);
            e.Enemy.Warning.enabled = false; e.Marker.transform.position = e.Landing + Vector3.up * .025f;
            Landed?.Invoke(e.Enemy);
        }
        public void TickApproach(Enemy enemy, double beatPosition, float localTime, float deltaTime)
        {
            if (!entries.TryGetValue(enemy, out var e) || e.Stage != SpawnStage.Active || !enemy.IsAlive || !enemy.Body.enabled) return;
            if (enemy.Telegraphing || localTime < enemy.StaggerUntil || localTime < enemy.KnockbackUntil || localTime - enemy.HurtAt < .22f || localTime - enemy.SwingAt < .24f) { e.Stepping = false; e.LastStepBar = (long)Math.Floor(beatPosition / 4); return; }
            if (!owner.HasCombatLineTo(enemy)) { e.Stepping = false; e.LastStepBar = (long)Math.Floor(beatPosition / 4); return; }
            Vector3 offset = owner.PlayerPosition - enemy.Root.position; offset.y = 0;
            if (offset.sqrMagnitude > .001f) enemy.Root.rotation = Quaternion.Slerp(enemy.Root.rotation, Quaternion.LookRotation(offset), 1 - Mathf.Exp(-deltaTime * 12));
            long bar = (long)Math.Floor(beatPosition / 4);
            if (!e.Stepping && bar > e.LastStepBar)
            {
                e.LastStepBar = bar;
                if (offset.magnitude > StopDistance && beatPosition - bar * 4 < .2)
                {
                    e.Stepping = true; e.StepStartBeat = bar * 4; e.StepFrom = enemy.Root.position;
                    float distance = Mathf.Min(StepDistance, Mathf.Max(0, offset.magnitude - StopDistance));
                    e.StepTo = ChooseStepTarget(e, offset.normalized, distance);
                    if (Vector3.ProjectOnPlane(e.StepTo - e.StepFrom, Vector3.up).sqrMagnitude < .0001f) { e.Stepping = false; return; }
                    e.HalfCycle = e.StepCount % 2; e.StepCount++; StepStarts++;
                }
            }
            if (e.Stepping)
            {
                e.StepPhase = Mathf.Clamp01((float)(beatPosition - e.StepStartBeat));
                Vector3 desired = Vector3.Lerp(e.StepFrom, e.StepTo, Mathf.SmoothStep(0, 1, e.StepPhase)); desired.y = enemy.Root.position.y;
                enemy.Body.Move(desired - enemy.Root.position + Vector3.down * (2 * deltaTime));
                if (e.StepPhase >= 1) e.Stepping = false;
            }
            else enemy.Body.Move(Vector3.down * (2 * deltaTime));
        }
        Vector3 ChooseStepTarget(Entry e, Vector3 direction, float distance)
        {
            Vector3 start = e.Enemy.Root.position;
            foreach (float degrees in new[] { 0f, 25f, -25f, 50f, -50f, 75f, -75f })
            {
                Vector3 d = Quaternion.AngleAxis(degrees, Vector3.up) * direction;
                Vector3 target = start + d * distance;
                if (target.x < approachBounds.min.x || target.x > approachBounds.max.x || target.z < approachBounds.min.z || target.z > approachBounds.max.z) continue;
                bool blocked = false;
                foreach (var other in ordered) if (other != e && other.Stage == SpawnStage.Active && other.Enemy.IsAlive &&
                    Vector2.Distance(new Vector2(target.x,target.z),new Vector2(other.Enemy.Root.position.x,other.Enemy.Root.position.z)) < .62f) { blocked = true; break; }
                if (blocked) continue;
                if (Physics.CapsuleCast(start + Vector3.up * .30f, start + Vector3.up * .86f, .27f,
                    d, distance + .02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                return target;
            }
            return start;
        }
        public bool TryGetStepVisual(Enemy enemy, out float phase, out int halfCycle)
        {
            if (entries.TryGetValue(enemy, out var e)) { phase = e.StepPhase; halfCycle = e.HalfCycle; return e.Stage == SpawnStage.Active && e.Stepping; }
            phase = 1; halfCycle = 0; return false;
        }
        public void Dispose()
        {
            foreach (var e in ordered) { if (e.Enemy.Root != null) { e.Enemy.Root.gameObject.SetActive(true); if (e.Enemy.Body != null) e.Enemy.Body.enabled = e.Enemy.IsAlive; } }
            if (visuals != null) UnityEngine.Object.Destroy(visuals);
            if (markerMaterial != null) UnityEngine.Object.Destroy(markerMaterial);
        }
    }
}
