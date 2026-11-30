using System.Collections.Generic;
using MidnightMusicRoom.Core;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        public LevelLayout connectedClockyard;
        public enum ClockyardSection { EntranceBattle, LampCloister, Chapel, SideExit }
        public ClockyardSection Section { get; private set; }
        public bool ConnectedRoute => linkedMap;
        public int RunEnemyCount => EntranceTutorialConfigured ? (ConnectedRoute ? 4 : 1) :
            ConnectedRoute ? TotalEnemies + MappedWaveSize(false) + MappedWaveSize(true) : TotalEnemies;
        public int TutorialEnemyCount => EntranceTutorialConfigured ? 1 : TotalEnemies;
        public int PreBossEnemyCount => TutorialEnemyCount + MappedWaveSize(false);
        int MappedWaveSize(bool chapel) => Mathf.Min(TotalEnemies, chapel ? 1 : 2);
        public Vector3 SideExit => MapPoint(19,14.48f)+ClockyardBossHallLayout.ExitShift;
        public bool FirstDoorOpen => entryDoor != null && entryDoor.Open;
        public bool ChapelDoorOpen => chapelDoor != null && chapelDoor.Open;
        public bool FinalDoorOpen => sideDoor != null && sideDoor.Open;
        public static readonly Vector3 ClockyardOrigin = new Vector3(-3.6f,.36f,16.2f);
        const float ChoirCell=1.2f;
        GameObject linkedMap;
        ClockyardBeatRig firstBeatRig, secondBeatRig;
        FloorPulse linkedPulse;
        StageDoor entryDoor,chapelDoor,sideDoor;

        public static Vector3 MapPoint(float x,float z) => ClockyardOrigin+ClockyardRouteGeometry.ExpandLocal(new Vector3(x*ChoirCell,0,z*ChoirCell),ChoirCell);

        sealed class StageDoor
        {
            readonly Transform left,right;
            readonly GameObject barrier;
            readonly Renderer seam;
            float swing;
            public bool Open {get; private set;}
            public StageDoor(Transform assembly,GameObject blocker)
            {
                left=assembly.Find("DoorLeft_HingePivot");right=assembly.Find("DoorRight_HingePivot");
                seam=assembly.Find("FreeExit_WarmGoal").GetComponent<Renderer>();
                barrier=blocker;
            }
            public void Update(bool open,float dt)
            {
                Open=open;barrier.SetActive(!open);seam.enabled=!open;
                swing=dt<0?(open?1:0):Mathf.MoveTowards(swing,open?1:0,dt*2.6f);
                float a=85*Mathf.SmoothStep(0,1,swing);
                if(left)left.localRotation=Quaternion.Euler(0,-a,0);
                if(right)right.localRotation=Quaternion.Euler(0,a,0);
            }
        }

        void BuildConnectedClockyard(GameObject first)
        {
            firstBeatRig=first.GetComponent<ClockyardBeatRig>();
            if(!connectedClockyard)return;
            var definition=connectedClockyard.CreateDefinition();
            linkedMap=ClockyardEnvironment.BuildLevel(definition,ChoirCell,true);
            linkedMap.transform.position=ClockyardOrigin;
            InitializeBeatStairRoute();
            // Keep the cloister's northern bell as the single fixed landmark of this continuous level.
            var arenaBell=first.transform.Find("04_DistantScenery_NoCollision/02_FarBellTower_FixedWorld");
            if(arenaBell)arenaBell.gameObject.SetActive(false);
            linkedMap.AddComponent<ClockyardRouteEmitters>().Initialize(this);
            secondBeatRig=linkedMap.GetComponent<ClockyardBeatRig>();
            linkedPulse=linkedMap.GetComponent<FloorPulse>();
            var props=linkedMap.transform.Find("02_ReplaceableProps");
            entryDoor=new StageDoor(first.transform.Find("02_ReplaceableProps/06_WarmExit"),
                first.transform.Find("01_StaticArchitecture/FreeNorthBoundary_Run").gameObject);
            var middle=props.Find("04_ThresholdDoors");
            var last=props.Find("06_SideDoors");
            chapelDoor=new StageDoor(middle,DoorStop(middle,3.62f));
            sideDoor=new StageDoor(last,DoorStop(last,2.35f));
            BuildApproachRamp(linkedMap.transform);
            var outerStep=GameObject.CreatePrimitive(PrimitiveType.Cube);
            outerStep.name="06_ExitLanding";outerStep.transform.SetParent(linkedMap.transform,false);
            outerStep.transform.localPosition=ClockyardRouteGeometry.ExpandLocal(new Vector3(19*ChoirCell,-.11f,14.71f*ChoirCell),ChoirCell)+ClockyardBossHallLayout.ExitShift;
            outerStep.transform.localScale=new Vector3(1.22f,.22f,.65f);
            outerStep.GetComponent<Renderer>().sharedMaterial=linkedMap.transform.Find("01_StaticArchitecture/StoneFloor").GetComponent<Renderer>().sharedMaterial;
            var endRail=GameObject.CreatePrimitive(PrimitiveType.Cube);
            endRail.name="06_ExitLanding_Parapet";endRail.transform.SetParent(linkedMap.transform,false);
            endRail.transform.localPosition=ClockyardRouteGeometry.ExpandLocal(new Vector3(19*ChoirCell,.40f,15.02f*ChoirCell),ChoirCell)+ClockyardBossHallLayout.ExitShift;
            endRail.transform.localScale=new Vector3(1.28f,.8f,.12f);
            endRail.GetComponent<Renderer>().sharedMaterial=outerStep.GetComponent<Renderer>().sharedMaterial;
            ResetCampaign();
            Physics.SyncTransforms();
        }

        static GameObject DoorStop(Transform doors,float width)
        {
            var stop=new GameObject("ClosedDoorCollision",typeof(BoxCollider));
            stop.transform.SetParent(doors,false);
            var col=stop.GetComponent<BoxCollider>(); col.center=Vector3.up*1.6f;col.size=new Vector3(width,3.2f,.23f);
            return stop;
        }

        static void BuildApproachRamp(Transform map)
        {
            var v=new[]{new Vector3(-1.18f,-.28f,11.85f),new Vector3(1.18f,-.28f,11.85f),
                new Vector3(-1.18f,0,11.85f),new Vector3(1.18f,0,11.85f),
                new Vector3(-1.18f,-.28f,13.38f),new Vector3(1.18f,-.28f,13.38f),
                new Vector3(-1.18f,.36f,13.38f),new Vector3(1.18f,.36f,13.38f)};
            var mesh=new Mesh{name="ThresholdRampStone"};
            mesh.vertices=v;
            mesh.triangles=new[]{2,6,7,2,7,3,0,2,3,0,3,1,4,7,6,4,5,7,0,4,6,0,6,2,1,3,7,1,7,5,0,1,5,0,5,4};
            var uv=new Vector2[v.Length];
            for(int i=0;i<v.Length;i++)uv[i]=new Vector2(v[i].x,v[i].z)/2.4f;
            mesh.uv=uv;mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            var ramp=new GameObject("StairThreshold_ContinuousRamp",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
            ramp.transform.SetParent(map,true);
            ramp.GetComponent<MeshFilter>().sharedMesh=mesh;ramp.GetComponent<MeshCollider>().sharedMesh=mesh;
            var slate=map.Find("01_StaticArchitecture/StoneFloor").GetComponent<MeshRenderer>().sharedMaterial;
            ramp.GetComponent<MeshRenderer>().sharedMaterial=slate;
            // Stone stair cheeks flank a continuous, shallow ramp. Character motion uses the sloping surface.
            for(int side=-1;side<=1;side+=2)
                for(int i=0;i<4;i++)
                {
                    float h=.12f+i*.09f;
                    var stair=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    stair.name="StoneStairCheek";stair.transform.SetParent(map,true);
                    stair.transform.position=new Vector3(side*1.22f,h*.5f,12.05f+i*.38f);
                    stair.transform.localScale=new Vector3(.30f,h,.39f);
                    stair.GetComponent<MeshRenderer>().sharedMaterial=slate;
                }
        }

        void ResetCampaign()
        {
            ResetTutorialTransition(); ResetBossEntryTransition();ResetBeatStairRoute(); ResetDoorInteraction();
            Section=ClockyardSection.EntranceBattle;
            if(!linkedMap)return;
            entryDoor.Update(false,-1);chapelDoor.Update(false,-1);sideDoor.Update(false,-1);
            linkedPulse.ResetPattern();
        }

        // Keep the camera at the floor instead of following the girl's airborne hit/animation poses.
        float RouteGroundHeight(Vector3 p)
        {
            if(TryBeatStairCameraFloor(p,out float stairFloor))return stairFloor;
            // Keep normal rear framing down F, smoothing only the stair tread height.
            float descendStart=ClockyardOrigin.x+ClockyardRouteGeometry.StairStartCell*ChoirCell;
            float descendEnd=ClockyardOrigin.x+ClockyardRouteGeometry.StairEndCell*ChoirCell;
            if(linkedMap&&p.x>=descendStart&&p.x<=descendEnd&&p.z>=51.3f&&p.z<=55.5f)
                return DescendingCameraFloor(p.x);
            // Short downward cast chooses the surface beneath the current feet, never an upper floor/ceiling.
            if(Physics.Raycast(p+Vector3.up*.28f,Vector3.down,out var hit,1.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.normal.y>.55f)
                return hit.point.y;
            if(!linkedMap)return 0;
            float entry=Mathf.InverseLerp(11.85f,13.38f,p.z)*ClockyardOrigin.y;
            return entry+ClockyardRouteGeometry.FloorHeight(p.x-ClockyardOrigin.x,ChoirCell);
        }

        void ArmMappedWave(bool chapel)
        {
            if (ArmTutorialRouteWave(chapel)) return;
            var slots=new List<Vector3?>(enemies.Count);
            int waveSize=MappedWaveSize(chapel);
            for(int i=0;i<enemies.Count;i++)
            {
                var e=enemies[i];
                // With one or two actors configured the last available puppet can still guard the chapel.
                bool selected=chapel ? i>=enemies.Count-waveSize : i<waveSize;
                e.Health=selected?e.MaxHealth:0;e.Telegraphing=false;e.ResolveBeat=-1;
                e.SwingAt=e.HurtAt=e.DefeatedAt=-100;e.StaggerUntil=-100;e.ResetPush();e.DefeatDelay=0;
                e.HeavyReaction=e.UppercutReaction=false;e.Slam.Reset();e.BossStartedAt=-100;
                e.PuppetMotion?.ResetMotion();e.GuardIdle?.StopAndRestore();
                e.NextAttackBeat=Clock.CurrentBeat+3;
                e.Warning.enabled=false;SetEnemyHealth(e);
                slots.Add(!selected?(Vector3?)null:chapel?MapPoint(16,10):ClockyardBeatStairRoute.GuardPoint(i==0));
            }
            var trigger=chapel?new Bounds(MapPoint(11.7f,10),new Vector3(3.0f,3,5.4f)):
                ClockyardBeatStairRoute.ArenaTrigger;
            var arena=chapel?ClockyardBossHallLayout.FightBounds:
                ClockyardBeatStairRoute.ArenaBounds;
            encounter.SetMappedWave(trigger,arena,slots);
            Physics.SyncTransforms();
        }

        void TickConnectedRoute()
        {
            if(!linkedMap)return;
            if(TryBeginBossEntryTransition()||BossEntryTransitionActive)return;
            float dt=Mathf.Min(.10f,Time.unscaledDeltaTime);
            var p=PlayerPosition;
            bool cleared=ExitReady;
            // The first gate opens only after a completed, in-range SPACE hold.
            // The existing transition still owns its animation and music handoff.
            entryDoor.Update(Section!=ClockyardSection.EntranceBattle || (cleared && TutorialTransitionComplete),dt);
            if(Section==ClockyardSection.EntranceBattle && cleared && TutorialTransitionComplete && p.z>=12.70f)
            {
                Section=ClockyardSection.LampCloister;ArmMappedWave(false);cleared=false;
                CaptureFirstDoorCheckpoint();
                Feedback="Candlelit cloister · follow the bells toward the forecourt";
                GameplayEvent?.Invoke("CloisterEntered");
            }
            bool approachCleared=Section==ClockyardSection.LampCloister && cleared;
            if(approachCleared&&ClockyardRouteGeometry.StairCheckpointBounds.Contains(p)) CaptureUpperLandingCheckpoint(ClockyardRouteGeometry.StairCheckpointWorld);
            chapelDoor.Update((approachCleared && chapelDoorRequested)||Section>=ClockyardSection.Chapel,dt);
            if(approachCleared && BossEntryTransitionComplete && p.x>MapPoint(10.62f,0).x && p.z>MapPoint(0,8.2f).z && Mathf.Abs(p.y-MapPoint(11.7f,10).y)<1.1f)
            {
                Section=ClockyardSection.Chapel;ArmMappedWave(true);cleared=false;
                Feedback="Chapel · the Conductor descends";
                GameplayEvent?.Invoke("ChapelEntered");
            }
            if(Section==ClockyardSection.Chapel && cleared && finalDoorRequested)
            {
                Section=ClockyardSection.SideExit;Feedback="The side door is open · step into the candlelight";
                GameplayEvent?.Invoke("SideDoorOpened");
            }
            sideDoor.Update(Section==ClockyardSection.SideExit,dt);
        }

        bool RouteGoalReached()
        {
            if(!linkedMap)return ExitReady && Vector3.Distance(PlayerRoot.position,exit)<.95f;
            return Section==ClockyardSection.SideExit && FinalDoorOpen && PlayerPosition.z>=MapPoint(0,14.43f).z+ClockyardBossHallLayout.ExitDeltaZ && Vector3.Distance(PlayerPosition,SideExit)<.68f;
        }

        string RouteObjective(string original)
        {
            if(!linkedMap)return original;
            switch(Section)
            {
                case ClockyardSection.EntranceBattle: return ExitReady?(FirstDoorOpen?"Climb the stone ramp":"Hold SPACE at the first gate"):original;
                case ClockyardSection.LampCloister: return !encounter.Triggered?"Bell cloister · follow the walls to the forecourt":
                    ExitReady?"Cross the open church doorway":"Forecourt · defeat the guards";
                case ClockyardSection.Chapel: return "Chapel · defeat the Conductor";
                default: return "Courtyard exit · step into the warm light";
            }
        }
    }
}
