using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    /// <summary>An independent free-movement rhythm combat test. The grid prototypes remain separate.</summary>
    public sealed class FreeRhythmCombatController : MonoBehaviour
    {
        public TMP_FontAsset font;
        public MusicTrack musicTrack;
        public CameraProfile cameraProfile;
        public bool autoStartOnLoad = true;
        public bool useClockyardEnvironment;
        public bool ReadHardwareInput = true;
        public string stageTitle = "午夜音乐室 · 自由节奏战斗";
        [Min(.1f)] public float moveSpeed = 2.8f;
        [Min(.5f)] public float attackRange = 1.7f;
        [Range(30, 180)] public float attackConeDegrees = 150;
        [Min(.1f)] public float dodgeDistance = 1.45f;

        public FreeCombatRules Rules { get; private set; }
        public BeatClock Clock { get; private set; }
        public RearFollowCameraRig CameraRig { get; private set; }
        public Camera ActiveCamera => CameraRig != null ? CameraRig.OutputCamera : null;
        public Transform PlayerRoot { get; private set; }
        public Transform GroundAnchor { get; private set; }
        public Vector3 PlayerPosition => PlayerRoot != null ? PlayerRoot.position : Vector3.zero;
        public Vector3 PlayerFacing => facing;
        public IReadOnlyList<FreeEnemy> Enemies => enemies;
        public bool Paused { get; private set; }
        public bool HasStarted { get; private set; }
        public bool IsDodging => HasStarted && !Paused && localTime < dodgeUntil;
        public bool ExitReady => AliveEnemies == 0;
        public int AliveEnemies { get { int n = 0; foreach (var e in enemies) if (e.Health > 0) n++; return n; } }
        public int TotalEnemies => enemies.Count;
        public string SceneTitle => stageTitle;
        public string Feedback { get; private set; } = "自由走动 · 按音乐挥槌";
        public int AttackCount { get; private set; }
        public int FinisherCount { get; private set; }
        public int DodgeCount { get; private set; }
        public int SuccessfulDodges { get; private set; }
        public int HurtCount { get; private set; }
        public int MissedAttacks { get; private set; }
        public event Action<string> GameplayEvent;

        public sealed class FreeEnemy
        {
            public Transform Root { get; internal set; }
            public int Health { get; internal set; } = 6;
            public int MaxHealth => 6;
            public bool IsAlive => Health > 0;
            public bool Telegraphing { get; internal set; }
            public int ResolveBeat { get; internal set; } = -1;
            internal CharacterController Body;
            internal Transform Visual, Arm;
            internal Quaternion ArmRest;
            internal Renderer[] Renderers, Pips;
            internal Color[] Colors;
            internal LineRenderer Warning;
            internal Vector3 Spawn;
            internal float HurtAt = -100, DefeatedAt = -100, SwingAt = -100;
            internal int NextAttackBeat;
        }

        readonly List<FreeEnemy> enemies = new List<FreeEnemy>();
        readonly List<Material> materials = new List<Material>();
        MaterialPropertyBlock flash;
        readonly FreeCombatHudSnapshot snapshot = new FreeCombatHudSnapshot();
        readonly Vector3 spawn = new Vector3(0, 0, -1);
        readonly Vector3 exit = new Vector3(0, 0, 10.55f);
        CharacterController body;
        Transform girlVisual, hammer;
        Xiami04PoseDriver pose;
        FloorPulse floorPulse;
        RhythmAudio audioSystem;
        FreeCombatHud hud;
        Renderer exitPanel;
        Renderer[] girlRenderers;
        Color[] girlColors;
        LineRenderer hitRing;
        Material hpFull, hpEmpty, warningMaterial, ringMaterial;
        AudioSource accentSource;
        AudioClip finisherSound;
        Vector2 requestedMove;
        bool externalMove;
        Vector3 facing = Vector3.forward, dodgeDirection;
        float localTime, dodgeUntil = -100, invulnerableUntil = -100, nextDodgeAt;
        float attackAt = -100, hurtAt = -100, ringUntil = -100, finisherUntil = -100;
        float attackRecoveryUntil = -100, walkProgress;

        void Awake()
        {
            Application.runInBackground = true;
            flash = new MaterialPropertyBlock();
            if (musicTrack == null) musicTrack = ScriptableObject.CreateInstance<MusicTrack>();
            if (!musicTrack.Validate(out string error)) throw new InvalidOperationException(error);
            Rules = new FreeCombatRules(musicTrack.timingWindowSeconds, Math.Min(.06, musicTrack.timingWindowSeconds));
            BuildEnvironment();
            PlayerRoot = new GameObject("FreeGirl_PhysicsRoot").transform;
            PlayerRoot.gameObject.layer = 2;
            PlayerRoot.position = spawn;
            body = AddBody(PlayerRoot.gameObject, .22f, 1.2f);
            girlVisual = ActorFactory.CreateGirl(PlayerRoot);
            foreach(var t in girlVisual.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            pose = girlVisual.GetComponent<Xiami04PoseDriver>();
            hammer = FindChild(girlVisual, "HammerPivot");
            girlRenderers = girlVisual.GetComponentsInChildren<Renderer>(true);
            girlColors = new Color[girlRenderers.Length];
            for (int i = 0; i < girlColors.Length; i++) girlColors[i] = girlRenderers[i].sharedMaterial.GetColor("_BaseColor");
            GroundAnchor = new GameObject("FreePlayerGroundAnchor_NoJump_NoYaw").transform;
            GroundAnchor.position = spawn;
            CameraRig = new GameObject("FreeCombat_RearCamera").AddComponent<RearFollowCameraRig>();
            CameraRig.collisionLayers = Physics.DefaultRaycastLayers;
            if (cameraProfile != null)
            {
                CameraRig.distance = cameraProfile.rearDistance; CameraRig.height = cameraProfile.rearHeight;
                CameraRig.lookAhead = cameraProfile.rearLookAhead; CameraRig.lookHeight = cameraProfile.rearLookHeight;
                CameraRig.fieldOfView = cameraProfile.rearFieldOfView;
                CameraRig.positionSmoothTime = cameraProfile.rearPositionSmoothTime;
                CameraRig.lateralSmoothTime = cameraProfile.rearLateralSmoothTime;
                CameraRig.motionPredictionTime = cameraProfile.rearMotionPredictionTime;
                CameraRig.collisionRecoveryTime = cameraProfile.rearCollisionRecoveryTime;
            }
            CameraRig.Initialize(GroundAnchor); CameraRig.ignoredRoot = PlayerRoot;
            var occlusion = CameraRig.gameObject.AddComponent<CameraWallOcclusion>();
            occlusion.camera = CameraRig.OutputCamera; occlusion.target = PlayerRoot;
            occlusion.includeFurniture = true; occlusion.neighboringWallSpan = 0;
            CreateEnemy(new Vector3(-1.65f, 0, 3.1f), 0);
            CreateEnemy(new Vector3(1.9f, 0, 5.4f), 1);
            CreateEnemy(new Vector3(0, 0, 8.0f), 2);
            audioSystem = gameObject.AddComponent<RhythmAudio>(); audioSystem.Initialize(); audioSystem.PrepareTrack(musicTrack);
            accentSource = gameObject.AddComponent<AudioSource>(); accentSource.playOnAwake = false;
            finisherSound = MakeAccent();
            Clock = new BeatClock(); Clock.Beat += OnBeat;
            if (useClockyardEnvironment) UnityEngine.Object.FindAnyObjectByType<ClockyardBeatRig>().Bind(Clock,ActiveCamera);
            hud = FreeCombatHud.Create(font);
            hud.StartRequested = StartRun; hud.RestartRequested = RestartRun; hud.PauseRequested = TogglePause;
            if (autoStartOnLoad) StartRun();
            RenderHud();
        }

        public void StartRun() { if (!HasStarted) RestartRun(); }

        public void RestartRun()
        {
            if (Paused) { Paused = false; CameraRig.SetPaused(false); }
            Rules.Reset(); HasStarted = true; localTime = 0;
            attackAt = hurtAt = dodgeUntil = invulnerableUntil = ringUntil = finisherUntil = attackRecoveryUntil = -100;
            nextDodgeAt = walkProgress = 0; requestedMove = Vector2.zero; externalMove = false; facing = Vector3.forward;
            AttackCount = FinisherCount = DodgeCount = SuccessfulDodges = HurtCount = MissedAttacks = 0;
            Teleport(body, spawn); PlayerRoot.rotation = Quaternion.identity;
            girlVisual.localPosition = Vector3.zero; girlVisual.localRotation = Quaternion.identity; girlVisual.localScale = Vector3.one;
            if (pose != null) pose.RestoreBindPose();
            foreach (var enemy in enemies)
            {
                enemy.Health = enemy.MaxHealth; enemy.Telegraphing = false; enemy.ResolveBeat = -1;
                enemy.NextAttackBeat = 6 + enemies.IndexOf(enemy);
                enemy.HurtAt = enemy.DefeatedAt = enemy.SwingAt = -100;
                enemy.Body.enabled = true; Teleport(enemy.Body, enemy.Spawn);
                enemy.Root.rotation = Quaternion.identity; enemy.Visual.localScale = Vector3.one;
                enemy.Visual.localPosition = Vector3.zero; enemy.Arm.localRotation = enemy.ArmRest;
                enemy.Warning.enabled = false; SetEnemyHealth(enemy);
            }
            GroundAnchor.position = spawn; CameraRig.ResetView(new Cell(0, 1));
            floorPulse.ResetPattern(); hitRing.enabled = false;
            double origin = AudioSettings.dspTime + .15;
            Clock.Start(musicTrack, origin); audioSystem.StartTrack(musicTrack, origin);
            Feedback = "四拍预备 · WASD自由走，左键踩拍挥槌";
            Physics.SyncTransforms(); GameplayEvent?.Invoke("Restart"); RenderHud();
        }

        public void TogglePause()
        {
            if (!HasStarted || Rules.Dead || Rules.Won) return;
            Paused = !Paused; Clock.SetPaused(Paused); audioSystem.Pause(Paused); CameraRig.SetPaused(Paused);
            requestedMove = Vector2.zero; RenderHud();
        }

        // Test drivers and future input adapters use these same public paths as hardware input.
        public void SetMoveInput(Vector2 direction) { requestedMove = Vector2.ClampMagnitude(direction, 1); externalMove = true; }
        public void ClearMoveInput() { requestedMove = Vector2.zero; externalMove = false; }

        public bool SubmitAttack()
        {
            if (!CanAct() || IsDodging || localTime < attackRecoveryUntil) return false;
            int beat = Clock.NearestBeat(out double error);
            FreeEnemy target = FindAttackTarget();
            var outcome = Rules.Attack(beat - 4, error, target != null);
            if (!outcome.Accepted) return false;
            AttackCount++; attackAt = localTime; attackRecoveryUntil = localTime + .22f;
            if (target != null)
            {
                Face((target.Root.position - PlayerRoot.position).normalized, true);
                // The procedural placeholder begins at its contact pose. Damage, contact flash,
                // and sound happen here together; a later imported clip can supply anticipation.
                UpdateGirlPose(false);
                target.Health = Mathf.Max(0, target.Health - outcome.Damage); target.HurtAt = localTime;
                target.Telegraphing = false; target.ResolveBeat = -1; target.Warning.enabled = false;
                target.NextAttackBeat = Mathf.Max(target.NextAttackBeat, Clock.CurrentBeat + 2);
                audioSystem.Hit(); ShowHitRing(target.Root.position + Vector3.up * .6f, outcome.Finisher);
                Feedback = outcome.Finisher ? "三拍收尾！" : outcome.Perfect ? "精准合拍 · " + outcome.ComboStep + "/3" : outcome.OnBeat ? "合拍命中 · " + outcome.ComboStep + "/3" : "普通命中 · 靠近拍点更有力";
                GameplayEvent?.Invoke(outcome.OnBeat ? "OnBeatHit" : "OffBeatHit");
                if (outcome.Finisher) { FinisherCount++; finisherUntil = localTime + .45f; accentSource.PlayOneShot(finisherSound, .38f); GameplayEvent?.Invoke("Finisher"); }
                SetEnemyHealth(target);
                if (target.Health == 0)
                {
                    target.DefeatedAt = localTime; target.Body.enabled = false;
                    Feedback = ExitReady ? "布偶清除 · 前往暖光出口" : "布偶倒下 · 继续踩拍";
                    GameplayEvent?.Invoke("EnemyDefeated");
                }
            }
            else { MissedAttacks++; Feedback = "挥空 · 朝向并靠近布偶"; GameplayEvent?.Invoke("Miss"); }
            return true;
        }

        public bool SubmitDodge(Vector2 direction)
        {
            if (!CanAct() || localTime < nextDodgeAt || IsDodging) return false;
            Vector3 world = new Vector3(direction.x, 0, direction.y);
            dodgeDirection = world.sqrMagnitude > .01f ? world.normalized : facing;
            dodgeUntil = localTime + .24f; invulnerableUntil = localTime + .38f; nextDodgeAt = localTime + .65f;
            DodgeCount++; Face(dodgeDirection, true); audioSystem.Jump(); Feedback = "闪避 · 音乐继续";
            GameplayEvent?.Invoke("Dodge"); return true;
        }

        public bool SubmitDodge() { return SubmitDodge(externalMove ? requestedMove : Vector2.zero); }

        bool CanAct() { return HasStarted && !Paused && !Rules.Won && !Rules.Dead && Clock.CurrentBeat >= 4; }

        void Update()
        {
            if (!Paused) { localTime += Mathf.Min(Time.unscaledDeltaTime, .1f); if (HasStarted) Clock.Tick(); }
            var keyboard = ReadHardwareInput && CanReadHardware() ? Keyboard.current : null;
            if (keyboard != null)
            {
                if (keyboard.rKey.wasPressedThisFrame) RestartRun();
                else if (keyboard.escapeKey.wasPressedThisFrame) TogglePause();
                else if (!HasStarted && keyboard.enterKey.wasPressedThisFrame) StartRun();
            }
            if (!Paused)
            {
                Vector2 move = externalMove ? requestedMove : Vector2.zero;
                if (keyboard != null && !externalMove)
                    move = Vector2.ClampMagnitude(new Vector2((keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0),
                        (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0)), 1);
                if (CanAct())
                {
                    if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) SubmitDodge(move);
                    var mouse = ReadHardwareInput && CanReadHardware() ? Mouse.current : null;
                    if (mouse != null && mouse.leftButton.wasPressedThisFrame && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())) SubmitAttack();
                    MoveGirl(move); TickEnemies();
                    if (ExitReady && Vector3.Distance(PlayerRoot.position, exit) < .95f)
                    { Rules.MarkWon(); Feedback = "演奏完成 · 你找到出口了"; audioSystem.Win(); GameplayEvent?.Invoke("Won"); }
                }
                UpdateGirlPose(CanAct() && move.sqrMagnitude > .01f);
                TickEnemyVisuals(); UpdateExit();
                if (hitRing != null) hitRing.enabled = localTime < ringUntil;
            }
            if (PlayerRoot != null) GroundAnchor.position = new Vector3(PlayerRoot.position.x, 0, PlayerRoot.position.z);
            RenderHud();
        }

        void MoveGirl(Vector2 move)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            Vector3 velocity;
            if (IsDodging) velocity = dodgeDirection * (dodgeDistance / .24f);
            else
            {
                velocity = new Vector3(move.x, 0, move.y) * moveSpeed * (localTime < attackRecoveryUntil ? .3f : 1);
                if (move.sqrMagnitude > .01f && localTime >= attackRecoveryUntil) Face(velocity, false);
            }
            body.Move((velocity + Vector3.down * 2) * dt);
            if (velocity.sqrMagnitude > .01f) walkProgress = Mathf.Repeat(walkProgress + dt * 2.6f, 1);
        }

        void Face(Vector3 direction, bool immediate)
        {
            direction.y = 0; if (direction.sqrMagnitude < .001f) return;
            facing = direction.normalized;
            Quaternion q = Quaternion.LookRotation(facing);
            PlayerRoot.rotation = immediate ? q : Quaternion.Slerp(PlayerRoot.rotation, q, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 18));
        }

        FreeEnemy FindAttackTarget()
        {
            FreeEnemy best = null; float closest = attackRange;
            float minimumDot = Mathf.Cos(attackConeDegrees * .5f * Mathf.Deg2Rad);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsAlive) continue;
                Vector3 offset = enemy.Root.position - PlayerRoot.position; offset.y = 0;
                float range = offset.magnitude;
                if (range <= closest && range > .001f && Vector3.Dot(facing, offset / range) >= minimumDot &&
                    !Physics.Linecast(PlayerRoot.position + Vector3.up * .6f, enemy.Root.position + Vector3.up * .6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                { best = enemy; closest = range; }
            }
            return best;
        }

        void TickEnemies()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsAlive) continue;
                Vector3 offset = PlayerRoot.position - enemy.Root.position; offset.y = 0;
                if (offset.sqrMagnitude > .001f) enemy.Root.rotation = Quaternion.LookRotation(offset);
                if (!enemy.Telegraphing && offset.magnitude > 1.15f && offset.magnitude < 8.5f && localTime - enemy.HurtAt > .18f)
                    enemy.Body.Move((offset.normalized * .95f + Vector3.down * 2) * dt);
            }
        }

        void OnBeat(int beat)
        {
            floorPulse.SetBeat(beat, beat % 4 == 0 ? 1 : .65f, beat % 4 == 0);
            if (beat < 4 || Rules.Dead || Rules.Won) return;
            ResolveEnemyStrikes(beat);
            if(Rules.Dead)return;
            foreach (var enemy in enemies)
                if (enemy.IsAlive && !enemy.Telegraphing && beat >= enemy.NextAttackBeat && Vector3.Distance(enemy.Root.position, PlayerRoot.position) <= 1.75f)
                {
                    enemy.Telegraphing = true; enemy.ResolveBeat = beat + 1; enemy.NextAttackBeat = beat + 4;
                    enemy.Warning.enabled = true; audioSystem.KnockAt(enemy.Root.position); GameplayEvent?.Invoke("EnemyTelegraph");
                }
        }

        void ResolveEnemyStrikes(int beat)
        {
            if (beat < 4 || Rules.Dead || Rules.Won) return;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsAlive || !enemy.Telegraphing || beat < enemy.ResolveBeat) continue;
                enemy.Telegraphing = false; enemy.ResolveBeat = -1; enemy.Warning.enabled = false; enemy.SwingAt = localTime;
                if (Vector3.Distance(enemy.Root.position, PlayerRoot.position) <= 1.85f)
                {
                    if (localTime < invulnerableUntil)
                    { SuccessfulDodges++; Feedback = "闪避成功 · 再接下一拍"; GameplayEvent?.Invoke("DodgeSucceeded"); }
                    else
                    {
                        Rules.Hurt(1); HurtCount++; hurtAt = localTime; Feedback = "受伤 · 看布偶抬手和地面红圈";
                        GameplayEvent?.Invoke("Hurt");
                        if (Rules.Dead) { Feedback = "演奏中断 · R重新开始"; audioSystem.Lose(); GameplayEvent?.Invoke("Lost"); return; }
                    }
                }
                else GameplayEvent?.Invoke("EnemyAttackMissed");
            }
        }

        void UpdateGirlPose(bool moving)
        {
            float age = localTime - attackAt;
            // Contact is at .23s in the procedural source pose; use that point immediately.
            if (pose != null) pose.EvaluatePose(walkProgress, moving && !IsDodging, age >= 0 && age < .23f ? age + .23f : -100, localTime - hurtAt);
            if (hammer != null) hammer.localRotation = Quaternion.Euler(age >= 0 && age < .23f ? -Mathf.Cos(age / .23f * Mathf.PI * .5f) * 105 : 0, 0, 0);
            girlVisual.localPosition = new Vector3(0, moving && !IsDodging ? Mathf.Abs(Mathf.Sin(walkProgress * Mathf.PI)) * .025f : 0, 0);
            girlVisual.localRotation = Quaternion.Euler(IsDodging ? 13 : 0, 0, Rules.Dead ? 72 : 0);
            bool hurt = localTime - hurtAt < .35f;
            for (int i = 0; i < girlRenderers.Length; i++)
            {
                flash.Clear(); if (hurt) flash.SetColor("_BaseColor", Color.Lerp(girlColors[i], Palette.Warning, .6f * Mathf.Abs(Mathf.Sin((localTime - hurtAt) * 30))));
                girlRenderers[i].SetPropertyBlock(flash);
            }
        }

        void TickEnemyVisuals()
        {
            foreach (var enemy in enemies)
            {
                if (enemy.DefeatedAt > -50)
                { enemy.Visual.localScale = Vector3.one * (1 - Mathf.Clamp01((localTime - enemy.DefeatedAt) / .3f)); continue; }
                float hurt = Mathf.Clamp01(1 - (localTime - enemy.HurtAt) / .18f);
                enemy.Visual.localScale = new Vector3(1 + hurt * .16f, 1 - hurt * .12f, 1 + hurt * .12f);
                enemy.Visual.localPosition = new Vector3(0, 0, -hurt * .07f);
                float swing = Mathf.Sin(Mathf.Clamp01((localTime - enemy.SwingAt) / .24f) * Mathf.PI);
                enemy.Arm.localRotation = enemy.ArmRest * Quaternion.Euler(enemy.Telegraphing ? -75 : swing * 95, 0, 0);
                for (int i = 0; i < enemy.Renderers.Length; i++)
                {
                    flash.Clear();
                    if (hurt > 0) flash.SetColor("_BaseColor", Color.Lerp(enemy.Colors[i], Palette.Text, hurt * .8f));
                    else if (enemy.Telegraphing) flash.SetColor("_BaseColor", Color.Lerp(enemy.Colors[i], Palette.Warning, .25f + .12f * Mathf.Sin(localTime * 18)));
                    enemy.Renderers[i].SetPropertyBlock(flash);
                }
            }
        }

        void RenderHud()
        {
            if (hud == null || Rules == null || Clock == null) return;
            snapshot.Mode = !HasStarted ? "Ready" : Paused ? "Paused" : Rules.Won ? "Won" : Rules.Dead ? "Lost" : Clock.CurrentBeat < 4 ? "CountIn" : "Running";
            snapshot.Feedback = Feedback;
            snapshot.Goal = ExitReady ? "布偶已清除 · 前往前方暖光出口" : "击败布偶 " + (TotalEnemies - AliveEnemies) + "/" + TotalEnemies + " · 连续合拍三击收尾";
            snapshot.BeatIndex = Clock.CurrentBeat; snapshot.BeatPhase = Clock.Phase;
            snapshot.Health = Rules.Health; snapshot.MaxHealth = Rules.MaxHealth;
            snapshot.DefeatedCount = TotalEnemies - AliveEnemies; snapshot.EnemyCount = TotalEnemies;
            snapshot.ComboStep = Rules.ComboStep; snapshot.BestChain = Rules.BestChain;
            snapshot.Bpm = musicTrack.bpm; snapshot.ElapsedSeconds = (float)Math.Max(0, Clock.AudioElapsed - musicTrack.BeatTime(4));
            snapshot.Finisher = localTime < finisherUntil; hud.Render(snapshot);
        }

        void CreateEnemy(Vector3 position, int index)
        {
            var root = new GameObject("FreeDoll_" + index).transform; root.position = position;
            root.gameObject.layer = 2;
            var e = new FreeEnemy { Root = root, Spawn = position, Body = AddBody(root.gameObject, .26f, 1.1f), NextAttackBeat = 6 + index };
            e.Visual = ActorFactory.CreateDoll(root, false); e.Arm = FindChild(e.Visual, "RightArm"); e.ArmRest = e.Arm.localRotation;
            foreach(var t in e.Visual.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            e.Renderers = e.Visual.GetComponentsInChildren<Renderer>(); e.Colors = new Color[e.Renderers.Length];
            for (int i = 0; i < e.Renderers.Length; i++) e.Colors[i] = e.Renderers[i].sharedMaterial.GetColor("_BaseColor");
            e.Pips = new Renderer[6];
            var health = new GameObject("FreeDollHealth_6HP").transform; health.SetParent(root, false);
            for (int i = 0; i < 6; i++) e.Pips[i] = PrimitiveFactory.Create("HP_" + i, PrimitiveType.Cube, health, new Vector3((i - 2.5f) * .105f, 1.3f, 0), new Vector3(.085f, .055f, .04f), hpFull).GetComponent<Renderer>();
            e.Warning = MakeRing("EnemyAttackWarning", root, warningMaterial, 1.65f, .035f);
            e.Warning.transform.localPosition = Vector3.up * .035f; e.Warning.enabled = false;
            enemies.Add(e);
        }

        void SetEnemyHealth(FreeEnemy e) { for (int i = 0; i < e.Pips.Length; i++) { e.Pips[i].sharedMaterial = i < e.Health ? hpFull : hpEmpty; e.Pips[i].enabled = e.IsAlive; } }

        void ShowHitRing(Vector3 at, bool finisher)
        {
            hitRing.transform.position = at; hitRing.transform.rotation = Quaternion.Euler(90, 0, 0);
            hitRing.transform.localScale = Vector3.one * (finisher ? 1.45f : .8f);
            hitRing.startWidth = hitRing.endWidth = finisher ? .07f : .035f;
            ringUntil = localTime + (finisher ? .18f : .10f); hitRing.enabled = true;
        }

        void UpdateExit()
        {
            if (exitPanel == null) return;
            flash.Clear(); flash.SetColor("_BaseColor", ExitReady ? Palette.Success : Palette.WoodLight);
            flash.SetColor("_EmissionColor", ExitReady ? Palette.Success * 2 : Palette.Accent * .25f); exitPanel.SetPropertyBlock(flash);
        }

        void BuildEnvironment()
        {
            if (useClockyardEnvironment)
            {
                hpFull = Mat("FreeEnemyHP", Palette.Accent, .35f); hpEmpty = Mat("FreeEnemyHPEmpty", Palette.Shadow);
                warningMaterial = Mat("FreeWarning", Palette.Warning, 1); ringMaterial = Mat("FreeImpact", Palette.Text, 1.3f);
                var yard = ClockyardEnvironment.BuildFree(out exitPanel);
                floorPulse = yard.GetComponent<FloorPulse>();
                hitRing = MakeRing("FreeImpactRing", yard.transform, ringMaterial, .45f, .04f); hitRing.enabled = false;
                return;
            }
            var room = new GameObject("FreeCombatRoom_Independent").transform;
            Material floorMat = Mat("FreeFloor", Palette.Floor, .001f), wall = Mat("FreeWall", Palette.Wall), wood = Mat("FreeWood", Palette.Wood), trim = Mat("FreeTrim", Palette.Trim);
            Material gold = Mat("FreeWarmLight", Palette.Accent, 2), blue = Mat("FreeCoolWindow", Palette.Cool, 1);
            hpFull = Mat("FreeEnemyHP", Palette.Accent, .35f); hpEmpty = Mat("FreeEnemyHPEmpty", Palette.Shadow);
            warningMaterial = Mat("FreeWarning", Palette.Warning, 1); ringMaterial = Mat("FreeImpact", Palette.Text, 1.3f);
            var floor = new GameObject("ContinuousWoodFloor_FreeMovement", typeof(MeshFilter), typeof(MeshRenderer)); floor.transform.SetParent(room, false);
            var mesh = new Mesh { name = "FreeCombatFloor_WorldUV" };
            mesh.vertices = new[] { new Vector3(-6, 0, -6), new Vector3(-6, 0, 12), new Vector3(6, 0, 12), new Vector3(6, 0, -6) };
            mesh.uv = new[] { new Vector2(-6 / 6.4f, -6 / 6.4f), new Vector2(-6 / 6.4f, 12 / 6.4f), new Vector2(6 / 6.4f, 12 / 6.4f), new Vector2(6 / 6.4f, -6 / 6.4f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            floor.GetComponent<MeshFilter>().sharedMesh = mesh; floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            floorPulse = room.gameObject.AddComponent<FloorPulse>(); floorPulse.Configure(new[] { floor.GetComponent<Renderer>() }, 1.2f);
            Box("FreeFloorFoundation", room, new Vector3(0, -.17f, 3), new Vector3(12, .3f, 18), wood, true);
            Box("WallSegment_FreeSouth", room, new Vector3(0, 1.8f, -6.15f), new Vector3(12.3f, 3.6f, .3f), wall, true);
            Box("WallSegment_FreeWest", room, new Vector3(-6.15f, 1.8f, 3), new Vector3(.3f, 3.6f, 18), wall, true);
            Box("WallSegment_FreeEast", room, new Vector3(6.15f, 1.8f, 3), new Vector3(.3f, 3.6f, 18), wall, true);
            Box("WallSegment_FreeNorthLeft", room, new Vector3(-3.6f, 1.8f, 12.15f), new Vector3(4.8f, 3.6f, .3f), wall, true);
            Box("WallSegment_FreeNorthRight", room, new Vector3(3.6f, 1.8f, 12.15f), new Vector3(4.8f, 3.6f, .3f), wall, true);
            Box("FreeNorthBoundary", room, new Vector3(0, 1.8f, 12.15f), new Vector3(2.4f, 3.6f, .3f), trim, true);
            Box("BC1_FreePianoBody", room, new Vector3(-4.8f, .95f, 3.2f), new Vector3(1.6f, 1.9f, 3.5f), wood, true);
            Box("FreePianoKeyboard", room, new Vector3(-3.9f, .85f, 3.2f), new Vector3(.45f, .14f, 3.2f), Mat("FreeIvory", Palette.Paper));
            for (int i = 0; i < 14; i++) Box("FreePianoKey_" + i, room, new Vector3(-3.8f, .95f, 1.75f + i * .22f), new Vector3(.23f, .055f, .08f), wood);
            Box("BC1_FreeCabinet", room, new Vector3(5.1f, .65f, 6.3f), new Vector3(1.2f, 1.3f, 3.1f), wood, true);
            Box("BC1_FreeBench", room, new Vector3(-4.8f, .35f, -.9f), new Vector3(1.1f, .7f, 1.5f), wood, true);
            Box("FreeExitFrameLeft", room, new Vector3(-1.25f, 1.4f, 11.85f), new Vector3(.2f, 2.8f, .2f), gold);
            Box("FreeExitFrameRight", room, new Vector3(1.25f, 1.4f, 11.85f), new Vector3(.2f, 2.8f, .2f), gold);
            Box("FreeExitFrameTop", room, new Vector3(0, 2.85f, 11.85f), new Vector3(2.7f, .2f, .2f), gold);
            exitPanel = Box("FreeExit_WarmGoal", room, new Vector3(0, 1.4f, 11.94f), new Vector3(2.2f, 2.6f, .06f), Mat("FreeExitPanel", Palette.WoodLight, .35f)).GetComponent<Renderer>();
            for (int i = 0; i < 3; i++)
            {
                Box("FreeBlueWindow_" + i, room, new Vector3(5.96f, 2.25f, -.4f + i * 4.7f), new Vector3(.04f, 1.5f, 1.9f), blue);
                var lamp = new GameObject("FreeWarmLamp_" + i, typeof(Light)); lamp.transform.SetParent(room, false);
                lamp.transform.localPosition = new Vector3(-4.9f, 2.8f, -.5f + i * 5.3f);
                Light light = lamp.GetComponent<Light>(); light.type = LightType.Point; light.color = Palette.Accent; light.intensity = 5; light.range = 7;
                Box("FreeLampBulb_" + i, room, lamp.transform.localPosition, Vector3.one * .16f, gold);
            }
            var key = new GameObject("FreeCombatSoftKey", typeof(Light)); key.transform.SetParent(room, false); key.transform.rotation = Quaternion.Euler(42, -28, 0);
            var sun = key.GetComponent<Light>(); sun.type = LightType.Directional; sun.color = Palette.KeyLight; sun.intensity = .9f; sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = Palette.AmbientSky * .55f;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator * .5f; RenderSettings.ambientGroundColor = Palette.AmbientGround * .6f;
            RenderSettings.fog = true; RenderSettings.fogColor = Palette.Shadow; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = .02f;
            hitRing = MakeRing("FreeImpactRing", room, ringMaterial, .45f, .04f); hitRing.enabled = false;
        }

        Material Mat(string name, Color color, float emission = 0) { var mat = PrimitiveFactory.Material(name, color, emission); materials.Add(mat); return mat; }
        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool solid = false) { return PrimitiveFactory.Create(name, PrimitiveType.Cube, parent, pos, scale, mat, solid); }
        static CharacterController AddBody(GameObject go, float radius, float height)
        {
            var cc = go.AddComponent<CharacterController>(); cc.radius = radius; cc.height = height; cc.center = Vector3.up * (height * .5f);
            cc.skinWidth = .025f; cc.stepOffset = .12f; cc.slopeLimit = 45; cc.minMoveDistance = 0; return cc;
        }
        static void Teleport(CharacterController cc, Vector3 position) { cc.enabled = false; cc.transform.position = position; cc.enabled = true; }
        static Transform FindChild(Transform parent, string name) { foreach (var t in parent.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }
        static LineRenderer MakeRing(string name, Transform parent, Material mat, float radius, float width)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false; line.loop = true; line.positionCount = 48; line.sharedMaterial = mat; line.startWidth = line.endWidth = width;
            for (int i = 0; i < 48; i++) { float a = i * Mathf.PI * 2 / 48; line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius)); }
            return line;
        }
        static AudioClip MakeAccent()
        {
            const int rate = 44100; var samples = new float[(int)(rate * .3f)];
            for (int i = 0; i < samples.Length; i++) { float t = (float)i / rate; samples[i] = (Mathf.Sin(t * 2 * Mathf.PI * 440) + Mathf.Sin(t * 2 * Mathf.PI * 659.25f) * .45f) * Mathf.Exp(-t * 18) * Mathf.Min(1, t / .004f) * .3f; }
            var clip = AudioClip.Create("FreeFinisher_ClockChord", samples.Length, 1, rate, false); clip.SetData(samples, 0); return clip;
        }
        static bool CanReadHardware()
        {
#if UNITY_EDITOR
            var window = UnityEditor.EditorWindow.focusedWindow;
            return window != null && window.GetType().Name == "GameView";
#else
            return Application.isFocused;
#endif
        }
        void OnDestroy()
        {
            if (Clock != null) Clock.Beat -= OnBeat;
            foreach (var mat in materials) if (mat != null) Destroy(mat);
            if (finisherSound != null) Destroy(finisherSound);
        }
    }
}
