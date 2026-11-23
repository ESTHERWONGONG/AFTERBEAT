using System;
using System.Collections.Generic;
using MidnightMusicRoom.Core;

internal static class RearFollowTests
{
    private static int assertions;
    private static void Check(bool condition, string message)
    { assertions++; if (!condition) throw new Exception("Rear follow: " + message); }
    private static void Beat(GameSimulation sim, int beat, PlayerCommand command = PlayerCommand.None)
    { sim.BeginBeat(beat, command); sim.ResolveMidBeat(beat); }
    private static void Act(GameSimulation sim, ref int beat, PlayerCommand command)
    {
        do
        {
            sim.BeginBeat(beat);
            bool safe = sim.IsTurnSafe;
            if (!safe) sim.TryPlayerAction(command, beat);
            sim.ResolveMidBeat(beat++);
            if (!safe) return;
        } while (beat < 300);
        throw new Exception("Safe turn did not finish");
    }
    private static LevelDefinition BC1(bool enemies = true)
    {
        var cells = new HashSet<Cell>();
        int[,] rects = {{0,0,7,5},{2,5,3,1},{0,6,9,6},{9,9,2,3},{11,7,6,6}};
        for (int i=0;i<rects.GetLength(0);i++)
            for (int x=rects[i,0];x<rects[i,0]+rects[i,2];x++)
                for (int z=rects[i,1];z<rects[i,1]+rects[i,3];z++) cells.Add(new Cell(x,z));
        var blocked = new List<Cell>();
        for (int z=0;z<4;z++) blocked.Add(new Cell(0,z));
        blocked.Add(new Cell(1,2));blocked.Add(new Cell(1,3));blocked.Add(new Cell(16,7));
        for (int x=0;x<5;x++) blocked.Add(new Cell(x,11));
        for (int x=5;x<9;x++) for (int z=6;z<8;z++) blocked.Add(new Cell(x,z));
        var barriers = new List<CellEdge>();
        for (int z=6;z<=9;z++) barriers.Add(new CellEdge(new Cell(4,z),new Cell(5,z)));
        return new LevelDefinition(cells,blocked,new Cell(3,1),new Cell(15,12),enemies?new[]{
            new EnemySpawn(new Cell(6,10),EnemyKind.Approach),new EnemySpawn(new Cell(14,10),EnemyKind.Sweeper)
        }:null,barriers);
    }
    private static GameSimulation Free(bool enemies = true)
    { return new GameSimulation(BC1(enemies),null,GuidedRouteRules.CreateBC1Free()); }

    private static void EdgesAndTraversal()
    {
        Cell a=new Cell(0,0),b=new Cell(1,0),c=new Cell(0,1),d=new Cell(1,1);
        var barriers=new List<CellEdge>{new CellEdge(a,b),new CellEdge(b,a)};
        var level=new LevelDefinition(new[]{a,b,c,d},null,a,d,barriers:barriers);
        Check(level.Barriers.Count==1,"Reverse duplicate barrier was not deduplicated");
        Check(!level.CanTraverse(a,b)&&!level.CanTraverse(b,a),"Barrier only blocked one direction");
        Check(level.CanTraverse(a,c)&&level.CanTraverse(c,d),"Open route around barrier was lost");
        Check(!level.CanTraverse(a,d),"Diagonal traversal was accepted");
        barriers.Clear();Check(!level.CanTraverse(a,b),"Caller mutation removed an immutable barrier");
        bool invalid=false;try{new CellEdge(a,d);}catch(ArgumentException){invalid=true;}
        Check(invalid,"Nonadjacent edge accepted");
        invalid=false;try{new LevelDefinition(new[]{a,b},null,a,b,barriers:new[]{default(CellEdge)});}catch(ArgumentException){invalid=true;}
        Check(invalid,"Default zero-length edge accepted");
        var withEnemy=new LevelDefinition(new[]{a,b,c,d},null,a,d,new[]{new EnemySpawn(b,EnemyKind.Approach)},new[]{new CellEdge(a,b)});
        var sim=new GameSimulation(withEnemy);int hits=0;
        sim.EventRaised+=e=>{if(e.Kind==SimulationEventKind.PlayerAttacked)hits++;};
        Beat(sim,0,PlayerCommand.East);
        Check(hits==0&&sim.Enemies[0].Health==2&&sim.PlayerCell==a,"Player hit enemy through an edge wall");
        Check(sim.LastActionBeat==0,"Wall bump did not consume its beat");
        Check(sim.Enemies[0].Cell==d,"Approach stayed at a blocked adjacent cell instead of walking around wall");
        invalid=false;
        try{new GameSimulation(new LevelDefinition(new[]{a,b},null,a,b,barriers:new[]{new CellEdge(a,b)}),null,new GuidedRouteRules(new[]{a,b}));}
        catch(ArgumentException){invalid=true;}
        Check(invalid,"A restricted route through an edge wall was accepted");
    }
    private static void FourWayMovement()
    {
        var sim=Free(false);int beat=0;
        Act(sim,ref beat,PlayerCommand.East);
        Check(sim.PlayerCell==new Cell(4,1)&&sim.RouteIndex==-1,"Free mode still confined player to guide line");
        Check(sim.RouteFacing==new Cell(0,1)&&sim.TurnCount==0,"Entrance strafe rotated the camera");
        Act(sim,ref beat,PlayerCommand.East);
        Check(sim.PlayerCell==new Cell(5,1)&&sim.RouteFacing==new Cell(0,1),"East entrance tiles became a camera turn");
        Act(sim,ref beat,PlayerCommand.West);Act(sim,ref beat,PlayerCommand.West);
        Act(sim,ref beat,PlayerCommand.South);Act(sim,ref beat,PlayerCommand.North);
        Check(sim.PlayerCell==new Cell(3,1),"Four directions did not return to the same grid centre");
        Check(!sim.GuidedRoute.RestrictToRoute&&GuidedRouteRules.CreateBC1().RestrictToRoute,"FP route restriction changed");
        Check(sim.GetRouteCommand(1)==PlayerCommand.North&&sim.GetRouteCommand(-1)==PlayerCommand.South,"Relative helpers failed in free mode");
    }
    private static void PhysicalPartition()
    {
        var sim=Free(false);int beat=0;
        for(int i=0;i<7;i++)Act(sim,ref beat,PlayerCommand.North);
        Act(sim,ref beat,PlayerCommand.East);
        Check(sim.PlayerCell==new Cell(4,8),"Partition fixture did not reach its west side");
        Act(sim,ref beat,PlayerCommand.East);
        Check(sim.PlayerCell==new Cell(4,8),"Four-way movement crossed the new short partition");
        Act(sim,ref beat,PlayerCommand.North);Act(sim,ref beat,PlayerCommand.North);
        Act(sim,ref beat,PlayerCommand.East);
        Check(sim.PlayerCell==new Cell(5,10),"Player could not walk around the real wall end");
        Check(sim.RouteFacing==new Cell(1,0),"Room two did not face east");
    }
    private static void FreeViewTurns()
    {
        var sim=Free(false);int beat=0;
        for(int i=0;i<9;i++)Act(sim,ref beat,PlayerCommand.North);
        Check(sim.PlayerCell==new Cell(3,10)&&sim.RouteFacing==new Cell(1,0)&&sim.IsTurnSafe,"First zone turn missing");
        int before=sim.TurnCount;
        Beat(sim,beat++,PlayerCommand.East);
        Check(sim.PlayerCell==new Cell(3,10)&&sim.TurnCount==before,"Safety failed to stop next-beat movement");
        Act(sim,ref beat,PlayerCommand.East);Act(sim,ref beat,PlayerCommand.South);
        Check(sim.PlayerCell==new Cell(4,9)&&sim.RouteFacing==new Cell(1,0)&&!sim.IsTurnSafe,"Doorway side-step reversed the view inside the hysteresis band");
        Act(sim,ref beat,PlayerCommand.North);
        Check(sim.RouteFacing==new Cell(1,0)&&!sim.IsTurnSafe,"Returning within the doorway band triggered another turn");
        sim.Reset();Check(sim.TurnCount==0&&sim.PlayerCell==sim.Level.Start&&!sim.IsTurnSafe,"Free reset retained turn state");
    }
    private static void ZoneGatesAndPursuit()
    {
        var sim=Free();int beat=0;
        for(int i=0;i<12;i++)Beat(sim,beat++);
        Check(!sim.IsEnemyReleased(0)&&!sim.IsEnemyReleased(1),"Enemies awakened in the safe entrance");
        for(int i=0;i<8;i++)Act(sim,ref beat,PlayerCommand.North);
        Check(sim.PlayerCell==new Cell(3,9),"Could not reach middle gate");
        for(int remaining=4;remaining>=1;remaining--)
        {
            Beat(sim,beat++);
            Check(sim.EnemyObservationBeatsRemaining(0)==remaining&&!sim.IsEnemyReleased(0),"Free encounter did not retain four preview beats");
        }
        Beat(sim,beat++);Check(sim.IsEnemyReleased(0)&&!sim.IsEnemyReleased(1),"First zone released both monsters");
        var traversed=new List<CellEdge>();
        sim.EventRaised+=e=>{if(e.Kind==SimulationEventKind.EnemyMoved)traversed.Add(new CellEdge(e.From,e.To));};
        Act(sim,ref beat,PlayerCommand.South);Act(sim,ref beat,PlayerCommand.East);
        for(int i=0;i<10;i++)Beat(sim,beat++);
        foreach(var edge in traversed)
            Check(sim.Level.CanTraverse(edge.From,edge.To),"BFS pursuit crossed a blocked wall edge");
        Check(sim.Enemies[0].Cell.ManhattanDistance(sim.PlayerCell)==1,"Four-way BFS did not find the route around partition");
        Act(sim,ref beat,PlayerCommand.West);
        for(int i=0;i<7;i++)Act(sim,ref beat,PlayerCommand.South);
        for(int i=0;i<20;i++)
        {
            Beat(sim,beat++);var p=sim.Enemies[0].Cell;
            Check(p.X>=0&&p.X<=8&&p.Z>=6&&p.Z<=11,"Free approach left the rehearsal room");
        }
    }
    private static void SweepCannotCrossWall()
    {
        var cells=new[]{new Cell(0,0),new Cell(1,0),new Cell(2,0),new Cell(0,1),new Cell(1,1),new Cell(2,1)};
        var level=new LevelDefinition(cells,null,cells[0],cells[5],new[]{new EnemySpawn(cells[2],EnemyKind.Sweeper)},
            new[]{new CellEdge(cells[0],cells[1])});
        var sim=new GameSimulation(level);
        for(int beat=0;beat<18;beat++)Beat(sim,beat);
        Check(sim.PlayerHealth==10&&!sim.IsSweepThreatened(sim.PlayerCell),"Low sweep crossed a physical partition");
    }
    private static void ExitWithoutKillGate()
    {
        var sim=Free();int beat=0,moves=0,hits=0;
        sim.EventRaised+=e=>{if(e.Kind==SimulationEventKind.PlayerMoved)moves++;if(e.Kind==SimulationEventKind.PlayerAttacked)hits++;};
        for(int i=0;i<9;i++)Act(sim,ref beat,PlayerCommand.North);
        for(int i=0;i<2;i++)Act(sim,ref beat,PlayerCommand.East);
        Act(sim,ref beat,PlayerCommand.North);
        for(int i=0;i<10;i++)Act(sim,ref beat,PlayerCommand.East);
        Act(sim,ref beat,PlayerCommand.North);
        Check(sim.State==RunState.Won&&sim.PlayerCell==sim.Level.Exit,"Free alternate path did not reach exit");
        Check(moves==23&&hits==0&&sim.Enemies[0].IsAlive&&sim.Enemies[1].IsAlive,"Free exit still required clearing route enemies");
        Check(sim.PlayerHealth==10,"Readable bypass route took unseen damage");
    }
    public static void Run()
    {
        EdgesAndTraversal();FourWayMovement();PhysicalPartition();FreeViewTurns();ZoneGatesAndPursuit();
        SweepCannotCrossWall();ExitWithoutKillGate();
        Console.WriteLine("PASS: 7 rear-follow/free-grid test groups; "+assertions+" assertions.");
    }
}
