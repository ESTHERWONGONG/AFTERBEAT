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
        [Range(1,3)] public int encounterEnemyCount = 3;
        [Range(6,30)] public int enemyMaxHealth = 12;
        public bool useProceduralLocomotionFallback = true;
        public AnimationClip lowerBodyRunClip;
        public AnimationClip lowerBodyWalkClip;
        public RodinActionPoseProfile lightActionProfile=new RodinActionPoseProfile
        {resourcePath="Animation/RodinActions/GolfDrive",heightResourcePath="Animation/RodinActions/GolfDriveHeight",sourceStartTime=.966667f,sourceContactTime=1.2f,sourceEndTime=1.466667f};
        public RodinActionPoseProfile heavyActionProfile=new RodinActionPoseProfile
        {resourcePath="Animation/RodinActions/JumpAttack",heightResourcePath="Animation/RodinActions/JumpAttackHeight",sourceStartTime=.30f,sourceContactTime=1.666667f,sourceEndTime=2.166667f};
        public string ActionAnimationSource => actionPose!=null&&actionPose.HasVisualPose?actionPose.Source:
            visualAttack!=null?"Procedural":"Pose";
        public float ActionAnimationSampleTime => actionPose!=null?actionPose.SampleTime:0;
        public float ActionAnimationBlend => actionPose!=null?actionPose.Blend:0;
        public int ActionAnimationSamples => actionPose!=null?actionPose.Samples:0;
        public float ActionAnimationHeightOffset => actionPose!=null?actionPose.VisualHeightOffset:0;
        public int ActionAnimationBoneCount => actionPose!=null?actionPose.BoneCount:0;
        public long ActionAnimationPlanId => actionPose!=null?actionPose.PlanId:-1;
        [Min(.1f)] public float runWorldDistancePerClip=2.86f;
        [Min(.1f)] public float walkWorldDistancePerClip=1.04f;
        [Min(.02f)] public float lowerBodyBlendSeconds=.1f;
        [Min(.1f)] public float runSelectionSpeed=1.7f;
        public string LocomotionSource { get; private set; } = "None";
        public float LocomotionBlend { get; private set; }
        public int LocomotionSamples { get; private set; }
        public int Samples => LocomotionSamples;
        public int LocomotionLegCount { get; private set; }
        public float LastLocomotionDeltaDegrees { get; private set; }
        public bool RodinLocomotionAvailable => LocomotionLegCount==8&&
            (lowerBodyRunClip!=null||lowerBodyWalkClip!=null);
        [Range(.03f,.4f)] public float mouseLookSensitivity=.12f;
        public bool MouseCaptured => mouseCaptured;
        public float CameraYaw => cameraYaw;
        public float CameraPitch => cameraPitch;
        [Range(0,.4f)] public float attackApproachDistance = .2f;
        [Range(.2f,1.2f)] public float heavyKnockbackDistance = .7f;

        public FreeCombatRules Rules { get; private set; }
        public RhythmAttackSequencer Attacks { get; private set; }
        public RhythmAttackPlan ActiveAttack => Attacks != null ? Attacks.Active : null;
        public bool HasBufferedAttack => Attacks != null && Attacks.HasBuffered;
        public int RequestedAttackCount { get; private set; }
        public int BufferedAttackCount { get; private set; }
        public int AttackContactCount { get; private set; }
        public int LastContactBeat { get; private set; } = -1;
        public double LastContactErrorSeconds { get; private set; }
        public string LastComboPhrase { get; private set; } = "";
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
            public int Health { get; internal set; } = 12;
            public int MaxHealth { get; internal set; } = 12;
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
            internal Vector3 KnockbackVelocity;
            internal float KnockbackUntil = -100, StaggerUntil = -100, DefeatDelay;
            internal bool HeavyReaction;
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
        RodinActionPoseLayer actionPose;
        FloorPulse floorPulse;
        RhythmAudio audioSystem;
        FreeCombatHud hud;
        Renderer exitPanel;
        Renderer[] girlRenderers;
        Color[] girlColors;
        LineRenderer hitRing;
        Material hpFull, hpEmpty, warningMaterial, ringMaterial;
        AudioSource accentSource;
        AudioClip finisherSound, whooshSound, heavyContactSound;
        AudioSource swingSource;
        RhythmAttackPlan visualAttack;
        Transform leftThigh, rightThigh, leftShin, rightShin;
        readonly Transform[] locomotionLegs=new Transform[8];
        readonly Quaternion[] locomotionBefore=new Quaternion[8],locomotionSampled=new Quaternion[8],
            locomotionPreviousSample=new Quaternion[8],locomotionSwitchFrom=new Quaternion[8];
        AnimationClip selectedLocomotionClip;
        bool selectedLocomotionIsRun;
        float locomotionPhase,locomotionClipSwitch=1,locomotionFrameDistance;
        Vector3 attackApproachVelocity;
        float attackApproachUntil=-100, locomotionSpeed, locomotionCycle;
        float visualHitstopUntil=-100, frozenAttackPoseAge=-100;
        bool lastInputOnBeat,mouseCaptured;
        int ignoreMouseDeltaFrames;
        float cameraYaw,cameraYawTarget,cameraPitch=18,cameraPitchTarget=18,cameraYawVelocity,cameraPitchVelocity;
        double actionClockCursor;
        Vector2 requestedMove;
        bool externalMove;
        Vector3 facing = Vector3.forward, dodgeDirection;
        float localTime, dodgeUntil = -100, invulnerableUntil = -100, nextDodgeAt;
        float hurtAt = -100, ringUntil = -100, finisherUntil = -100;
        float walkProgress;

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
            leftThigh = FindRigBone(girlVisual,"LeftUpLeg","LeftThigh");
            rightThigh = FindRigBone(girlVisual,"RightUpLeg","RightThigh");
            leftShin = FindRigBone(girlVisual,"LeftLeg","LeftShin");
            rightShin = FindRigBone(girlVisual,"RightLeg","RightShin");
            if(lowerBodyRunClip==null)lowerBodyRunClip=Resources.Load<AnimationClip>("Animation/RodinLowerBody/Run");
            if(lowerBodyWalkClip==null)lowerBodyWalkClip=Resources.Load<AnimationClip>("Animation/RodinLowerBody/Walk");
            locomotionLegs[0]=leftThigh;locomotionLegs[1]=leftShin;
            locomotionLegs[2]=FindRigBone(girlVisual,"LeftFoot");
            locomotionLegs[3]=FindRigBone(girlVisual,"LeftToeBase","LeftToes","LeftToe");
            locomotionLegs[4]=rightThigh;locomotionLegs[5]=rightShin;
            locomotionLegs[6]=FindRigBone(girlVisual,"RightFoot");
            locomotionLegs[7]=FindRigBone(girlVisual,"RightToeBase","RightToes","RightToe");
            foreach(var leg in locomotionLegs)if(leg!=null)LocomotionLegCount++;
            actionPose=new RodinActionPoseLayer(girlVisual.gameObject,lightActionProfile,heavyActionProfile);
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
            if(encounterEnemyCount>=2)CreateEnemy(new Vector3(1.9f, 0, 5.4f), 1);
            if(encounterEnemyCount>=3)CreateEnemy(new Vector3(0, 0, 8.0f), 2);
            audioSystem = gameObject.AddComponent<RhythmAudio>(); audioSystem.Initialize(); audioSystem.PrepareTrack(musicTrack);
            accentSource = gameObject.AddComponent<AudioSource>(); accentSource.playOnAwake = false;
            finisherSound = MakeAccent();
            whooshSound = MakeSwingSound(); heavyContactSound=MakeHeavyContact();
            swingSource=gameObject.AddComponent<AudioSource>();swingSource.playOnAwake=false;
            Attacks=new RhythmAttackSequencer(musicTrack.BeatTime,4)
            { OnBeatWindowSeconds=musicTrack.timingWindowSeconds, PerfectWindowSeconds=Math.Min(.06,musicTrack.timingWindowSeconds) };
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
            hurtAt = dodgeUntil = invulnerableUntil = ringUntil = finisherUntil = -100;
            nextDodgeAt = walkProgress = 0; requestedMove = Vector2.zero; externalMove = false; facing = Vector3.forward;
            AttackCount = FinisherCount = DodgeCount = SuccessfulDodges = HurtCount = MissedAttacks = 0;
            RequestedAttackCount=BufferedAttackCount=AttackContactCount=0; LastContactBeat=-1; LastContactErrorSeconds=0;
            visualAttack=null; visualHitstopUntil=attackApproachUntil=-100;
            actionPose?.Reset();
            locomotionSpeed=locomotionCycle=0;LastComboPhrase="";lastInputOnBeat=false;
            LocomotionBlend=0;LocomotionSamples=0;LastLocomotionDeltaDegrees=0;LocomotionSource="None";
            locomotionPhase=locomotionFrameDistance=0;locomotionClipSwitch=1;selectedLocomotionClip=null;
            if(swingSource!=null)swingSource.Stop();if(accentSource!=null)accentSource.Stop();
            Teleport(body, spawn); PlayerRoot.rotation = Quaternion.identity;
            girlVisual.localPosition = Vector3.zero; girlVisual.localRotation = Quaternion.identity; girlVisual.localScale = Vector3.one;
            if (pose != null) pose.RestoreBindPose();
            foreach (var enemy in enemies)
            {
                enemy.Health = enemy.MaxHealth; enemy.Telegraphing = false; enemy.ResolveBeat = -1;
                enemy.NextAttackBeat = 6 + enemies.IndexOf(enemy);
                enemy.HurtAt = enemy.DefeatedAt = enemy.SwingAt = -100;
                enemy.KnockbackUntil=enemy.StaggerUntil=-100;enemy.KnockbackVelocity=Vector3.zero;
                enemy.DefeatDelay=0;enemy.HeavyReaction=false;
                enemy.Body.enabled = true; Teleport(enemy.Body, enemy.Spawn);
                enemy.Root.rotation = Quaternion.identity; enemy.Visual.localScale = Vector3.one;
                enemy.Visual.localPosition = Vector3.zero;enemy.Visual.localRotation=Quaternion.identity; enemy.Arm.localRotation = enemy.ArmRest;
                enemy.Warning.enabled = false; SetEnemyHealth(enemy);
            }
            GroundAnchor.position = spawn; CameraRig.ResetView(new Cell(0, 1));
            cameraYaw=cameraYawTarget=0;cameraPitch=cameraPitchTarget=18;cameraYawVelocity=cameraPitchVelocity=0;
            CameraRig.SetOrbitAngles(cameraYaw,cameraPitch);
            floorPulse.ResetPattern(); hitRing.enabled = false;
            double origin = AudioSettings.dspTime + .15;
            Clock.Start(musicTrack, origin); audioSystem.StartTrack(musicTrack, origin);
            actionClockCursor=Clock.AudioElapsed;Attacks.Reset(actionClockCursor);
            Feedback = "四拍预备 · 左键轻击 / 右键重击 · 提前输入可接下一招";
            Physics.SyncTransforms(); GameplayEvent?.Invoke("Restart"); RenderHud();
        }

        public void TogglePause()
        {
            if (!HasStarted || Rules.Dead || Rules.Won) return;
            if(!Paused)CancelAttackPipeline();
            Paused = !Paused; Clock.SetPaused(Paused); audioSystem.Pause(Paused); CameraRig.SetPaused(Paused);
            if(Paused){swingSource.Stop();accentSource.Stop();ReleaseMouseCapture();}
            else SyncLookFromCamera();
            requestedMove = Vector2.zero; RenderHud();
        }

        // Test drivers and future input adapters use these same public paths as hardware input.
        public void SetMoveInput(Vector2 direction) { requestedMove = Vector2.ClampMagnitude(direction, 1); externalMove = true; }
        public void ClearMoveInput() { requestedMove = Vector2.zero; externalMove = false; }

        public bool SubmitAttack() => SubmitRhythmAttack(RhythmAttackKind.Light);
        public bool SubmitHeavyAttack() => SubmitRhythmAttack(RhythmAttackKind.Heavy);

        bool SubmitRhythmAttack(RhythmAttackKind kind)
        {
            if(!CanAct()||IsDodging)return false;
            double songTime=Math.Max(actionClockCursor,Clock.AudioElapsed);
            var request=Attacks.Request(kind,songTime);actionClockCursor=songTime;
            ProcessAttackEvents(request.Events);
            if(!request.Accepted){Feedback="下一招已准备 · 等当前动作收势";return false;}
            RequestedAttackCount++;
            if(request.Buffered){BufferedAttackCount++;Feedback=(kind==RhythmAttackKind.Heavy?"重击":"轻击")+"已缓冲 · 命中跟随音乐";GameplayEvent?.Invoke("AttackBuffered");}
            return true;
        }

        void ProcessAttackEvents(IReadOnlyList<RhythmAttackEvent> events)
        {
            foreach(var action in events)
            {
                var plan=action.Plan;
                if(action.Kind==RhythmAttackEventKind.Started)
                {
                    AttackCount++;visualAttack=plan;
                    lastInputOnBeat=plan.OnBeat;
                    LastComboPhrase=plan.SequenceStep==3?(plan.Kind==RhythmAttackKind.Heavy?"轻 → 轻 → 重":"轻 → 轻 → 轻"):
                        plan.SequenceStep==2?"轻 → 轻":plan.Kind==RhythmAttackKind.Heavy?"重":"轻";
                    var aim=FindAttackTarget(attackRange+.45f);
                    if(aim!=null)
                    {
                        Vector3 delta=aim.Root.position-PlayerRoot.position;delta.y=0;
                        Face(delta,true);
                        float approach=Mathf.Min(attackApproachDistance,Mathf.Max(0,delta.magnitude-1.05f));
                        attackApproachVelocity=delta.normalized*(approach/.12f);attackApproachUntil=localTime+.12f;
                    }
                    swingSource.pitch=plan.Kind==RhythmAttackKind.Heavy ? .78f:plan.SequenceStep==2?1.15f:1;
                    swingSource.PlayOneShot(whooshSound,plan.Kind==RhythmAttackKind.Heavy ? .16f:.11f);
                    Feedback=plan.Kind==RhythmAttackKind.Heavy?"重击起手 · 跨两拍落槌":"轻击起手 · 下一拍接触";
                    GameplayEvent?.Invoke(plan.Kind==RhythmAttackKind.Heavy?"HeavyStarted":"LightStarted");
                    GameplayEvent?.Invoke("AttackStarted");
                }
                else if(action.Kind==RhythmAttackEventKind.Contact)ResolveAttackContact(plan,action.SongTime);
                else if(action.Kind==RhythmAttackEventKind.Finished)
                {if(ReferenceEquals(visualAttack,plan))visualAttack=null;GameplayEvent?.Invoke("AttackFinished");}
                else if(action.Kind==RhythmAttackEventKind.Cancelled)
                {visualAttack=null;attackApproachUntil=-100;GameplayEvent?.Invoke("AttackCancelled");}
            }
        }

        void ResolveAttackContact(RhythmAttackPlan plan,double scheduledContact)
        {
            if(Rules.Dead||Rules.Won)return;
            AttackContactCount++;LastContactBeat=plan.ContactBeat;
            LastContactErrorSeconds=Clock.AudioElapsed-scheduledContact;
            FreeEnemy target=FindAttackTarget();
            var result=Rules.ResolveSequencedAttack(plan.SequenceStep,plan.Kind==RhythmAttackKind.Heavy,
                plan.OnBeat,plan.Perfect,target!=null,plan.Finisher);
            GameplayEvent?.Invoke("AttackContact");
            if(target==null){MissedAttacks++;Feedback="挥空 · 动作可继续，靠近目标再命中";GameplayEvent?.Invoke("Miss");return;}
            target.Health=Mathf.Max(0,target.Health-result.Damage);target.HurtAt=localTime;
            target.Telegraphing=false;target.ResolveBeat=-1;target.Warning.enabled=false;
            bool strong=plan.Kind==RhythmAttackKind.Heavy||plan.Finisher;
            target.HeavyReaction=strong;
            target.StaggerUntil=localTime+(strong?(float)musicTrack.Interval(plan.ContactBeat)*1.1f:.18f);
            target.NextAttackBeat=Mathf.Max(target.NextAttackBeat,plan.ContactBeat+(strong?3:2));
            if(strong)
            {
                Vector3 away=Vector3.ProjectOnPlane(target.Root.position-PlayerRoot.position,Vector3.up).normalized;
                target.KnockbackVelocity=away*(heavyKnockbackDistance/.15f);target.KnockbackUntil=localTime+.15f;
                accentSource.PlayOneShot(heavyContactSound,plan.Finisher ? .48f:.34f);
            }
            audioSystem.Hit();ShowHitRing(target.Root.position+Vector3.up*.6f,strong);
            frozenAttackPoseAge=.267f;visualHitstopUntil=localTime+(strong ? .055f:.028f);
            Feedback=plan.Finisher?(plan.Kind==RhythmAttackKind.Heavy?"轻轻重 · 定音收尾！":"轻轻轻 · 连段收尾！"):
                plan.Perfect?"精准合拍 · "+LastComboPhrase:plan.OnBeat?"合拍命中 · "+LastComboPhrase:"普通命中 · 连招继续";
            GameplayEvent?.Invoke(plan.OnBeat?"OnBeatHit":"OffBeatHit");
            GameplayEvent?.Invoke(strong?"HeavyImpact":"LightImpact");
            if(plan.Finisher){FinisherCount++;finisherUntil=localTime+.45f;accentSource.PlayOneShot(finisherSound,.38f);GameplayEvent?.Invoke("Finisher");}
            SetEnemyHealth(target);
            if(target.Health==0)
            {
                target.DefeatedAt=localTime;target.DefeatDelay=strong ? .18f:.04f;
                if(!strong)target.Body.enabled=false;
                Feedback=ExitReady?"布偶清除 · 前往暖光出口":"布偶倒下 · 继续演奏";
                GameplayEvent?.Invoke("EnemyDefeated");
            }
        }

        void CancelAttackPipeline()
        {
            if(Attacks!=null)
            {actionClockCursor=Math.Max(actionClockCursor,Clock.AudioElapsed);ProcessAttackEvents(Attacks.Cancel(actionClockCursor));}
            visualAttack=null;visualHitstopUntil=attackApproachUntil=-100;
            actionPose?.Cancel(.04f);
        }

        void AdvanceAttackTimeline(double songTime)
        {
            // A public test/input adapter may request at the new DSP time just before Clock.Tick
            // emits its boundary. Its contacts have already advanced: never rewind the sequencer.
            if(songTime+1e-8<actionClockCursor)return;
            actionClockCursor=Math.Max(actionClockCursor,songTime);
            ProcessAttackEvents(Attacks.Tick(actionClockCursor));
        }

        public bool SubmitDodge(Vector2 direction)
        {
            if (!CanAct() || localTime < nextDodgeAt || IsDodging) return false;
            CancelAttackPipeline();
            Vector3 world = CameraSpaceDirection(direction);
            dodgeDirection = world.sqrMagnitude > .01f ? world.normalized : facing;
            dodgeUntil = localTime + .24f; invulnerableUntil = localTime + .38f; nextDodgeAt = localTime + .65f;
            DodgeCount++; Face(dodgeDirection, true); audioSystem.Jump(); Feedback = "闪避 · 音乐继续";
            GameplayEvent?.Invoke("Dodge"); return true;
        }

        public bool SubmitDodge() { return SubmitDodge(externalMove ? requestedMove : Vector2.zero); }

        bool CanAct() { return HasStarted && !Paused && !Rules.Won && !Rules.Dead && Clock.CurrentBeat >= 4; }

        void Update()
        {
            if(Clock==null||Rules==null)return;
            if (!Paused) { localTime += Mathf.Min(Time.unscaledDeltaTime, .1f); if (HasStarted) Clock.Tick(); }
            bool hardwareFocused=ReadHardwareInput&&CanReadHardware()&&Application.isFocused;
            if(mouseCaptured&&(!hardwareFocused||Paused||Rules.Dead||Rules.Won))ReleaseMouseCapture();
            var keyboard = hardwareFocused ? Keyboard.current : null;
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
                    bool overUI=!mouseCaptured&&EventSystem.current!=null&&EventSystem.current.IsPointerOverGameObject();
                    if(mouse!=null&&!overUI)
                    {
                        if(mouse.leftButton.wasPressedThisFrame){CaptureMouseForCombat();SubmitAttack();}
                        else if(mouse.rightButton.wasPressedThisFrame)SubmitHeavyAttack();
                    }
                    if(mouseCaptured&&mouse!=null)
                    {if(ignoreMouseDeltaFrames>0)ignoreMouseDeltaFrames--;else SetLookInput(mouse.delta.ReadValue());}
                    UpdateLookAngles();
                    AdvanceAttackTimeline(Clock.AudioElapsed);
                    MoveGirl(move); TickEnemies();
                    if (ExitReady && Vector3.Distance(PlayerRoot.position, exit) < .95f)
                    { CancelAttackPipeline();Rules.MarkWon(); Feedback = "演奏完成 · 你找到出口了"; audioSystem.Win(); GameplayEvent?.Invoke("Won"); }
                }
                UpdateGirlPose(CanAct() && locomotionSpeed>.05f);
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
                var active=ActiveAttack;
                float attackWeight=active==null?1:active.Kind==RhythmAttackKind.Heavy ? .3f:.6f;
                velocity = CameraSpaceDirection(move) * moveSpeed * attackWeight;
                if(move.sqrMagnitude>.01f&&active==null)Face(velocity,false);
                if(localTime<attackApproachUntil)velocity+=attackApproachVelocity;
            }
            Vector3 before=PlayerRoot.position;
            body.Move((velocity + Vector3.down * 2) * dt);
            locomotionFrameDistance=Vector3.ProjectOnPlane(PlayerRoot.position-before,Vector3.up).magnitude;
            if(IsDodging)locomotionFrameDistance=0;
            float actualSpeed=dt>.00001f?locomotionFrameDistance/dt:0;
            locomotionSpeed=Mathf.Lerp(locomotionSpeed,actualSpeed,1-Mathf.Exp(-dt*14));
            locomotionCycle+=locomotionSpeed*dt*(Mathf.PI*2/1.3f);
            walkProgress=Mathf.Repeat(locomotionCycle/Mathf.PI,1);
        }

        Vector3 CameraSpaceDirection(Vector2 input)
        {
            Vector3 forward=ActiveCamera!=null?Vector3.ProjectOnPlane(ActiveCamera.transform.forward,Vector3.up).normalized:Vector3.forward;
            if(forward.sqrMagnitude<.001f)forward=Vector3.forward;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            return Vector3.ClampMagnitude(forward*input.y+right*input.x,1);
        }

        public void SetLookInput(Vector2 delta)
        {
            if(float.IsNaN(delta.x)||float.IsInfinity(delta.x)||float.IsNaN(delta.y)||float.IsInfinity(delta.y))return;
            cameraYawTarget=Mathf.Repeat(cameraYawTarget+delta.x*mouseLookSensitivity,360);
            cameraPitchTarget=Mathf.Clamp(cameraPitchTarget-delta.y*mouseLookSensitivity,10,30);
        }

        public void SetCameraAngles(float yaw,float pitch,bool snap=false)
        {
            if(float.IsNaN(yaw)||float.IsInfinity(yaw)||float.IsNaN(pitch)||float.IsInfinity(pitch))return;
            cameraYawTarget=Mathf.Repeat(yaw,360);cameraPitchTarget=Mathf.Clamp(pitch,10,30);
            if(snap)
            {
                cameraYaw=cameraYawTarget;cameraPitch=cameraPitchTarget;cameraYawVelocity=cameraPitchVelocity=0;
                CameraRig.SetOrbitAngles(cameraYaw,cameraPitch);
            }
        }

        void UpdateLookAngles()
        {
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            cameraYaw=Mathf.SmoothDampAngle(cameraYaw,cameraYawTarget,ref cameraYawVelocity,.08f,Mathf.Infinity,dt);
            cameraPitch=Mathf.SmoothDamp(cameraPitch,cameraPitchTarget,ref cameraPitchVelocity,.08f,Mathf.Infinity,dt);
            CameraRig.SetOrbitAngles(cameraYaw,cameraPitch);
        }

        void SyncLookFromCamera()
        {
            if(ActiveCamera==null)return;
            cameraYaw=cameraYawTarget=ActiveCamera.transform.eulerAngles.y;
            float p=Mathf.DeltaAngle(0,ActiveCamera.transform.eulerAngles.x);
            cameraPitch=cameraPitchTarget=Mathf.Clamp(p,10,30);cameraYawVelocity=cameraPitchVelocity=0;
            ignoreMouseDeltaFrames=2;
        }

        void CaptureMouseForCombat()
        {
            // Scripted controls never take the user's pointer. Capture begins only on their click.
            if(!ReadHardwareInput||!Application.isFocused||!CanReadHardware())return;
            SyncLookFromCamera();Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;mouseCaptured=true;
        }

        void ReleaseMouseCapture()
        {
            if(!mouseCaptured)return;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;mouseCaptured=false;
        }

        void OnApplicationFocus(bool focused){if(!focused)ReleaseMouseCapture();else SyncLookFromCamera();}

        void Face(Vector3 direction, bool immediate)
        {
            direction.y = 0; if (direction.sqrMagnitude < .001f) return;
            facing = direction.normalized;
            Quaternion q = Quaternion.LookRotation(facing);
            PlayerRoot.rotation = immediate ? q : Quaternion.Slerp(PlayerRoot.rotation, q, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 18));
        }

        FreeEnemy FindAttackTarget(float rangeOverride=-1)
        {
            FreeEnemy best = null; float closest = rangeOverride>0?rangeOverride:attackRange;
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
                if(localTime<enemy.KnockbackUntil&&enemy.Body.enabled)
                {enemy.Body.Move((enemy.KnockbackVelocity+Vector3.down*2)*dt);continue;}
                if(!enemy.IsAlive){if(enemy.Body.enabled)enemy.Body.enabled=false;continue;}
                if(localTime<enemy.StaggerUntil)continue;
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
            // Advance player contacts at this musical boundary before resolving enemy strikes.
            // Passing the boundary, not the final DSP time, preserves ordering after a slow frame.
            AdvanceAttackTimeline(musicTrack.BeatTime(beat));
            ResolveEnemyStrikes(beat);
            if(Rules.Dead)return;
            foreach (var enemy in enemies)
                if (enemy.IsAlive && !enemy.Telegraphing && localTime>=enemy.StaggerUntil && beat >= enemy.NextAttackBeat && Vector3.Distance(enemy.Root.position, PlayerRoot.position) <= 1.75f)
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
                        CancelAttackPipeline();Rules.Hurt(1); HurtCount++; hurtAt = localTime; Feedback = "受伤 · 看布偶抬手和地面红圈";
                        GameplayEvent?.Invoke("Hurt");
                        if (Rules.Dead) { Feedback = "演奏中断 · R重新开始"; audioSystem.Lose(); GameplayEvent?.Invoke("Lost"); return; }
                    }
                }
                else GameplayEvent?.Invoke("EnemyAttackMissed");
            }
        }

        void UpdateGirlPose(bool moving)
        {
            var active=visualAttack;
            bool realAction=actionPose!=null&&actionPose.CanPlay(active);
            double songTime=Clock.AudioElapsed;
            float sourceAge=-100,wind=0,recoil=0;
            bool heavy=active!=null&&active.Kind==RhythmAttackKind.Heavy;
            if(active!=null)
            {
                if(songTime<active.ContactSongTime)
                {
                    float u=Mathf.Clamp01((float)((songTime-active.StartSongTime)/Math.Max(.000001,active.ContactSongTime-active.StartSongTime)));
                    float turn=heavy ? .82f:.6f;
                    sourceAge=u<turn?Mathf.Lerp(0,.129f,Mathf.SmoothStep(0,1,u/turn)):
                        Mathf.Lerp(.129f,.267f,Mathf.SmoothStep(0,1,(u-turn)/(1-turn)));
                    wind=Mathf.Sin(u*Mathf.PI*.5f);
                }
                else
                {
                    float u=Mathf.Clamp01((float)((songTime-active.ContactSongTime)/Math.Max(.000001,active.EndSongTime-active.ContactSongTime)));
                    sourceAge=Mathf.Lerp(.267f,.459f,Mathf.SmoothStep(0,1,u));recoil=1-u;
                }
            }
            if(localTime<visualHitstopUntil){sourceAge=frozenAttackPoseAge;wind=0;recoil=1;}
            // Real extracted clips own locomotion legs when present; the pose driver still owns
            // hands, weapon socket and combat. It restores rest before the eight-leg blend below.
            if(pose!=null)pose.EvaluatePose(walkProgress,moving&&!IsDodging&&active==null&&!RodinLocomotionAvailable,
                realAction?-100:sourceAge,localTime-hurtAt);
            ApplyRodinLowerBody(moving&&active==null&&!IsDodging&&!Rules.Dead&&localTime-hurtAt>=.48f);
            if(hammer!=null&&!realAction)
            {
                float p=sourceAge>=0&&sourceAge<.46f?sourceAge/.46f:0;
                hammer.localRotation=Quaternion.Euler(sourceAge>=0?-Mathf.Sin(p*Mathf.PI)*110:0,0,0);
            }
            float speedN=Mathf.Clamp01(locomotionSpeed/Mathf.Max(.1f,moveSpeed));
            float gait=Mathf.Sin(locomotionCycle), roll=0,pitch=0,compress=0;
            if(useProceduralLocomotionFallback&&!RodinLocomotionAvailable&&pose!=null&&!IsDodging&&!Rules.Dead&&!realAction)
            {
                RotateRigBone(rightThigh,Vector3.right,-gait*21*speedN);
                RotateRigBone(leftThigh,Vector3.right,gait*21*speedN);
                RotateRigBone(rightShin,Vector3.right,Mathf.Max(0,-gait)*24*speedN);
                RotateRigBone(leftShin,Vector3.right,Mathf.Max(0,gait)*24*speedN);
                pitch=6*speedN;roll=Mathf.Sin(locomotionCycle*.5f)*2*speedN;
            }
            if(active!=null&&!realAction)
            {
                float side=active.SequenceStep==2?1:-1;
                roll=heavy?side*3*wind:side*(wind*7-recoil*4);
                pitch=heavy?-wind*11+recoil*12:recoil*4;
                compress=heavy?-.02f*wind+.01f*recoil:0;
                if(heavy&&pose!=null)
                {
                    RotateRigBone(rightThigh,Vector3.right,-wind*12);RotateRigBone(leftThigh,Vector3.right,-wind*12);
                    RotateRigBone(rightShin,Vector3.right,wind*24);RotateRigBone(leftShin,Vector3.right,wind*24);
                }
            }
            float locomotionBob=RodinLocomotionAvailable?Mathf.Abs(Mathf.Sin(locomotionPhase*Mathf.PI*(selectedLocomotionIsRun?4:2)))*.012f*LocomotionBlend:Mathf.Abs(gait)*.025f*speedN;
            // The final action layer owns body rotations only. It never writes root/prop
            // transforms, and preserves PoseDriver's local finger curl from above.
            actionPose?.Apply(realAction?active:null,songTime,Paused?0:Time.unscaledDeltaTime,
                localTime<visualHitstopUntil);
            float visualY=actionPose!=null&&actionPose.HasVisualPose?actionPose.VisualHeightOffset:
                compress+(active==null?locomotionBob:0);
            girlVisual.localPosition=new Vector3(0,visualY,0);
            girlVisual.localRotation=Quaternion.Euler(IsDodging?13:pitch,0,Rules.Dead?72:roll);
            bool hurt=localTime-hurtAt<.35f;
            for(int i=0;i<girlRenderers.Length;i++)
            {flash.Clear();if(hurt)flash.SetColor("_BaseColor",Color.Lerp(girlColors[i],Palette.Warning,.6f*Mathf.Abs(Mathf.Sin((localTime-hurtAt)*30))));girlRenderers[i].SetPropertyBlock(flash);}
        }

        void ApplyRodinLowerBody(bool allowLocomotion)
        {
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if(!RodinLocomotionAvailable)
            {
                LocomotionBlend=0;LocomotionSource=useProceduralLocomotionFallback?"ProceduralFallback":"Pose";
                LastLocomotionDeltaDegrees=0;locomotionFrameDistance=0;return;
            }
            bool running=selectedLocomotionClip==lowerBodyRunClip&&selectedLocomotionClip!=null;
            if(allowLocomotion)
            {
                // Hysteresis avoids toggling clips around a single speed threshold. The normalized
                // phase is shared across Run/Walk, so changing speed does not restart either clip.
                bool wantRun=lowerBodyRunClip!=null&&(lowerBodyWalkClip==null||
                    locomotionSpeed>runSelectionSpeed+(running?-.15f:.15f));
                var wanted=wantRun?lowerBodyRunClip:lowerBodyWalkClip;
                if(wanted==null){wanted=lowerBodyRunClip;wantRun=true;}
                if(wanted!=selectedLocomotionClip)
                {
                    bool hadPrevious=selectedLocomotionClip!=null&&LocomotionSamples>0;
                    for(int i=0;i<8;i++)locomotionSwitchFrom[i]=locomotionPreviousSample[i];
                    selectedLocomotionClip=wanted;selectedLocomotionIsRun=wantRun;
                    locomotionClipSwitch=hadPrevious?0:1;
                }
            }
            float target=allowLocomotion?Mathf.InverseLerp(.05f,.6f,locomotionSpeed):0;
            LocomotionBlend=Mathf.MoveTowards(LocomotionBlend,target,dt/Mathf.Max(.02f,lowerBodyBlendSeconds));
            if(selectedLocomotionClip==null){locomotionFrameDistance=0;LocomotionSource="Pose";return;}
            float distancePerClip=selectedLocomotionIsRun?runWorldDistancePerClip:walkWorldDistancePerClip;
            locomotionPhase=Mathf.Repeat(locomotionPhase+locomotionFrameDistance/Mathf.Max(.1f,distancePerClip),1);
            locomotionFrameDistance=0;
            locomotionClipSwitch=Mathf.MoveTowards(locomotionClipSwitch,1,dt/Mathf.Max(.02f,lowerBodyBlendSeconds));
            if(LocomotionBlend<=.0001f){LocomotionSource="Pose";LastLocomotionDeltaDegrees=0;return;}
            for(int i=0;i<8;i++)locomotionBefore[i]=locomotionLegs[i].localRotation;
            // These Resources clips have a native-verified whitelist of 32 quaternion curves on
            // these eight transforms only: no Hips, root, scale, hand or socket bindings.
            selectedLocomotionClip.SampleAnimation(girlVisual.gameObject,locomotionPhase*selectedLocomotionClip.length);
            LastLocomotionDeltaDegrees=0;
            for(int i=0;i<8;i++)
            {
                locomotionSampled[i]=locomotionLegs[i].localRotation;
                var sample=locomotionClipSwitch<1?Quaternion.Slerp(locomotionSwitchFrom[i],locomotionSampled[i],locomotionClipSwitch):locomotionSampled[i];
                locomotionPreviousSample[i]=sample;
                LastLocomotionDeltaDegrees=Mathf.Max(LastLocomotionDeltaDegrees,Quaternion.Angle(locomotionBefore[i],sample));
                locomotionLegs[i].localRotation=Quaternion.Slerp(locomotionBefore[i],sample,LocomotionBlend);
            }
            LocomotionSamples++;LocomotionSource=selectedLocomotionIsRun?"RodinRun":"RodinWalk";
        }

        void RotateRigBone(Transform bone,Vector3 axis,float degrees)
        {
            // EvaluatePose restores rest every frame; this overlay never accumulates rotations.
            if(bone!=null)bone.rotation=Quaternion.AngleAxis(degrees,girlVisual.TransformDirection(axis))*bone.rotation;
        }

        void TickEnemyVisuals()
        {
            foreach (var enemy in enemies)
            {
                if (enemy.DefeatedAt > -50 && localTime-enemy.DefeatedAt>=enemy.DefeatDelay)
                {enemy.Visual.localScale=Vector3.one*(1-Mathf.Clamp01((localTime-enemy.DefeatedAt-enemy.DefeatDelay)/.3f));continue;}
                float reactionDuration=enemy.HeavyReaction ? .32f:.18f;
                float hurt=Mathf.Clamp01(1-(localTime-enemy.HurtAt)/reactionDuration);
                enemy.Visual.localScale = new Vector3(1 + hurt * .16f, 1 - hurt * .12f, 1 + hurt * .12f);
                enemy.Visual.localPosition = new Vector3(0, 0, -hurt * (enemy.HeavyReaction ? .13f:.07f));
                enemy.Visual.localRotation=Quaternion.Euler(-hurt*(enemy.HeavyReaction?24:8),0,0);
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
            snapshot.Goal = ExitReady ? "布偶已清除 · 前往前方暖光出口" : "击败布偶 " + (TotalEnemies - AliveEnemies) + "/" + TotalEnemies + " · 左键轻击 / 右键重击 · 轻轻轻或轻轻重";
            snapshot.BeatIndex = Clock.CurrentBeat; snapshot.BeatPhase = Clock.Phase;
            snapshot.Health = Rules.Health; snapshot.MaxHealth = Rules.MaxHealth;
            snapshot.DefeatedCount = TotalEnemies - AliveEnemies; snapshot.EnemyCount = TotalEnemies;
            var active=ActiveAttack;
            snapshot.ComboStep = active!=null?active.SequenceStep:Rules.ComboStep;snapshot.BestChain=Rules.BestChain;
            snapshot.ActionActive=active!=null;
            snapshot.ActionName=active==null?"待机":active.Kind==RhythmAttackKind.Heavy?(active.Finisher?"收尾重击":"重击"):active.SequenceStep==2?"轻击 Ⅱ":"轻击 Ⅰ";
            snapshot.ActionPhase=active==null?"待机":!active.ContactOccurred?"起手":Clock.AudioElapsed<active.ContactSongTime+.045?"接触":"收势";
            snapshot.BufferedAction=Attacks.BufferedKind.HasValue?(Attacks.BufferedKind.Value==RhythmAttackKind.Heavy?"重击":"轻击"):"";
            snapshot.ComboPhrase=LastComboPhrase;snapshot.LastInputOnBeat=lastInputOnBeat;
            snapshot.ActionBeats=active!=null&&active.Kind==RhythmAttackKind.Heavy?2:1;
            snapshot.ContactInSeconds=active==null?-1:Mathf.Max(0,(float)(active.ContactSongTime-Clock.AudioElapsed));
            snapshot.ActionProgress=(float)Attacks.Progress;
            snapshot.Bpm = musicTrack.bpm; snapshot.ElapsedSeconds = (float)Math.Max(0, Clock.AudioElapsed - musicTrack.BeatTime(4));
            snapshot.Finisher = localTime < finisherUntil; hud.Render(snapshot);
        }

        void CreateEnemy(Vector3 position, int index)
        {
            var root = new GameObject("FreeDoll_" + index).transform; root.position = position;
            root.gameObject.layer = 2;
            var e = new FreeEnemy { Root=root,Spawn=position,Body=AddBody(root.gameObject,.26f,1.1f),NextAttackBeat=6+index,MaxHealth=enemyMaxHealth,Health=enemyMaxHealth };
            e.Visual = ActorFactory.CreateDoll(root, false); e.Arm = FindChild(e.Visual, "RightArm"); e.ArmRest = e.Arm.localRotation;
            foreach(var t in e.Visual.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            e.Renderers = e.Visual.GetComponentsInChildren<Renderer>(); e.Colors = new Color[e.Renderers.Length];
            for (int i = 0; i < e.Renderers.Length; i++) e.Colors[i] = e.Renderers[i].sharedMaterial.GetColor("_BaseColor");
            e.Pips = new Renderer[e.MaxHealth];
            var health = new GameObject("FreeDollHealth_"+e.MaxHealth+"HP").transform; health.SetParent(root, false);
            for(int i=0;i<e.Pips.Length;i++)e.Pips[i]=PrimitiveFactory.Create("HP_"+i,PrimitiveType.Cube,health,
                new Vector3((i-(e.Pips.Length-1)*.5f)*.075f,1.3f,0),new Vector3(.06f,.055f,.04f),hpFull).GetComponent<Renderer>();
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
        static Transform FindRigBone(Transform root,params string[] names)
        {
            foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach(var bone in skin.bones)
                {
                    if(bone==null)continue;string key=bone.name;
                    int colon=key.LastIndexOf(':');if(colon>=0)key=key.Substring(colon+1);
                    key=key.Replace("mixamorig","");
                    foreach(string name in names)if(string.Equals(key,name,StringComparison.OrdinalIgnoreCase))return bone;
                }
            return null;
        }

        static AudioClip MakeSwingSound()
        {
            const int rate=44100;var pcm=new float[(int)(rate*.14f)];var random=new System.Random(54);
            for(int i=0;i<pcm.Length;i++){float t=(float)i/rate;float p=t/.14f;pcm[i]=((float)random.NextDouble()*2-1)*Mathf.Sin(p*Mathf.PI)*Mathf.Exp(-p*3)*.13f;}
            var clip=AudioClip.Create("Mallet_ShortAir",pcm.Length,1,rate,false);clip.SetData(pcm,0);return clip;
        }

        static AudioClip MakeHeavyContact()
        {
            const int rate=44100;var pcm=new float[(int)(rate*.25f)];
            for(int i=0;i<pcm.Length;i++){float t=(float)i/rate;pcm[i]=(Mathf.Sin(t*2*Mathf.PI*(72-30*t/.25f))*.6f+Mathf.Sin(t*2*Mathf.PI*330)*.16f)*Mathf.Exp(-t*24)*Mathf.Min(1,t/.003f);}
            var clip=AudioClip.Create("Mallet_HeavyBody",pcm.Length,1,rate,false);clip.SetData(pcm,0);return clip;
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
            ReleaseMouseCapture();
            if (Clock != null) Clock.Beat -= OnBeat;
            foreach (var mat in materials) if (mat != null) Destroy(mat);
            foreach(var clip in new[]{finisherSound,whooshSound,heavyContactSound})if(clip!=null)Destroy(clip);
        }
    }
}
