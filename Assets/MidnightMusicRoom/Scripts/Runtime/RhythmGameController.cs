using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    public class RhythmGameController : MonoBehaviour
    {
        [Header("Replaceable foundation assets")]
        public MusicTrack musicTrack;
        public CameraProfile cameraProfile;
        public LevelLayout levelLayout;
        public TMP_FontAsset font;
        public bool useClockyardEnvironment;
        [Header("First person guided comparison")]
        public bool firstPersonMode;
        public bool rearFollowMode;
        public bool UsesStagedCamera => firstPersonMode||rearFollowMode;
        [Header("Scene progression")]
        public bool isTutorial;
        public bool autoStartOnLoad;
        public string nextScene="";
        public string stageTitle="";
        public int TutorialDirectionMask { get; private set; }
        public bool TutorialAttackComplete { get; private set; }
        public bool TutorialDodgeComplete { get; private set; }
        public bool TutorialForwardComplete { get; private set; }
        public bool TutorialBackwardComplete { get; private set; }
        public int TutorialRelativeDirectionMask { get; private set; }
        public bool TutorialComplete => (rearFollowMode?TutorialRelativeDirectionMask==15:firstPersonMode ? TutorialForwardComplete&&TutorialBackwardComplete : TutorialDirectionMask==15)&&TutorialAttackComplete&&TutorialDodgeComplete;
        [Min(.5f)] public float cellSize=1.2f;
        public GameSimulation Simulation { get; private set; }
        public BeatClock Clock { get; private set; }
        public FixedCameraRig CameraRig { get; private set; }
        public FirstPersonCameraRig FirstPersonRig { get; private set; }
        public RearFollowCameraRig RearFollowRig { get; private set; }
        public Camera ActiveCamera => rearFollowMode?RearFollowRig.OutputCamera:firstPersonMode?FirstPersonRig.OutputCamera:CameraRig.OutputCamera;
        public bool IsViewTurning => rearFollowMode?RearFollowRig.IsTurning:firstPersonMode&&FirstPersonRig.IsTurning;
        public Transform GroundAnchor { get; private set; }
        public bool HasStarted { get; private set; }
        public bool Paused { get; private set; }
        public bool DebugGrid { get; private set; }
        public string Feedback { get; private set; }="";
        GameHud hud;
        RhythmAudio audioSystem;
        FloorPulse floorPulse;
        Transform actorRoot,gridRoot;
        Actor player;
        readonly Dictionary<int,Actor> enemies=new Dictionary<int,Actor>();
        readonly Dictionary<int,PlayerCommand> queued=new Dictionary<int,PlayerCommand>();
        readonly List<LineRenderer> warnings=new List<LineRenderer>();
        Material warningMaterial;
        Material healthFull,healthEmpty;
        double feedbackUntil;
        float pausedAt;
        Cell viewFacing;
        float turnAt=-1;
        int wallKnocks;
        readonly HudSnapshot snapshot=new HudSnapshot();

        void Awake()
        {
            Application.runInBackground=true;
            if(musicTrack==null) musicTrack=ScriptableObject.CreateInstance<MusicTrack>();
            if(cameraProfile==null) cameraProfile=ScriptableObject.CreateInstance<CameraProfile>();
            if(!musicTrack.Validate(out string error)) throw new System.InvalidOperationException(error);
            Simulation=new GameSimulation(levelLayout!=null?levelLayout.CreateDefinition():null,
                guidedRoute:rearFollowMode?GuidedRouteRules.CreateBC1Free():firstPersonMode?GuidedRouteRules.CreateBC1():null);
            Simulation.EventRaised+=OnSimulationEvent;
            var env=useClockyardEnvironment?ClockyardEnvironment.BuildLevel(Simulation.Level,cellSize):UsesStagedCamera?SceneEnvironment.BuildFirstPerson(Simulation.Level,cellSize):
                levelLayout!=null&&!levelLayout.usePrototypeDecor?SceneEnvironment.BuildGeneric(Simulation.Level,cellSize):SceneEnvironment.Build(cellSize);
            floorPulse=env.GetComponent<FloorPulse>();
            if(rearFollowMode){var guidance=env.transform.Find("Route_InlaidFootfalls");if(guidance!=null)guidance.gameObject.SetActive(false);}
            warningMaterial=PrimitiveFactory.Material("LowSweepWarning",Palette.Warning,1.0f);
            healthFull=PrimitiveFactory.Material("EnemyHealth_Filled",Palette.Accent,.5f);
            healthEmpty=PrimitiveFactory.Material("EnemyHealth_Empty",Palette.Shadow);
            actorRoot=new GameObject("Actors_ReplaceVisualChildrenTomorrow").transform;
            GroundAnchor=new GameObject("PlayerGroundAnchor_NoJump_NoYaw").transform;
            GroundAnchor.position=World(Simulation.PlayerCell);
            if(rearFollowMode)
            {
                RearFollowRig=new GameObject("CameraRig_RearFollow_Independent").AddComponent<RearFollowCameraRig>();
                RearFollowRig.distance=cameraProfile.rearDistance;RearFollowRig.height=cameraProfile.rearHeight;
                RearFollowRig.lookAhead=cameraProfile.rearLookAhead;RearFollowRig.lookHeight=cameraProfile.rearLookHeight;
                RearFollowRig.positionSmoothTime=cameraProfile.rearPositionSmoothTime;
                RearFollowRig.lateralSmoothTime=cameraProfile.rearLateralSmoothTime;
                RearFollowRig.motionPredictionTime=cameraProfile.rearMotionPredictionTime;
                RearFollowRig.collisionRecoveryTime=cameraProfile.rearCollisionRecoveryTime;
                RearFollowRig.fieldOfView=cameraProfile.rearFieldOfView;RearFollowRig.Initialize(GroundAnchor,cellSize);
                viewFacing=Simulation.RouteFacing;RearFollowRig.ResetView(viewFacing);
            }
            else if(firstPersonMode)
            {
                FirstPersonRig=new GameObject("CameraRig_FirstPerson_Independent").AddComponent<FirstPersonCameraRig>();
                FirstPersonRig.Initialize(GroundAnchor,cellSize);
                FirstPersonRig.eyeHeight=cameraProfile.firstPersonEyeHeight;
                FirstPersonRig.fieldOfView=cameraProfile.firstPersonFieldOfView;
                FirstPersonRig.downwardPitch=cameraProfile.firstPersonDownwardPitch;
                FirstPersonRig.jumpEyeRise=cameraProfile.firstPersonJumpEyeRise;
                FirstPersonRig.OutputCamera.fieldOfView=cameraProfile.firstPersonFieldOfView;
                viewFacing=Simulation.RouteFacing;FirstPersonRig.ResetView(viewFacing);
            }
            else
            {
                CameraRig=new GameObject("CameraRig_Independent").AddComponent<FixedCameraRig>();
                CameraRig.Initialize(GroundAnchor,cameraProfile);
                var occlusion=CameraRig.gameObject.AddComponent<CameraWallOcclusion>();
                occlusion.camera=CameraRig.OutputCamera;occlusion.target=GroundAnchor;
            }
            audioSystem=gameObject.AddComponent<RhythmAudio>();audioSystem.Initialize();
            audioSystem.PrepareTrack(musicTrack);
            Clock=new BeatClock();Clock.Beat+=OnBeat;Clock.MidBeat+=OnMidBeat;
            if(useClockyardEnvironment)env.GetComponent<ClockyardBeatRig>().Bind(Clock,ActiveCamera);
            hud=GameHud.Create(font);
            hud.StartRequested=StartRun;hud.RestartRequested=ContinueOrRestart;hud.PauseRequested=TogglePause;
            CreateActors();CreateDebugGrid();RenderHud();
            if(autoStartOnLoad)StartRun();
        }
        public Vector3 World(Cell p){return new Vector3(p.X*cellSize,0,p.Z*cellSize);}
        void CreateActors()
        {
            if(player!=null && enemies.Count==Simulation.Enemies.Count)
            {
                player.ResetPose(World(Simulation.PlayerCell));
                foreach(var e in Simulation.Enemies){enemies[e.Id].ResetPose(World(e.Cell));enemies[e.Id].SetHealth(e.Health,healthFull,healthEmpty);}
                GroundAnchor.position=World(Simulation.PlayerCell);return;
            }
            foreach(Transform child in actorRoot) Destroy(child.gameObject);
            enemies.Clear();
            player=CreateActor("Girl_GridRoot",World(Simulation.PlayerCell),false,false);
            if(firstPersonMode)player.visual.gameObject.SetActive(false);
            else if(!rearFollowMode)CameraRig.GetComponent<CameraWallOcclusion>().target=player.root;
            if(rearFollowMode)
            {
                RearFollowRig.ignoredRoot=player.root;
                var occlusion=RearFollowRig.gameObject.AddComponent<CameraWallOcclusion>();
                occlusion.camera=RearFollowRig.OutputCamera;occlusion.target=player.root;
                occlusion.includeFurniture=true;occlusion.neighboringWallSpan=0;
            }
            foreach(var e in Simulation.Enemies)
            {
                var a=CreateActor("Doll_"+e.Id,World(e.Cell),true,e.Kind==EnemyKind.Sweeper);
                a.healthRoot=new GameObject("EnemyHealth").transform;a.healthRoot.SetParent(a.root,false);
                a.healthRoot.localPosition=Vector3.up*(rearFollowMode?1.28f*a.baseScale.x+.1f:firstPersonMode?1.26f:1.55f);
                a.healthPips=new Renderer[e.MaxHealth];
                for(int i=0;i<e.MaxHealth;i++)a.healthPips[i]=PrimitiveFactory.Create("HP_"+i,PrimitiveType.Cube,a.healthRoot,new Vector3((i-(e.MaxHealth-1)*.5f)*.18f,0,0),new Vector3(.14f,.06f,.08f),healthFull).GetComponent<Renderer>();
                enemies[e.Id]=a;
            }
            GroundAnchor.position=World(Simulation.PlayerCell);
        }
        Actor CreateActor(string name,Vector3 position,bool doll,bool sweeper)
        {
            var root=new GameObject(name).transform;root.SetParent(actorRoot);root.position=position;
            var visual=doll?ActorFactory.CreateDoll(root,sweeper):ActorFactory.CreateGirl(root);
            var actor=new Actor{root=root,visual=visual,from=position,to=position,start=-100,duration=.4f,hammer=FindChild(visual,"HammerPivot"),sweep=FindChild(visual,"SweepPivot"),telegraphArm=doll?FindChild(visual,"LeftArm"):null};
            actor.pose=visual.GetComponent<Xiami04PoseDriver>();
            if(rearFollowMode&&doll){actor.baseScale=Vector3.one*(sweeper?1.5f:1.3f);visual.localScale=actor.baseScale;}
            actor.renderers=visual.GetComponentsInChildren<Renderer>();actor.colors=new Color[actor.renderers.Length];
            for(int i=0;i<actor.renderers.Length;i++)actor.colors[i]=actor.renderers[i].sharedMaterial.GetColor("_BaseColor");
            return actor;
        }
        static Transform FindChild(Transform root,string name)
        {
            foreach(var t in root.GetComponentsInChildren<Transform>()) if(t.name==name)return t;
            return null;
        }
        public void StartRun()
        {
            if(HasStarted)return;
            HasStarted=true;Paused=false;queued.Clear();
            double origin=AudioSettings.dspTime+.25;
            Clock.Start(musicTrack,origin);audioSystem.StartTrack(musicTrack,origin);
            SetFeedback("跟着四拍灯，准备出发");
        }
        public void RestartRun()
        {
            if(Paused) TogglePause();
            TutorialDirectionMask=0;TutorialAttackComplete=TutorialDodgeComplete=false;
            TutorialForwardComplete=TutorialBackwardComplete=false;
            TutorialRelativeDirectionMask=0;
            Simulation.Reset();HasStarted=false;queued.Clear();CreateActors();ClearWarnings();StartRun();
            turnAt=-1;
            wallKnocks=0;
            if(firstPersonMode){viewFacing=Simulation.RouteFacing;FirstPersonRig.ResetView(viewFacing);}
            if(rearFollowMode){viewFacing=Simulation.RouteFacing;RearFollowRig.ResetView(viewFacing);}
            floorPulse.ResetPattern();
        }
        public void ContinueOrRestart()
        {
            if(isTutorial&&Simulation.State==RunState.Won&&!string.IsNullOrEmpty(nextScene))
                UnityEngine.SceneManagement.SceneManager.LoadScene(nextScene);
            else RestartRun();
        }
        public void TogglePause()
        {
            if(!HasStarted || Simulation.State!=RunState.Running)return;
            Paused=!Paused;
            if(Paused) pausedAt=Time.unscaledTime;
            else
            {
                float gap=Time.unscaledTime-pausedAt; player.ShiftTime(gap);
                foreach(var a in enemies.Values) a.ShiftTime(gap);
                if(turnAt>=0)turnAt+=gap;
            }
            if(firstPersonMode)FirstPersonRig.SetPaused(Paused);
            if(rearFollowMode)RearFollowRig.SetPaused(Paused);
            Clock.SetPaused(Paused);audioSystem.Pause(Paused);queued.Clear();
        }
        void Update()
        {
            var k=CanReadKeyboard()?Keyboard.current:null;
            if(k!=null)
            {
                if(k.rKey.wasPressedThisFrame)RestartRun();
                else if(k.enterKey.wasPressedThisFrame)
                {if(!HasStarted)StartRun();else if(isTutorial&&Simulation.State==RunState.Won)ContinueOrRestart();}
                if(k.escapeKey.wasPressedThisFrame)TogglePause();
                if(k.f1Key.wasPressedThisFrame){DebugGrid=!DebugGrid;gridRoot.gameObject.SetActive(DebugGrid);}
            }
            if(HasStarted&&!Paused)
            {
                Clock.Tick();
                if(k!=null&&Simulation.State==RunState.Running)
                {
                    PlayerCommand c=PlayerCommand.None;
                    if(k.spaceKey.wasPressedThisFrame)c=PlayerCommand.Jump;
                    else if(k.wKey.wasPressedThisFrame||k.upArrowKey.wasPressedThisFrame)c=rearFollowMode?CameraRelativeCommand(1,0):firstPersonMode?Simulation.GetRouteCommand(1):PlayerCommand.North;
                    else if(k.sKey.wasPressedThisFrame||k.downArrowKey.wasPressedThisFrame)c=rearFollowMode?CameraRelativeCommand(-1,0):firstPersonMode?Simulation.GetRouteCommand(-1):PlayerCommand.South;
                    else if(!firstPersonMode&&(k.aKey.wasPressedThisFrame||k.leftArrowKey.wasPressedThisFrame))c=rearFollowMode?CameraRelativeCommand(0,-1):PlayerCommand.West;
                    else if(!firstPersonMode&&(k.dKey.wasPressedThisFrame||k.rightArrowKey.wasPressedThisFrame))c=rearFollowMode?CameraRelativeCommand(0,1):PlayerCommand.East;
                    if(c!=PlayerCommand.None)SubmitCommand(c);
                }
            }
            if(!Paused) AnimateActors();
            RenderHud();
        }
        public bool SubmitCommand(PlayerCommand command)
        {
            if(!HasStarted||Paused||Simulation.State!=RunState.Running)return false;
            if(BlockTutorialExit(command))return false;
            int beat=Clock.NearestBeat(out double error);
            if(beat<4||System.Math.Abs(error)>musicTrack.timingWindowSeconds){SetFeedback("稍等拍点 · 看四拍灯");return false;}
            int gameBeat=beat-4;
            if(UsesStagedCamera&&(gameBeat<=Simulation.TurnSafeThroughBeat||IsViewTurning||turnAt>=0))
            {SetFeedback("转角安全拍 · 音乐继续");return false;}
            if(beat>Clock.CurrentBeat)
            {
                if(queued.ContainsKey(gameBeat)){SetFeedback("每拍只做一个动作");return false;}
                queued[gameBeat]=command; return true;
            }
            bool accepted=Simulation.TryPlayerAction(command,gameBeat);
            if(!accepted)SetFeedback("每拍只做一个动作");
            return accepted;
        }
        public bool SubmitRelative(int step){return SubmitCommand(Simulation.GetRouteCommand(step));}
        public PlayerCommand CameraRelativeCommand(int forward,int right)
        {
            Cell facing=Simulation.RouteFacing;
            Cell direction=new Cell(facing.X*forward+facing.Z*right,facing.Z*forward-facing.X*right);
            if(direction.X>0)return PlayerCommand.East;if(direction.X<0)return PlayerCommand.West;
            if(direction.Z>0)return PlayerCommand.North;if(direction.Z<0)return PlayerCommand.South;
            return PlayerCommand.None;
        }
        public bool SubmitCameraRelative(int forward,int right){return SubmitCommand(CameraRelativeCommand(forward,right));}
        bool BlockTutorialExit(PlayerCommand command)
        {
            if(!isTutorial||TutorialComplete||command==PlayerCommand.None||command==PlayerCommand.Jump)return false;
            if(UsesStagedCamera&&!TutorialDodgeComplete)
            {
                var target=Simulation.GetEnemyAt(Simulation.PlayerCell+GameSimulation.DirectionFor(command));
                if(target!=null&&target.Kind==EnemyKind.Sweeper&&target.Health<=Simulation.PlayerAttackDamage)
                {SetFeedback("先在低扫拍大跳一次，再补最后一槌");return true;}
            }
            if(Simulation.PlayerCell+GameSimulation.DirectionFor(command)!=Simulation.Level.Exit)return false;
            SetFeedback(firstPersonMode?"先完成前进、后退、挥槌击败和大跳躲避":"先完成四向移动、挥槌击败和大跳躲避");return true;
        }
        static bool CanReadKeyboard()
        {
            if(!Application.isFocused)return false;
#if UNITY_EDITOR
            var window=UnityEditor.EditorWindow.focusedWindow;
            return window!=null&&window.GetType().Name=="GameView";
#else
            return true;
#endif
        }
        void OnBeat(int beat)
        {
            floorPulse.SetBeat(beat,1,beat%4==0);
            if(beat<4)return;
            int gameBeat=beat-4;
            PlayerCommand command;
            queued.TryGetValue(gameBeat,out command);queued.Remove(gameBeat);
            if(BlockTutorialExit(command))command=PlayerCommand.None;
            Simulation.BeginBeat(gameBeat,command);UpdateWarnings();
            if(UsesStagedCamera&&Simulation.PlayerCell.Z>=8&&Simulation.TurnCount==0&&wallKnocks<2)
            {audioSystem.KnockAt(World(new Cell(6,10)));wallKnocks++;SetFeedback("墙后传来木敲 · 先听见，再看见");}
            var near=new List<Transform>();
            foreach(var e in Simulation.Enemies)if(e.IsActive&&e.Cell.ManhattanDistance(Simulation.PlayerCell)<=3)near.Add(enemies[e.Id].root);
            if(!UsesStagedCamera)CameraRig.GetComponent<CameraWallOcclusion>().additionalTargets=near.ToArray();
            if(UsesStagedCamera&&Simulation.IsTurnSafe)SetFeedback("转角安全拍 · 音乐继续");
        }
        void OnMidBeat(int beat){if(beat>=4){Simulation.ResolveMidBeat(beat-4);UpdateWarnings();}}
        void OnSimulationEvent(SimulationEvent e)
        {
            float duration=(float)musicTrack.Interval(System.Math.Max(0,e.Beat+4))*.70f;
            switch(e.Kind)
            {
                case SimulationEventKind.PlayerMoved:
                    Cell moved=e.To-e.From;
                    TutorialDirectionMask|=moved.Z>0?1:moved.Z<0?2:moved.X<0?4:8;
                    if(rearFollowMode)
                    {
                        int forward=moved.X*viewFacing.X+moved.Z*viewFacing.Z;
                        int right=moved.X*viewFacing.Z-moved.Z*viewFacing.X;
                        TutorialRelativeDirectionMask|=forward>0?1:forward<0?2:right<0?4:8;
                    }
                    if(UsesStagedCamera)
                    {
                        if(firstPersonMode)
                        {
                            int delta=Simulation.GuidedRoute.IndexOf(e.To)-Simulation.GuidedRoute.IndexOf(e.From);
                            if(delta>0)TutorialForwardComplete=true;else TutorialBackwardComplete=true;
                        }
                        if(viewFacing!=Simulation.RouteFacing){viewFacing=Simulation.RouteFacing;turnAt=Time.unscaledTime+duration*(rearFollowMode ? .55f : 1f);}
                    }
                    player.Move(World(e.To),duration,.24f); Face(player,rearFollowMode?Simulation.RouteFacing:Simulation.Facing);SetFeedback("踩拍");break;
                case SimulationEventKind.PlayerAttacked:
                    if(firstPersonMode)FirstPersonRig.Attack();
                    if(rearFollowMode)RearFollowRig.Attack();
                    player.attackStart=Time.unscaledTime;Face(player,Simulation.Facing);audioSystem.Hit();SetFeedback("挥槌命中");break;
                case SimulationEventKind.PlayerJumped:
                    if(firstPersonMode)FirstPersonRig.Jump(duration*1.14f);
                    if(rearFollowMode)RearFollowRig.Jump(duration*1.14f);
                    player.Move(World(e.To),duration*1.14f,1.0f);audioSystem.Jump();SetFeedback("大跳 · 躲避低扫");break;
                case SimulationEventKind.PlayerBlocked:SetFeedback(UsesStagedCamera&&Simulation.ObservationBeatsRemaining>0?"先看清布偶 · 观察拍结束再交手":firstPersonMode?"沿落脚点前后行动":"前方有墙或家具");break;
                case SimulationEventKind.EnemyMoved:
                    enemies[e.ActorId].Move(World(e.To),duration,.13f);Face(enemies[e.ActorId],e.To-e.From);break;
                case SimulationEventKind.EnemyTelegraphed:Face(enemies[e.ActorId],e.To-e.From);SetFeedback(UsesStagedCamera?"布偶抬手 · 两拍预告后低扫":"布偶抬手 · 下一拍低扫");break;
                case SimulationEventKind.EnemyDefeated:
                    if(Simulation.Enemies[e.EnemyId].Kind==EnemyKind.Approach)TutorialAttackComplete=true;
                    enemies[e.EnemyId].defeatStart=Time.unscaledTime;break;
                case SimulationEventKind.EnemyDamaged:
                    var hurtEnemy=enemies[e.EnemyId];hurtEnemy.hurtStart=Time.unscaledTime;
                    hurtEnemy.SetHealth(Simulation.Enemies[e.EnemyId].Health,healthFull,healthEmpty);break;
                case SimulationEventKind.PlayerHurt:
                    if(firstPersonMode)FirstPersonRig.Hurt();
                    if(rearFollowMode)RearFollowRig.Hurt();
                    player.hurtStart=Time.unscaledTime;SetFeedback("受到低扫伤害 · 剩余 "+Simulation.PlayerHealth+" 血");break;
                case SimulationEventKind.EnemySwept:enemies[e.ActorId].sweepStart=Time.unscaledTime;SetFeedback("低扫！");break;
                case SimulationEventKind.DodgeSucceeded:TutorialDodgeComplete=true;SetFeedback("躲避成功");break;
                case SimulationEventKind.Won:audioSystem.Win();SetFeedback("找到出口");break;
                case SimulationEventKind.Lost:audioSystem.Lose();SetFeedback("被低扫击中");break;
            }
        }
        void Face(Actor a,Cell direction){if(direction.X!=0||direction.Z!=0)a.root.rotation=Quaternion.LookRotation(new Vector3(direction.X,0,direction.Z));}
        void AnimateActors()
        {
            player.Tick();foreach(var a in enemies.Values)a.Tick();
            GroundAnchor.position=new Vector3(UsesStagedCamera?player.root.position.x:Mathf.Max(cameraProfile.minimumGroundX,player.root.position.x),0,player.root.position.z);
            if(rearFollowMode&&Time.unscaledTime-player.attackStart>.36f)Face(player,Simulation.RouteFacing);
            if(UsesStagedCamera&&turnAt>=0&&Time.unscaledTime>=turnAt)
            {
                float seconds=rearFollowMode?Mathf.Min(cameraProfile.rearTurnDuration,(float)musicTrack.Interval(Mathf.Max(0,Clock.CurrentBeat))*1.1f):Mathf.Min(.45f,(float)musicTrack.Interval(Mathf.Max(0,Clock.CurrentBeat))*.72f);
                if(rearFollowMode)
                {
                    // Finish before the next actionable beat's EARLY input window, including
                    // late corner inputs, variable beat maps and the frame that starts the turn.
                    double deadline=musicTrack.BeatTime(Simulation.TurnSafeThroughBeat+5)-musicTrack.timingWindowSeconds;
                    seconds=Mathf.Min(seconds,Mathf.Max(.05f,(float)(deadline-Clock.AudioElapsed)-.05f));
                }
                if(rearFollowMode)RearFollowRig.SetFacing(viewFacing,false,seconds);else FirstPersonRig.SetFacing(viewFacing,false,seconds);
                turnAt=-1;
            }
            foreach(var e in Simulation.Enemies)
                if(e.IsAlive)
                {
                    var a=enemies[e.Id];
                    if(UsesStagedCamera)Face(a,Simulation.PlayerCell-e.Cell);
                    if(UsesStagedCamera&&a.healthRoot!=null)
                    {
                        Vector3 toward=a.root.position-ActiveCamera.transform.position;toward.y=0;
                        if(toward.sqrMagnitude>.001f)a.healthRoot.rotation=Quaternion.LookRotation(toward);
                    }
                    if(e.Phase==EnemyPhase.Telegraph)a.visual.localRotation=Quaternion.Euler(-10,0,Mathf.Sin(Time.unscaledTime*24)*5);
                    else a.visual.localRotation=Quaternion.identity;
                    if(UsesStagedCamera&&a.telegraphArm!=null)
                        a.telegraphArm.localRotation=Quaternion.Euler(0,0,e.Phase==EnemyPhase.Telegraph?-125:-30);
                }
        }
        void SetFeedback(string message){Feedback=message;feedbackUntil=Time.unscaledTime+1.5;}
        void RenderHud()
        {
            snapshot.Mode=!HasStarted?"Ready":Paused?"Paused":Clock.CurrentBeat<4?"CountIn":Simulation.State.ToString();
            snapshot.BeatIndex=HasStarted?Clock.CurrentBeat-4:0;snapshot.BeatPhase=Clock.Phase;snapshot.Bpm=musicTrack.bpm;
            snapshot.Feedback=Time.unscaledTime<feedbackUntil?Feedback:"";
            if(UsesStagedCamera)
                foreach(var e in Simulation.Enemies)
                    if(e.IsAlive&&e.Phase==EnemyPhase.Telegraph)
                        snapshot.Feedback="低扫还有 "+Mathf.Max(1,2-(Simulation.CurrentBeat-e.PhaseStartedBeat))+" 拍 · 准备空格大跳";
                    else if(e.IsAlive&&e.Phase==EnemyPhase.Sweeping)snapshot.Feedback="现在大跳！";
            int defeated=0;foreach(var e in Simulation.Enemies)if(!e.IsAlive)defeated++;
            snapshot.DefeatedCount=defeated;snapshot.EnemyCount=Simulation.Enemies.Count;
            snapshot.ElapsedSeconds=Mathf.Max(0,(float)(Clock.AudioElapsed-musicTrack.BeatTime(4)));
            snapshot.DebugGrid=DebugGrid;snapshot.TimingWindowMs=musicTrack.timingWindowSeconds*1000;
            snapshot.Health=Simulation.PlayerHealth;snapshot.MaxHealth=Simulation.PlayerMaxHealth;
            snapshot.StageTitle=stageTitle;
            snapshot.FirstPerson=firstPersonMode;
            snapshot.RearFollow=rearFollowMode;
            snapshot.PrimaryButtonText=isTutorial&&Simulation.State==RunState.Won?"进入关卡1  /  Enter":"";
            snapshot.GoalOverride=isTutorial?TutorialGoal():UsesStagedCamera?FirstPersonGoal():"";
            hud.Render(snapshot);
        }
        string FirstPersonGoal()
        {
            if(Simulation.IsTurnSafe||turnAt>=0||IsViewTurning)return "安全转向\n<size=19>转角自动对齐，音乐继续</size>";
            if(Simulation.ObservationBeatsRemaining>0)return "先看清布偶\n<size=19>安全观察 "+Simulation.ObservationBeatsRemaining+" 拍</size>";
            foreach(var e in Simulation.Enemies)
                if(e.IsAlive&&e.Phase==EnemyPhase.Telegraph)
                    return "低扫预告\n<size=19>还有 "+Mathf.Max(1,2-(Simulation.CurrentBeat-e.PhaseStartedBeat))+" 拍，准备空格</size>";
            if(rearFollowMode)return "找到暖光出口\n<size=19>WASD四向踩拍 · 可战斗或绕行</size>";
            if(Simulation.RouteIndex<9)return "先听见，再看见\n<size=19>沿落脚点前后踩拍</size>";
            foreach(var e in Simulation.Enemies)
                if(e.IsAlive&&e.Kind==EnemyKind.Approach)return "前方布偶挡路\n<size=19>W：原地挥槌　S：后退</size>";
            foreach(var e in Simulation.Enemies)
                if(e.IsAlive&&e.Kind==EnemyKind.Sweeper)return "穿过排练间\n<size=19>抬手预告后，空格大跳</size>";
            return "这一小节即将走完\n<size=19>走向暖光出口</size>";
        }
        string TutorialGoal()
        {
            if(rearFollowMode)
            {
                if(TutorialRelativeDirectionMask!=15)
                {
                    int n=0;for(int i=0;i<4;i++)if((TutorialRelativeDirectionMask&(1<<i))!=0)n++;
                    return "教学：前后左右踩拍\n<size=19>W / S / A / D 已移动 "+n+"/4</size>";
                }
                if(Simulation.IsTurnSafe||Simulation.ObservationBeatsRemaining>0)return FirstPersonGoal();
                if(!TutorialAttackComplete)return "教学：朝布偶挥槌\n<size=19>向相邻布偶的方向按键，原地攻击</size>";
                if(!TutorialDodgeComplete)return "教学：大跳躲低扫\n<size=19>两拍预告后，在低扫拍按空格</size>";
                return "教学完成\n<size=19>走到出口，进入关卡1</size>";
            }
            if(firstPersonMode)
            {
                if(!TutorialForwardComplete)return "教学：向前踩拍\n<size=19>按 W / ↑，每拍一步</size>";
                if(!TutorialBackwardComplete)return "教学：后退一步\n<size=19>按 S / ↓，随后继续前进</size>";
                if(Simulation.IsTurnSafe||Simulation.ObservationBeatsRemaining>0)return FirstPersonGoal();
                if(!TutorialAttackComplete)return "教学：正面挥槌\n<size=19>相邻有布偶，再按 W 原地攻击</size>";
                if(!TutorialDodgeComplete)return "教学：大跳躲低扫\n<size=19>两拍预告后，低扫拍按空格</size>";
                return "教学完成\n<size=19>走到出口，进入关卡1</size>";
            }
            if(TutorialDirectionMask!=15)
            {
                int n=0;for(int i=0;i<4;i++)if((TutorialDirectionMask&(1<<i))!=0)n++;
                return "教学：四向踩拍\n<size=19>已练习方向 "+n+"/4</size>";
            }
            if(!TutorialAttackComplete)return "教学：朝布偶挥槌\n<size=19>连续踩拍击败普通布偶</size>";
            if(!TutorialDodgeComplete)return "教学：躲避低扫\n<size=19>预告后下一拍按空格</size>";
            return "教学完成\n<size=19>找到出口，进入关卡1</size>";
        }
        void CreateDebugGrid()
        {
            gridRoot=new GameObject("DebugGrid_F1_Only").transform;
            var mat=PrimitiveFactory.Material("DebugGridMaterial",Palette.Cool,.6f);
            foreach(var cell in Simulation.Level.FootprintCells)
            {
                var p=World(cell);float r=cellSize*.48f;
                MakeLine("Grid "+cell,gridRoot,new[]{p+new Vector3(-r,.025f,-r),p+new Vector3(-r,.025f,r),p+new Vector3(r,.025f,r),p+new Vector3(r,.025f,-r),p+new Vector3(-r,.025f,-r)},mat,.012f);
            }
            gridRoot.gameObject.SetActive(false);
        }
        void ClearWarnings(){foreach(var line in warnings)if(line!=null)Destroy(line.gameObject);warnings.Clear();}
        void UpdateWarnings()
        {
            ClearWarnings();
            var mat=warningMaterial;
            foreach(var enemy in Simulation.Enemies)
            {
                if(!enemy.IsAlive||(enemy.Phase!=EnemyPhase.Telegraph&&enemy.Phase!=EnemyPhase.Sweeping))continue;
                var previous=enemy.Cell;
                for(int i=1;i<=2;i++)
                {
                    var cell=new Cell(enemy.Cell.X+enemy.Facing.X*i,enemy.Cell.Z+enemy.Facing.Z*i);
                    if(!Simulation.Level.CanTraverse(previous,cell))break;
                    previous=cell;
                    Vector3 p=World(cell);float r=cellSize*.42f;
                    warnings.Add(MakeLine("LowSweep_Telegraph",actorRoot,new[]{p+new Vector3(-r,.04f,-r),p+new Vector3(-r,.04f,r),p+new Vector3(r,.04f,r),p+new Vector3(r,.04f,-r),p+new Vector3(-r,.04f,-r)},mat,.05f));
                }
            }
        }
        static LineRenderer MakeLine(string name,Transform parent,Vector3[] points,Material mat,float width)
        {
            var go=new GameObject(name);go.transform.SetParent(parent);var line=go.AddComponent<LineRenderer>();
            line.sharedMaterial=mat;line.useWorldSpace=true;line.positionCount=points.Length;line.SetPositions(points);line.startWidth=line.endWidth=width;return line;
        }
        class Actor
        {
            public Transform root,visual,hammer,sweep,telegraphArm;public Vector3 from,to;public float start,duration,height;
            public Xiami04PoseDriver pose;
            public Vector3 baseScale=Vector3.one;
            public Transform healthRoot;public Renderer[] healthPips,renderers;public Color[] colors;
            MaterialPropertyBlock flash=new MaterialPropertyBlock();bool wasHurt;
            public float hurtStart=-100;
            public float attackStart=-100,defeatStart=-100,sweepStart=-100;
            public void ShiftTime(float gap){start+=gap;attackStart+=gap;if(defeatStart>0)defeatStart+=gap;sweepStart+=gap;hurtStart+=gap;}
            public void SetHealth(int hp,Material full,Material empty){if(healthPips!=null)for(int i=0;i<healthPips.Length;i++)healthPips[i].sharedMaterial=i<hp?full:empty;}
            public void ResetPose(Vector3 p){root.position=p;root.rotation=Quaternion.identity;visual.localPosition=Vector3.zero;visual.localRotation=Quaternion.identity;visual.localScale=baseScale;from=to=p;start=attackStart=defeatStart=sweepStart=hurtStart=-100;height=0;if(healthRoot!=null)healthRoot.gameObject.SetActive(true);}
            public void Move(Vector3 target,float seconds,float hop){from=root.position;to=target;start=Time.unscaledTime;duration=seconds;height=hop;}
            public void Tick()
            {
                float p=Mathf.Clamp01((Time.unscaledTime-start)/duration);
                root.position=Vector3.Lerp(from,to,Mathf.SmoothStep(0,1,p));
                float y=p<1?Mathf.Sin(p*Mathf.PI)*height:Mathf.Sin(Time.unscaledTime*3)*.012f;
                visual.localPosition=new Vector3(0,y,0);
                if(pose!=null)pose.EvaluatePose(p,p<1,Time.unscaledTime-attackStart,Time.unscaledTime-hurtStart);
                if(hammer!=null){float a=(Time.unscaledTime-attackStart)/.32f;hammer.localRotation=Quaternion.Euler(a>0&&a<1?-Mathf.Sin(a*Mathf.PI)*110:0,0,0);}
                if(sweep!=null){float s=(Time.unscaledTime-sweepStart)/.25f;sweep.localRotation=Quaternion.Euler(0,s>0&&s<1?Mathf.Sin(s*Mathf.PI)*140:0,0);}
                if(healthRoot!=null)healthRoot.rotation=Quaternion.identity;
                bool hurt=Time.unscaledTime-hurtStart<.35f;
                if(hurt||wasHurt)
                    for(int i=0;i<renderers.Length;i++)
                    {flash.Clear();if(hurt)flash.SetColor("_BaseColor",Color.Lerp(colors[i],Palette.Warning,Mathf.Abs(Mathf.Sin((Time.unscaledTime-hurtStart)*30))*.85f));renderers[i].SetPropertyBlock(flash);}
                wasHurt=hurt;
                if(defeatStart>0){float d=Mathf.Clamp01((Time.unscaledTime-defeatStart)/.3f);visual.localScale=baseScale*(1-d);if(healthRoot!=null)healthRoot.gameObject.SetActive(false);}
            }
        }
    }
}
