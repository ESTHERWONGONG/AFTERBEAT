using System;
using System.Collections.Generic;
using MidnightMusicRoom.Core;

internal static class GuidedTests
{
    private static int assertions;
    private static void Check(bool value, string message)
    { assertions++; if (!value) throw new Exception("Guided: " + message); }
    private static void Beat(GameSimulation sim, int beat, PlayerCommand command = PlayerCommand.None)
    { sim.BeginBeat(beat, command); sim.ResolveMidBeat(beat); }
    private static LevelDefinition BC1(bool enemies = true)
    {
        var floor = new HashSet<Cell>();
        int[,] rects = {{0,0,7,5},{2,5,3,1},{0,6,9,6},{9,9,2,3},{11,7,6,6}};
        for (int i = 0; i < rects.GetLength(0); i++)
            for (int x = rects[i,0]; x < rects[i,0] + rects[i,2]; x++)
                for (int z = rects[i,1]; z < rects[i,1] + rects[i,3]; z++) floor.Add(new Cell(x,z));
        var blocked = new List<Cell>();
        for(int z=0;z<4;z++) blocked.Add(new Cell(0,z));
        blocked.Add(new Cell(1,2)); blocked.Add(new Cell(1,3)); blocked.Add(new Cell(16,7));
        for(int x=0;x<5;x++) blocked.Add(new Cell(x,11));
        for(int x=5;x<9;x++) for(int z=6;z<8;z++) blocked.Add(new Cell(x,z));
        return new LevelDefinition(floor, blocked, new Cell(3,1), new Cell(15,12), enemies ? new[] {
            new EnemySpawn(new Cell(6,10), EnemyKind.Approach), new EnemySpawn(new Cell(14,10), EnemyKind.Sweeper)
        } : null);
    }
    private static GameSimulation Game(bool enemies = true)
    { return new GameSimulation(BC1(enemies), null, GuidedRouteRules.CreateBC1()); }
    private static void RouteAndTurns()
    {
        var sim = Game(false);
        Check(sim.GuidedRoute.Route.Count == 24 && sim.RouteIndex == 0, "BC1 needs 24 landing points");
        Check(sim.RouteFacing == new Cell(0,1), "Initial heading is not north");
        Check(sim.GetRouteCommand(-1) == PlayerCommand.None, "Backed before start");
        int moved = 0, safe = 0;
        sim.EventRaised += e => { if(e.Kind == SimulationEventKind.PlayerMoved) moved++; };
        for(int beat=0;beat<60 && sim.State == RunState.Running;beat++)
        {
            sim.BeginBeat(beat);
            Cell before = sim.PlayerCell;
            if(sim.IsTurnSafe)
            {
                safe++;
                Check(!sim.TryPlayerAction(PlayerCommand.Jump,beat), "Jump accepted during safe camera beat");
                Check(!sim.TryPlayerAction(sim.GetRouteCommand(1),beat), "Move accepted during safe camera beat");
                Check(sim.PlayerCell == before, "Safety moved the logical anchor");
            }
            else sim.TryPlayerAction(sim.GetRouteCommand(1),beat);
            sim.ResolveMidBeat(beat);
        }
        Check(sim.State == RunState.Won && sim.PlayerCell == new Cell(15,12), "Empty guided route did not finish");
        Check(moved == 23 && sim.TurnCount == 2 && safe == 2, "Not exactly 23 moves and two complete safe beats");
        Check(sim.RouteFacing == new Cell(0,1), "Exit heading changed");
        Check(sim.GetRouteCommand(1) == PlayerCommand.None, "Advanced beyond exit");
    }
    private static void RouteConfinementAndReverse()
    {
        var sim = Game(false);
        Beat(sim,0,PlayerCommand.East);
        Check(sim.PlayerCell == new Cell(3,1), "Off-route walkable tile accepted at first index");
        Check(sim.LastActionBeat == 0, "Off-route bump failed to consume action");
        Check(!sim.TryPlayerAction(PlayerCommand.North,0), "Off-route bump allowed a second action");
        int beat=1;
        while(sim.RouteIndex < 9) Beat(sim,beat++,sim.GetRouteCommand(1));
        Check(sim.TurnCount == 1 && sim.RouteFacing == new Cell(1,0), "First turn did not face east");
        Beat(sim,beat++,sim.GetRouteCommand(-1));
        Check(sim.RouteIndex == 9, "Backstep bypassed safety");
        Beat(sim,beat++,sim.GetRouteCommand(-1));
        Check(sim.RouteIndex == 8 && sim.TurnCount == 2 && sim.RouteFacing == new Cell(0,1), "Reverse boundary did not restore north");
        int reverseIndex=sim.RouteIndex;
        Beat(sim,beat++,sim.GetRouteCommand(-1));
        Check(sim.RouteIndex == reverseIndex, "Reverse turn had no safe beat");
        Beat(sim,beat++,sim.GetRouteCommand(-1));
        Check(sim.RouteIndex == 7, "Could not resume backpedalling");
        sim.Reset();
        Check(sim.RouteIndex == 0 && sim.TurnCount == 0 && !sim.IsTurnSafe && sim.TurnSafeThroughBeat == -1,
            "Reset left route/camera state behind");
    }
    private static void GatesAndPreview()
    {
        var sim=Game();
        for(int i=0;i<20;i++) Beat(sim,i);
        Check(!sim.IsEnemyReleased(0) && !sim.IsEnemyReleased(1), "Enemies activated before route gates");
        Check(sim.Enemies[0].Cell == new Cell(6,10) && sim.Enemies[0].Phase == EnemyPhase.Dormant, "Hidden approach moved");
        int beat=20;
        while(sim.RouteIndex<9) Beat(sim,beat++,sim.GetRouteCommand(1));
        Beat(sim,beat++);
        Check(sim.ObservationBeatsRemaining == 0, "Observation consumed turn safety");
        for(int remaining=4;remaining>=1;remaining--)
        {
            Beat(sim,beat++);
            Check(sim.EnemyObservationBeatsRemaining(0) == remaining, "Preview did not provide four complete beats");
            Check(!sim.IsEnemyReleased(0) && sim.Enemies[0].Phase == EnemyPhase.Dormant, "Approach activated in preview");
        }
        Beat(sim,beat++);
        Check(sim.IsEnemyReleased(0) && sim.Enemies[0].IsActive, "Approach did not activate after preview");
        Check(!sim.IsEnemyReleased(1), "Second encounter activated with first");
        sim.Reset();
        Check(!sim.IsEnemyReleased(0) && sim.ObservationBeatsRemaining == 0 && sim.Enemies[0].Cell == new Cell(6,10), "Reset retained gate state");

        // A second scenario walks to the waiting doll during preview; it cannot erase the encounter early.
        sim=Game(); beat=0; bool previewAttack=false;
        while(beat<40 && !sim.IsEnemyReleased(0))
        {
            sim.BeginBeat(beat);
            if(sim.IsEnemyReleased(0)) break;
            if(!sim.IsTurnSafe)
            {
                EnemyState target=sim.GetEnemyAt(sim.PlayerCell+GameSimulation.DirectionFor(sim.GetRouteCommand(1)));
                if(target!=null && !sim.IsEnemyReleased(target.Id)) previewAttack=true;
                sim.TryPlayerAction(sim.GetRouteCommand(1),beat);
            }
            sim.ResolveMidBeat(beat++);
        }
        Check(previewAttack && sim.Enemies[0].Health == 2, "Preview enemy took damage before release");
    }
    private static void LeashAndTelegraph()
    {
        var sim=Game(); int beat=0;
        while(beat<40 && !sim.IsEnemyReleased(0))
        { sim.BeginBeat(beat); if(!sim.IsTurnSafe) sim.TryPlayerAction(sim.GetRouteCommand(1),beat); sim.ResolveMidBeat(beat++); }
        // Retreat all the way to the safe entrance without killing the approaching doll.
        for(int n=0;n<50;n++)
        {
            Beat(sim,beat++,sim.GetRouteCommand(-1));
            Check(sim.GuidedRoute.IndexOf(sim.Enemies[0].Cell)>=5, "Approach pursued into entrance outside leash");
        }
        Check(sim.RouteIndex == 0 && sim.Enemies[0].Cell == sim.GuidedRoute.Route[5], "Leash did not stop at middle-room boundary");

        var route=new[]{new Cell(0,0),new Cell(0,1),new Cell(0,2),new Cell(0,3)};
        var level=new LevelDefinition(route,null,route[0],route[3],new[]{new EnemySpawn(route[2],EnemyKind.Sweeper)});
        var rules=new GuidedRouteRules(route,observationBeats:0);
        sim=new GameSimulation(level,null,rules);
        Beat(sim,0); Check(sim.Enemies[0].Phase == EnemyPhase.Telegraph && sim.PlayerHealth == 10,"Guided warning missing");
        Beat(sim,1); Check(sim.Enemies[0].Phase == EnemyPhase.Telegraph && sim.PlayerHealth == 10,"Second warning beat missing");
        Beat(sim,2,PlayerCommand.Jump); Check(sim.Enemies[0].Phase == EnemyPhase.Sweeping && sim.PlayerHealth == 10,"Two-beat warning did not lead to dodge");
        Beat(sim,3); Check(sim.Enemies[0].Phase == EnemyPhase.Recovering,"Recovery missing");
        Beat(sim,4); Beat(sim,5); Beat(sim,6);
        Check(sim.PlayerHealth==8,"Guided standing player did not take exact sweep damage");
    }
    private static void TurnRearmsAttack()
    {
        var route=new[]{new Cell(0,0),new Cell(1,0),new Cell(1,1),new Cell(1,2),new Cell(1,3)};
        var level=new LevelDefinition(route,null,route[0],route[4],new[]{new EnemySpawn(route[3],EnemyKind.Sweeper)});
        var sim=new GameSimulation(level,null,new GuidedRouteRules(route,observationBeats:0));
        Beat(sim,0,sim.GetRouteCommand(1));
        Beat(sim,1); // safe turn
        Beat(sim,2,sim.GetRouteCommand(1)); // first warning, step into adjacent cell
        Beat(sim,3,sim.GetRouteCommand(-1)); // second warning, retreat to the corner
        sim.BeginBeat(4); // sweep advances before late retreat input
        Check(sim.Enemies[0].Phase == EnemyPhase.Sweeping,"Turn test did not reach active sweep");
        Check(sim.TryPlayerAction(sim.GetRouteCommand(-1),4),"Reverse cross-corner retreat rejected");
        Check(sim.IsTurnSafe && sim.RouteFacing == new Cell(1,0),"Reverse turn did not mark safety");
        sim.ResolveMidBeat(4); int hp=sim.PlayerHealth;
        Check(hp==10,"Late turn did not cancel same-beat sweep damage");
        Beat(sim,5,PlayerCommand.Jump);
        Check(sim.PlayerHealth == hp,"Damage during safety beat");
        Check(sim.Enemies[0].Phase == EnemyPhase.Telegraph,"Active attack was not rearmed for visible warning");
        Beat(sim,6); Check(sim.Enemies[0].Phase == EnemyPhase.Telegraph,"Attack resumed immediately after turn");
        Beat(sim,7); Check(sim.Enemies[0].Phase == EnemyPhase.Telegraph,"Second full warning after turn missing");
    }
    private static void FullPlayAndFailure()
    {
        var sim=Game(); int moves=0,attacks=0,dodges=0,beat=0;
        sim.EventRaised+=e=>{if(e.Kind==SimulationEventKind.PlayerMoved)moves++;if(e.Kind==SimulationEventKind.PlayerAttacked)attacks++;if(e.Kind==SimulationEventKind.DodgeSucceeded)dodges++;};
        for(;beat<100 && sim.State==RunState.Running;beat++)
        {
            sim.BeginBeat(beat);
            if(!sim.IsTurnSafe)
            {
                bool sweep=false;
                foreach(var e in sim.Enemies) if(e.Phase==EnemyPhase.Sweeping && sim.IsSweepThreatened(sim.PlayerCell)) sweep=true;
                sim.TryPlayerAction(sweep?PlayerCommand.Jump:sim.GetRouteCommand(1),beat);
            }
            sim.ResolveMidBeat(beat);
            foreach(var e in sim.Enemies) if(e.IsAlive) Check(e.Cell!=sim.PlayerCell,"Living actor overlap in full guided run");
        }
        Check(sim.State==RunState.Won && sim.PlayerHealth==10,"Guided demonstration did not finish without damage");
        Check(moves==23 && attacks==5 && dodges>=1 && sim.TurnCount==2,"Guided demonstration did not cover planned actions");
        Check(!sim.Enemies[0].IsAlive&&!sim.Enemies[1].IsAlive,"Guided line allowed passing a living blocker");
        Console.WriteLine("Guided demo: "+beat+" gameplay beats + 4 count-in; 23 moves, 5 hits, "+dodges+" dodge(s), 2 safe turns, HP10.");
        sim.Reset(); Check(sim.State==RunState.Running && sim.PlayerHealth==10 && sim.RouteIndex==0 && sim.TurnCount==0,"Reset after guided win failed");

        // Walk to the low-sweep encounter, then deliberately stand still for five hits.
        bool waiting=false;
        for(beat=0;beat<150 && sim.State==RunState.Running;beat++)
        {
            sim.BeginBeat(beat);
            if(sim.RouteIndex>=18) waiting=true;
            if(!waiting&&!sim.IsTurnSafe) sim.TryPlayerAction(sim.GetRouteCommand(1),beat);
            sim.ResolveMidBeat(beat);
        }
        Check(sim.State==RunState.Lost&&sim.PlayerHealth==0,"Standing in guided low sweep did not fail at zero HP");
        sim.Reset();Check(sim.PlayerHealth==10&&!sim.IsEnemyReleased(0)&&!sim.IsEnemyReleased(1),"Failure reset did not restore full guided state");
    }
    private static void InvalidConfiguration()
    {
        bool bad=false;try{new GuidedRouteRules(new[]{new Cell(0,0),new Cell(2,0)});}catch(ArgumentException){bad=true;}
        Check(bad,"Nonadjacent route accepted");
        bad=false;try{new GuidedRouteRules(new[]{new Cell(0,0),new Cell(1,0),new Cell(0,0)});}catch(ArgumentException){bad=true;}
        Check(bad,"Looping duplicate route accepted");
        bad=false;try{new GameSimulation(BC1(false),null,new GuidedRouteRules(new[]{new Cell(3,1),new Cell(3,2)}));}catch(ArgumentException){bad=true;}
        Check(bad,"Route disconnected from exit accepted");
        Check(new GameSimulation().GuidedRoute==null,"Default game changed to guided mode");
    }
    public static void Run()
    {
        RouteAndTurns(); RouteConfinementAndReverse(); GatesAndPreview(); LeashAndTelegraph();
        TurnRearmsAttack(); FullPlayAndFailure(); InvalidConfiguration();
        Console.WriteLine("PASS: 7 guided-route test groups; "+assertions+" assertions.");
    }
}
