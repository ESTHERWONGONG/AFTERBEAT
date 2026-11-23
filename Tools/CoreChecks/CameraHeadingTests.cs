using System;
using System.Collections.Generic;
using MidnightMusicRoom.Core;

internal static class CameraHeadingTests
{
    private static int assertions;
    private static readonly Cell North=new Cell(0,1),East=new Cell(1,0);
    private static void Check(bool condition,string message)
    { assertions++; if(!condition)throw new Exception("Camera heading: "+message); }
    private static void Beat(GameSimulation game,int beat,PlayerCommand command=PlayerCommand.None)
    {game.BeginBeat(beat,command);game.ResolveMidBeat(beat);}
    private static void Act(GameSimulation game,ref int beat,PlayerCommand command)
    {
        for(int n=0;n<10;n++)
        {
            game.BeginBeat(beat);
            bool safe=game.IsTurnSafe;
            if(!safe)game.TryPlayerAction(command,beat);
            game.ResolveMidBeat(beat++);
            if(!safe)return;
        }
        throw new Exception("Camera safety never ended");
    }
    private static GameSimulation Create(bool enemy=false)
    {
        var floor=new HashSet<Cell>();
        int[,] rects={{0,-2,7,7},{2,5,3,1},{0,6,9,6},{9,9,2,3},{11,7,6,6}};
        for(int i=0;i<rects.GetLength(0);i++)
            for(int x=rects[i,0];x<rects[i,0]+rects[i,2];x++)
                for(int z=rects[i,1];z<rects[i,1]+rects[i,3];z++)floor.Add(new Cell(x,z));
        var blocked=new List<Cell>();
        foreach(var rect in new[]{new[]{0,0,1,4},new[]{1,2,1,2},new[]{0,11,5,1},new[]{5,6,4,2},new[]{16,7,1,1}})
            for(int x=rect[0];x<rect[0]+rect[2];x++)
                for(int z=rect[1];z<rect[1]+rect[3];z++)blocked.Add(new Cell(x,z));
        var walls=new List<CellEdge>();
        for(int z=6;z<=9;z++)walls.Add(new CellEdge(new Cell(4,z),new Cell(5,z)));
        var level=new LevelDefinition(floor,blocked,new Cell(3,1),new Cell(15,12),
            enemy?new[]{new EnemySpawn(new Cell(6,10),EnemyKind.Approach)}:null,walls);
        return new GameSimulation(level,null,GuidedRouteRules.CreateBC1Free());
    }
    private static void ReachFirstTurn(GameSimulation game,ref int beat)
    {
        for(int i=0;i<9;i++)Act(game,ref beat,PlayerCommand.North);
        Check(game.PlayerCell==new Cell(3,10)&&game.RouteFacing==East&&game.TurnCount==1,"First forward turn changed");
    }
    private static void MiddleDoorwayBand()
    {
        var game=Create();int beat=0;
        ReachFirstTurn(game,ref beat);
        for(int i=0;i<5;i++)
        {
            Act(game,ref beat,PlayerCommand.South);
            Check(game.PlayerCell==new Cell(3,9)&&game.RouteFacing==East,"A single backstep flipped the view north");
            Check(game.TurnCount==1&&!game.IsTurnSafe,"Doorway backstep inserted an extra safety interruption");
            Check(game.GetRouteCommand(1)==PlayerCommand.East&&game.GetRouteCommand(-1)==PlayerCommand.West,
                "Forward/back input disagreed with retained east view");
            Act(game,ref beat,PlayerCommand.North);
            Check(game.PlayerCell==new Cell(3,10)&&game.RouteFacing==East&&game.TurnCount==1&&!game.IsTurnSafe,
                "Crossing z9/z10 again retriggered a turn");
        }
        Act(game,ref beat,PlayerCommand.South);Act(game,ref beat,PlayerCommand.South);
        Check(game.PlayerCell==new Cell(3,8)&&game.RouteFacing==North&&game.CameraStage==0,"Leaving the doorway did not restore the entrance view");
        Check(game.TurnCount==2&&game.IsTurnSafe,"Actual return to entrance lacked one safety transition");
        Act(game,ref beat,PlayerCommand.North);
        Check(game.PlayerCell==new Cell(3,9)&&game.RouteFacing==North&&game.TurnCount==2&&!game.IsTurnSafe,
            "Approaching the doorway rotated before crossing its entry threshold");
        Act(game,ref beat,PlayerCommand.North);
        Check(game.RouteFacing==East&&game.TurnCount==3&&game.IsTurnSafe,"Re-entering the room did not turn safely");
    }
    private static void FinalHallBand()
    {
        var game=Create();int beat=0;ReachFirstTurn(game,ref beat);
        for(int i=0;i<12;i++)Act(game,ref beat,PlayerCommand.East);
        Check(game.PlayerCell==new Cell(15,10)&&game.RouteFacing==North&&game.TurnCount==2,"Main route no longer has exactly two turns");
        for(int i=0;i<5;i++)
        {
            Act(game,ref beat,PlayerCommand.West);
            Check(game.PlayerCell==new Cell(14,10)&&game.RouteFacing==North&&game.TurnCount==2&&!game.IsTurnSafe,"x14 boundary backstep flipped east");
            Check(game.GetRouteCommand(1)==PlayerCommand.North&&game.GetRouteCommand(-1)==PlayerCommand.South,"Final-hall input basis did not retain north");
            Act(game,ref beat,PlayerCommand.East);
            Check(game.PlayerCell==new Cell(15,10)&&game.RouteFacing==North&&game.TurnCount==2&&!game.IsTurnSafe,"x14/x15 oscillation caused another turn");
        }
        Act(game,ref beat,PlayerCommand.South);
        Act(game,ref beat,PlayerCommand.West);
        Check(game.PlayerCell==new Cell(14,9)&&game.RouteFacing==North&&game.TurnCount==2,"The x14/z9 corner of the hold band was unstable");
        Act(game,ref beat,PlayerCommand.North);Act(game,ref beat,PlayerCommand.West);
        Check(game.PlayerCell==new Cell(13,10)&&game.RouteFacing==East&&game.TurnCount==3&&game.IsTurnSafe,
            "Retreating to x13 did not restore east safely");
        Act(game,ref beat,PlayerCommand.East);
        Check(game.RouteFacing==East&&game.TurnCount==3&&!game.IsTurnSafe,"x14 re-entry rotated too early");
        Act(game,ref beat,PlayerCommand.East);
        Check(game.RouteFacing==North&&game.TurnCount==4&&game.IsTurnSafe,"x15 re-entry did not restore north");
        Act(game,ref beat,PlayerCommand.South);Act(game,ref beat,PlayerCommand.South);
        Check(game.PlayerCell==new Cell(15,8)&&game.RouteFacing==East&&game.TurnCount==5&&game.IsTurnSafe,
            "Leaving the final hall through z8 did not restore east safely");
        Act(game,ref beat,PlayerCommand.North);
        Check(game.RouteFacing==East&&game.TurnCount==5&&!game.IsTurnSafe,"z9 re-entry rotated too early");
        Act(game,ref beat,PlayerCommand.North);
        Check(game.RouteFacing==North&&game.TurnCount==6&&game.IsTurnSafe,"z10 re-entry did not rotate");
    }
    private static void AttacksDoNotChangeInputBasis()
    {
        var game=Create(true);int beat=0;ReachFirstTurn(game,ref beat);
        Act(game,ref beat,PlayerCommand.South);
        for(int i=0;i<40&&(!game.Enemies[0].IsActive||game.Enemies[0].Cell.ManhattanDistance(game.PlayerCell)!=1);i++)
            Beat(game,beat++);
        Check(game.Enemies[0].IsActive&&game.Enemies[0].Cell==new Cell(3,10),"Approach fixture did not arrive from north around the wall");
        Act(game,ref beat,PlayerCommand.North);
        Check(game.PlayerCell==new Cell(3,9)&&game.Enemies[0].Health==1&&game.Facing==North,"Expected an in-place north-facing attack");
        Check(game.RouteFacing==East&&game.TurnCount==1,"Facing a target changed the retained camera direction");
        Check(game.GetRouteCommand(1)==PlayerCommand.East&&game.GetRouteCommand(-1)==PlayerCommand.West,
            "Movement input followed attack facing instead of the camera basis");
        Act(game,ref beat,PlayerCommand.Jump);
        Check(game.IsDodging&&game.RouteFacing==East&&game.TurnCount==1,"Dodge action changed camera heading");
    }
    private static void BlockedActionsAndReset()
    {
        var game=Create();int beat=0;
        for(int i=0;i<7;i++)Act(game,ref beat,PlayerCommand.North);
        Act(game,ref beat,PlayerCommand.East);Act(game,ref beat,PlayerCommand.East);
        Check(game.PlayerCell==new Cell(4,8)&&game.RouteFacing==North&&game.TurnCount==0,
            "Bumping the partition changed camera stage");
        Act(game,ref beat,PlayerCommand.North);Act(game,ref beat,PlayerCommand.North);
        Check(game.PlayerCell==new Cell(4,10)&&game.RouteFacing==East&&game.IsTurnSafe,"Alternate route did not enter the camera room");
        Act(game,ref beat,PlayerCommand.North);
        Check(game.PlayerCell==new Cell(4,10)&&game.RouteFacing==East&&game.Facing==North&&game.TurnCount==1,
            "Bumping the cabinet changed camera or let the player cross blocked furniture");
        Check(game.GetRouteCommand(1)==PlayerCommand.East,"Blocked input corrupted the forward basis");
        game.Reset();
        Check(game.PlayerCell==new Cell(3,1)&&game.RouteFacing==North&&game.CameraStage==0,"Reset kept previous camera stage");
        Check(game.TurnCount==0&&!game.IsTurnSafe&&game.TurnSafeThroughBeat==-1&&game.GetRouteCommand(1)==PlayerCommand.North,
            "Reset retained safety or a rotated input basis");
        ReachFirstTurn(game,ref beat);
        Check(game.CameraStage==1&&game.TurnCount==1,"Fresh run did not establish a new camera stage");
    }
    public static void Run()
    {
        MiddleDoorwayBand();FinalHallBand();AttacksDoNotChangeInputBasis();BlockedActionsAndReset();
        Console.WriteLine("PASS: 4 camera-heading hysteresis test groups; "+assertions+" assertions.");
    }
}
