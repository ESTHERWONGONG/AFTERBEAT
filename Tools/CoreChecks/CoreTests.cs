using System;
using System.Collections.Generic;
using MidnightMusicRoom.Core;

internal static class CoreTests
{
    private static int assertions;
    private static CombatRules LegacyRules() { return new CombatRules(1, 1, 1, 1, 1); }
    private static void Check(bool value, string message)
    { assertions++; if (!value) throw new Exception(message); }
    private static LevelDefinition Open(Cell start, Cell exit, params EnemySpawn[] enemies)
    {
        var cells = new List<Cell>();
        for (int x = 0; x <= 5; x++) for (int z = 0; z <= 5; z++) cells.Add(new Cell(x,z));
        return new LevelDefinition(cells, null, start, exit, enemies);
    }
    private static void Beat(GameSimulation sim, int beat, PlayerCommand command = PlayerCommand.None)
    { sim.BeginBeat(beat, command); sim.ResolveMidBeat(beat); }
    private static void MovementAndSingleAction()
    {
        var sim = new GameSimulation(Open(new Cell(2,2), new Cell(5,5)));
        Beat(sim, 0, PlayerCommand.North); Check(sim.PlayerCell == new Cell(2,3), "North failed");
        Beat(sim, 1, PlayerCommand.East); Check(sim.PlayerCell == new Cell(3,3), "East failed");
        Beat(sim, 2, PlayerCommand.South); Check(sim.PlayerCell == new Cell(3,2), "South failed");
        sim.BeginBeat(3, PlayerCommand.West);
        Check(sim.PlayerCell == new Cell(2,2), "West failed");
        Check(!sim.TryPlayerAction(PlayerCommand.Jump, 3), "Two actions accepted for one beat");
        Check(!sim.IsDodging, "Ordinary step incorrectly enabled dodge");
        Check(!sim.TryPlayerAction(PlayerCommand.North, 2), "Stale input accepted");
        sim.BeginBeat(4);
        Check(sim.TryPlayerAction(PlayerCommand.Jump, 4), "Late jump rejected before midpoint");
        Check(sim.IsDodging, "Jump did not set dodge");
        sim.ResolveMidBeat(4);
        sim.BeginBeat(5);
        Check(!sim.IsDodging, "Dodge survived into following beat");
        sim.ResolveMidBeat(5);
        Check(!sim.TryPlayerAction(PlayerCommand.North, 5), "Input accepted after midpoint");
        sim.BeginBeat(6);
        Check(!sim.TryPlayerAction((PlayerCommand)999, 6), "Invalid enum accepted");
        Check(sim.TryPlayerAction(PlayerCommand.North, 6), "Invalid enum consumed input slot");
    }
    private static void WallsAndBlockers()
    {
        var sim = new GameSimulation(Open(new Cell(0,0), new Cell(5,5)));
        sim.BeginBeat(0, PlayerCommand.West);
        Check(sim.PlayerCell == new Cell(0,0), "Walked outside footprint");
        Check(sim.LastActionBeat == 0, "Wall bump did not consume action");
        Check(!sim.TryPlayerAction(PlayerCommand.East, 0), "Action after wall bump accepted");
        LevelDefinition level = LevelDefinition.CreatePrototype();
        Check(!level.IsWalkable(new Cell(7,4)), "Inside L wall became walkable");
        Check(level.IsWalkable(new Cell(8,4)), "Corner corridor disconnected");
        Check(!level.IsWalkable(new Cell(2,2)), "Bench is not a logical blocker");
        Check(level.IsInsideFootprint(new Cell(2,2)), "Furniture incorrectly removed floor footprint");
        foreach (EnemySpawn spawn in level.EnemySpawns) Check(level.IsWalkable(spawn.Cell), "Enemy spawn blocked");
    }
    private static void TelegraphJumpAndFailure()
    {
        var level = Open(new Cell(1,1), new Cell(5,5), new EnemySpawn(new Cell(1,3), EnemyKind.Sweeper));
        var sim = new GameSimulation(level, LegacyRules());
        int dodges = 0, sweeps = 0;
        sim.EventRaised += e => { if (e.Kind == SimulationEventKind.DodgeSucceeded) dodges++; if (e.Kind == SimulationEventKind.EnemySwept) sweeps++; };
        Beat(sim, 0);
        Check(sim.Enemies[0].Phase == EnemyPhase.Telegraph, "Full warning beat not entered");
        Check(sweeps == 0 && sim.State == RunState.Running, "Sweep fired during warning");
        sim.BeginBeat(1, PlayerCommand.Jump);
        Check(sim.Enemies[0].Phase == EnemyPhase.Sweeping, "Next beat did not sweep");
        Check(sim.State == RunState.Running, "Hit before midpoint");
        sim.ResolveMidBeat(1); sim.ResolveMidBeat(1);
        Check(dodges == 1 && sweeps == 1, "Jump failed or midpoint resolved twice");
        Check(sim.State == RunState.Running, "Jump did not evade sweep");
        Beat(sim, 2); Check(sim.Enemies[0].Phase == EnemyPhase.Recovering, "Recovery beat absent");
        Beat(sim, 3); Check(sim.Enemies[0].Phase == EnemyPhase.Telegraph, "New warning absent after recovery");
        Beat(sim, 4); Check(sim.State == RunState.Lost, "Standing in low sweep did not fail");
        Cell lossCell = sim.PlayerCell;
        sim.BeginBeat(5, PlayerCommand.North); Check(sim.PlayerCell == lossCell, "Player moved after losing");

        sim.Reset(); Beat(sim, 0); Beat(sim, 1, PlayerCommand.North);
        Check(sim.State == RunState.Lost, "Ordinary jump-step incorrectly dodged low sweep");

        sim.Reset(); Beat(sim, 0); Beat(sim, 1, PlayerCommand.East);
        Check(sim.State == RunState.Running, "Four-direction lane escape should avoid attack line");
    }
    private static void AttackAndCancel()
    {
        var sim = new GameSimulation(Open(new Cell(1,1), new Cell(5,5), new EnemySpawn(new Cell(1,2), EnemyKind.Sweeper)), LegacyRules());
        int attacks = 0, defeated = 0, sweepCount = 0;
        sim.EventRaised += e => { if (e.Kind == SimulationEventKind.PlayerAttacked) attacks++; if (e.Kind == SimulationEventKind.EnemyDefeated) defeated++; if (e.Kind == SimulationEventKind.EnemySwept) sweepCount++; };
        sim.BeginBeat(0, PlayerCommand.North);
        Check(sim.PlayerCell == new Cell(1,1), "Attack moved player into occupied cell");
        Check(!sim.Enemies[0].IsAlive && attacks == 1 && defeated == 1, "One-hit attack failed");
        sim.ResolveMidBeat(0); Beat(sim, 1, PlayerCommand.North);
        Check(sim.PlayerCell == new Cell(1,2), "Defeated enemy left an occupied cell");
        Check(sweepCount == 0 && sim.State == RunState.Running, "Killed enemy still swept");
    }
    private static void EnemyPathAndOccupancy()
    {
        var cells = new List<Cell>();
        for (int x = 0; x <= 5; x++) for (int z = 0; z <= 5; z++) cells.Add(new Cell(x,z));
        var level = new LevelDefinition(cells, new[] { new Cell(2,1) }, new Cell(1,1), new Cell(5,5),
            new[] { new EnemySpawn(new Cell(3,1), EnemyKind.Approach), new EnemySpawn(new Cell(4,1), EnemyKind.Approach) });
        var sim = new GameSimulation(level);
        for (int beat = 0; beat < 20; beat++)
        {
            Beat(sim, beat);
            Check(sim.Enemies[0].Cell != sim.PlayerCell && sim.Enemies[1].Cell != sim.PlayerCell, "Enemy entered player cell");
            Check(sim.Enemies[0].Cell != sim.Enemies[1].Cell, "Enemies overlap");
            Check(level.IsWalkable(sim.Enemies[0].Cell) && level.IsWalkable(sim.Enemies[1].Cell), "Enemy crossed obstacle");
        }
        Check(sim.Enemies[0].Cell.ManhattanDistance(sim.PlayerCell) == 1, "Approach failed to path around blocker");
        Check(sim.State == RunState.Running, "Approach dealt contact damage");
        var distant = new GameSimulation(LevelDefinition.CreatePrototype());
        Beat(distant, 0);
        Check(distant.Enemies[1].Phase == EnemyPhase.Dormant, "Hidden distant sweeper activated early");
    }
    private static void WinAndReset()
    {
        var sim = new GameSimulation(Open(new Cell(1,1), new Cell(2,1), new EnemySpawn(new Cell(5,5), EnemyKind.Sweeper)));
        Beat(sim, 0, PlayerCommand.East);
        Check(sim.State == RunState.Won, "Exit did not win");
        Check(sim.Enemies[0].IsAlive, "Win wrongly requires killing every enemy");
        sim.Reset();
        Check(sim.State == RunState.Running && sim.CurrentBeat == -1 && sim.LastActionBeat == -1 && !sim.IsDodging,
            "Reset retained timing/run state");
        Check(sim.PlayerCell == sim.Level.Start && sim.Enemies[0].Phase == EnemyPhase.Dormant, "Reset retained actor state");
        Beat(sim, 0, PlayerCommand.East); Check(sim.State == RunState.Won, "Second run is not live");
    }
    private static void DeterministicStress()
    {
        var a = new GameSimulation(); var b = new GameSimulation();
        var random = new Random(2917);
        for (int beat = 0; beat < 600; beat++)
        {
            if (a.State != RunState.Running) { a.Reset(); b.Reset(); }
            int logicalBeat = a.CurrentBeat + 1;
            var command = (PlayerCommand)random.Next(7);
            Beat(a, logicalBeat, command); Beat(b, logicalBeat, command);
            Check(a.State == b.State && a.PlayerCell == b.PlayerCell, "Simulation is nondeterministic");
            Check(a.Level.IsWalkable(a.PlayerCell), "Player escaped terrain");
            foreach (EnemyState enemy in a.Enemies)
                if (enemy.IsAlive) Check(a.Level.IsWalkable(enemy.Cell) && enemy.Cell != a.PlayerCell, "Actor occupancy invariant failed");
        }
    }
    private static void FullPrototypeRoute()
    {
        // 36 gameplay beats + 4 count-in = 24 seconds at 100 BPM, using actual default health.
        var route = new[] {
            PlayerCommand.North, PlayerCommand.West, PlayerCommand.South, PlayerCommand.East,
            PlayerCommand.East, PlayerCommand.East, PlayerCommand.East, PlayerCommand.East,
            PlayerCommand.South, PlayerCommand.East, PlayerCommand.North, PlayerCommand.East,
            PlayerCommand.East, PlayerCommand.East, PlayerCommand.East, PlayerCommand.East,
            PlayerCommand.East, PlayerCommand.North, PlayerCommand.North, PlayerCommand.North,
            PlayerCommand.North, PlayerCommand.None, PlayerCommand.Jump, PlayerCommand.North,
            PlayerCommand.North, PlayerCommand.Jump, PlayerCommand.North, PlayerCommand.North,
            PlayerCommand.North, PlayerCommand.North, PlayerCommand.West, PlayerCommand.North,
            PlayerCommand.East, PlayerCommand.North, PlayerCommand.North, PlayerCommand.North
        };
        var sim = new GameSimulation(); int dodges = 0, attacks = 0;
        sim.EventRaised += e => { if (e.Kind == SimulationEventKind.DodgeSucceeded) dodges++; if (e.Kind == SimulationEventKind.PlayerAttacked) attacks++; };
        for (int i = 0; i < route.Length; i++) Beat(sim, i, route[i]);
        Check(sim.State == RunState.Won && sim.PlayerCell == sim.Level.Exit, "Full 24-second demonstration route did not win");
        Check(dodges == 2 && attacks == 5, "Demonstration did not cover two dodges and five enemy hits");
        Check(sim.PlayerHealth == 10 && sim.Enemies[0].Health == 0 && sim.Enemies[1].Health == 0, "Demonstration was not a no-damage victory");
        Console.WriteLine("Demo route: 36 gameplay beats + 4 count-in = 24 seconds at 100 BPM; 5 hits, 2 dodges, player HP 10.");
    }
    private static void DefaultHealthAndEnemyDamage()
    {
        var defaults = new GameSimulation();
        Check(defaults.PlayerMaxHealth == 10 && defaults.PlayerHealth == 10 && defaults.PlayerAttackDamage == 1, "Player defaults incorrect");
        Check(defaults.Enemies[0].MaxHealth == 2 && defaults.Enemies[0].Health == 2, "Approach defaults incorrect");
        Check(defaults.Enemies[1].MaxHealth == 3 && defaults.Enemies[1].Health == 3, "Sweeper defaults incorrect");
        var sim = new GameSimulation(Open(new Cell(1,1), new Cell(5,5), new EnemySpawn(new Cell(1,2), EnemyKind.Approach)));
        int damaged = 0, defeated = 0;
        sim.EventRaised += e => { if (e.Kind == SimulationEventKind.EnemyDamaged) damaged++; if (e.Kind == SimulationEventKind.EnemyDefeated) defeated++; };
        Beat(sim, 0, PlayerCommand.North);
        Check(sim.Enemies[0].Health == 1 && sim.Enemies[0].IsAlive && defeated == 0 && damaged == 1, "First hit wrongly killed two-HP enemy");
        Check(sim.PlayerCell == new Cell(1,1), "Damaging attack moved player");
        Check(!sim.TryPlayerAction(PlayerCommand.North,0) && sim.Enemies[0].Health == 1, "Repeat input damaged twice in one beat");
        Beat(sim, 1, PlayerCommand.North);
        Check(sim.Enemies[0].Health == 0 && !sim.Enemies[0].IsAlive && defeated == 1 && damaged == 2, "Second hit did not kill exactly once");
        Beat(sim, 2, PlayerCommand.North); Check(sim.PlayerCell == new Cell(1,2), "Killed enemy cell remained occupied");
        sim.Reset(); Check(sim.Enemies[0].Health == 2 && sim.Enemies[0].IsAlive && sim.PlayerHealth == 10, "Reset did not restore actor health");
    }
    private static void PlayerDamageAndNoHealing()
    {
        var sim = new GameSimulation(Open(new Cell(1,1), new Cell(5,5), new EnemySpawn(new Cell(1,3), EnemyKind.Sweeper)));
        var hurtHealth = new List<int>(); int losses = 0;
        sim.EventRaised += e => { if (e.Kind == SimulationEventKind.PlayerHurt) hurtHealth.Add(sim.PlayerHealth); if (e.Kind == SimulationEventKind.Lost) losses++; };
        for (int beat = 0; beat <= 13; beat++)
        {
            int before = sim.PlayerHealth;
            Beat(sim, beat);
            if (beat % 3 == 1) Check(sim.PlayerHealth == Math.Max(0,before-2), "Low sweep damage not exactly two");
            else Check(sim.PlayerHealth == before, "Health regenerated or changed outside a hit");
            Check(sim.State == (beat == 13 ? RunState.Lost : RunState.Running), "Loss occurred before/after zero HP");
        }
        Check(hurtHealth.Count == 5 && hurtHealth[0] == 8 && hurtHealth[1] == 6 && hurtHealth[2] == 4 && hurtHealth[3] == 2 && hurtHealth[4] == 0,
            "Player hurt events did not expose exact updated HP");
        Check(losses == 1, "Loss emitted more than once");
        sim.ResolveMidBeat(13); Check(hurtHealth.Count == 5, "Midpoint repeated damage");
        sim.Reset(); Beat(sim, 0); Beat(sim, 1, PlayerCommand.Jump);
        Check(sim.PlayerHealth == 10, "Big jump did not prevent HP loss");
        sim.Reset(); Beat(sim, 0); Beat(sim, 1, PlayerCommand.North);
        Check(sim.PlayerHealth == 8 && sim.State == RunState.Running, "Ordinary jump-step prevented damage or caused premature death");
    }
    private static void ConfigurableCombatAndClamping()
    {
        var level = Open(new Cell(1,1), new Cell(5,5), new EnemySpawn(new Cell(1,2), EnemyKind.Approach));
        var sim = new GameSimulation(level, new CombatRules(3,2,5,2,3));
        Beat(sim, 0, PlayerCommand.North);
        Check(sim.PlayerHealth == 3 && sim.PlayerAttackDamage == 5 && sim.Enemies[0].Health == 0 && !sim.Enemies[0].IsAlive,
            "Custom rules or enemy overkill clamp failed");
        var sweeper = new GameSimulation(Open(new Cell(1,1),new Cell(5,5),new EnemySpawn(new Cell(1,3),EnemyKind.Sweeper)),new CombatRules(3,2));
        for(int beat=0;beat<=4;beat++) Beat(sweeper,beat);
        Check(sweeper.PlayerHealth == 0 && sweeper.State == RunState.Lost, "Player overkill did not clamp to zero");
        sweeper.Reset(); Check(sweeper.PlayerHealth == 3 && sweeper.PlayerMaxHealth == 3, "Custom max HP not preserved on reset");
        bool rejected = false; try { new CombatRules(sweepDamage:0); } catch(ArgumentOutOfRangeException) { rejected=true; }
        Check(rejected, "Zero damage rules accepted");
    }
    public static int Main()
    {
        try
        {
            MovementAndSingleAction(); WallsAndBlockers(); TelegraphJumpAndFailure(); AttackAndCancel();
            EnemyPathAndOccupancy(); WinAndReset(); DeterministicStress(); FullPrototypeRoute();
            DefaultHealthAndEnemyDamage(); PlayerDamageAndNoHealing(); ConfigurableCombatAndClamping();
            Console.WriteLine("PASS: 11 domain test groups; " + assertions + " assertions.");
            GuidedTests.Run(); RearFollowTests.Run(); CameraHeadingTests.Run(); FreeCombatTests.Run(); Console.WriteLine(RhythmAttackSequencerTests.RunAll()); Console.WriteLine(BeatMusicBlendTests.RunAll()); Console.WriteLine(GrooveEnergyRulesTests.RunAll()); return 0;
        }
        catch (Exception exception) { Console.Error.WriteLine("FAIL: " + exception); return 1; }
    }
}
