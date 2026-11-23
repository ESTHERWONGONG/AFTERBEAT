using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MidnightMusicRoom.Core
{
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int X;
        public readonly int Z;
        public Cell(int x, int z) { X = x; Z = z; }
        public static Cell operator +(Cell a, Cell b) { return new Cell(a.X + b.X, a.Z + b.Z); }
        public static Cell operator -(Cell a, Cell b) { return new Cell(a.X - b.X, a.Z - b.Z); }
        public static bool operator ==(Cell a, Cell b) { return a.Equals(b); }
        public static bool operator !=(Cell a, Cell b) { return !a.Equals(b); }
        public bool Equals(Cell other) { return X == other.X && Z == other.Z; }
        public override bool Equals(object obj) { return obj is Cell && Equals((Cell)obj); }
        public override int GetHashCode() { unchecked { return (X * 397) ^ Z; } }
        public int ManhattanDistance(Cell other) { return Math.Abs(X - other.X) + Math.Abs(Z - other.Z); }
        public override string ToString() { return "(" + X + ", " + Z + ")"; }
    }

    /// <summary>An undirected wall across the boundary between two adjacent ground cells.</summary>
    public readonly struct CellEdge : IEquatable<CellEdge>
    {
        public readonly Cell From;
        public readonly Cell To;
        public CellEdge(Cell from, Cell to)
        {
            if (from.ManhattanDistance(to) != 1) throw new ArgumentException("A cell edge must join adjacent cells.");
            bool ordered = from.X < to.X || (from.X == to.X && from.Z < to.Z);
            From = ordered ? from : to; To = ordered ? to : from;
        }
        public bool Equals(CellEdge other) { return From == other.From && To == other.To; }
        public override bool Equals(object obj) { return obj is CellEdge && Equals((CellEdge)obj); }
        public override int GetHashCode() { unchecked { return (From.GetHashCode() * 397) ^ To.GetHashCode(); } }
    }

    public enum PlayerCommand { None, North, South, West, East, Jump }
    public enum EnemyKind { Approach, Sweeper }
    public enum EnemyPhase { Dormant, Approaching, Ready, Telegraph, Sweeping, Recovering, Defeated }
    public enum RunState { Running, Won, Lost }
    public enum SimulationEventKind
    {
        Reset, BeatStarted, PlayerMoved, PlayerAttacked, PlayerJumped, PlayerBlocked,
        EnemyMoved, EnemyTelegraphed, EnemySwept, EnemyRecovered, EnemyDefeated,
        DodgeSucceeded, Won, Lost, EnemyDamaged, PlayerHurt
    }

    public readonly struct SimulationEvent
    {
        public readonly SimulationEventKind Kind;
        public readonly int Beat;
        public readonly int ActorId;
        public readonly int EnemyId;
        public readonly Cell From;
        public readonly Cell To;
        public SimulationEvent(SimulationEventKind kind, int beat, Cell from, Cell to, int actorId = -1, int enemyId = -1)
        { Kind = kind; Beat = beat; From = from; To = to; ActorId = actorId; EnemyId = enemyId; }
    }

    public readonly struct EnemySpawn
    {
        public readonly Cell Cell;
        public readonly EnemyKind Kind;
        public EnemySpawn(Cell cell, EnemyKind kind) { Cell = cell; Kind = kind; }
    }

    /// <summary>Immutable combat tuning, independent of terrain and Unity presentation.</summary>
    public sealed class CombatRules
    {
        public int PlayerMaxHealth { get; private set; }
        public int SweepDamage { get; private set; }
        public int PlayerAttackDamage { get; private set; }
        public int ApproachMaxHealth { get; private set; }
        public int SweeperMaxHealth { get; private set; }

        public CombatRules(int playerMaxHealth = 10, int sweepDamage = 2, int playerAttackDamage = 1,
            int approachMaxHealth = 2, int sweeperMaxHealth = 3)
        {
            if (playerMaxHealth < 1) throw new ArgumentOutOfRangeException(nameof(playerMaxHealth));
            if (sweepDamage < 1) throw new ArgumentOutOfRangeException(nameof(sweepDamage));
            if (playerAttackDamage < 1) throw new ArgumentOutOfRangeException(nameof(playerAttackDamage));
            if (approachMaxHealth < 1) throw new ArgumentOutOfRangeException(nameof(approachMaxHealth));
            if (sweeperMaxHealth < 1) throw new ArgumentOutOfRangeException(nameof(sweeperMaxHealth));
            PlayerMaxHealth = playerMaxHealth; SweepDamage = sweepDamage; PlayerAttackDamage = playerAttackDamage;
            ApproachMaxHealth = approachMaxHealth; SweeperMaxHealth = sweeperMaxHealth;
        }

        public int EnemyMaxHealth(EnemyKind kind)
        { return kind == EnemyKind.Sweeper ? SweeperMaxHealth : ApproachMaxHealth; }
    }

    /// <summary>Replaceable terrain data. Input collections are copied; Unity geometry is not authoritative.</summary>
    public sealed class LevelDefinition
    {
        private readonly HashSet<Cell> footprint;
        private readonly HashSet<Cell> walkable;
        private readonly HashSet<Cell> obstacles;
        private readonly HashSet<CellEdge> barriers;
        public IReadOnlyCollection<Cell> FootprintCells { get; private set; }
        public IReadOnlyCollection<Cell> WalkableCells { get; private set; }
        public IReadOnlyCollection<Cell> Obstacles { get; private set; }
        public IReadOnlyCollection<CellEdge> Barriers { get; private set; }
        public IReadOnlyList<EnemySpawn> EnemySpawns { get; private set; }
        public Cell Start { get; private set; }
        public Cell Exit { get; private set; }

        public LevelDefinition(IEnumerable<Cell> floorCells, IEnumerable<Cell> blockedCells, Cell start, Cell exit,
            IEnumerable<EnemySpawn> enemySpawns = null, IEnumerable<CellEdge> barriers = null)
        {
            if (floorCells == null) throw new ArgumentNullException(nameof(floorCells));
            footprint = new HashSet<Cell>(floorCells);
            obstacles = blockedCells == null ? new HashSet<Cell>() : new HashSet<Cell>(blockedCells);
            if (!obstacles.IsSubsetOf(footprint)) throw new ArgumentException("Every obstacle must be inside the footprint.");
            walkable = new HashSet<Cell>(footprint);
            walkable.ExceptWith(obstacles);
            this.barriers = barriers == null ? new HashSet<CellEdge>() : new HashSet<CellEdge>(barriers);
            foreach (CellEdge edge in this.barriers)
                if (edge.From.ManhattanDistance(edge.To) != 1 || !footprint.Contains(edge.From) || !footprint.Contains(edge.To))
                    throw new ArgumentException("Every barrier must join adjacent cells inside the footprint.", nameof(barriers));
            if (!walkable.Contains(start) || !walkable.Contains(exit)) throw new ArgumentException("Start and exit must be walkable.");
            var spawns = enemySpawns == null ? new List<EnemySpawn>() : new List<EnemySpawn>(enemySpawns);
            var occupied = new HashSet<Cell>();
            foreach (EnemySpawn spawn in spawns)
                if (!walkable.Contains(spawn.Cell) || spawn.Cell == start || !occupied.Add(spawn.Cell))
                    throw new ArgumentException("Enemy spawns must be distinct walkable cells outside the player start.");
            Start = start; Exit = exit;
            FootprintCells = new ReadOnlyCollection<Cell>(new List<Cell>(footprint));
            WalkableCells = new ReadOnlyCollection<Cell>(new List<Cell>(walkable));
            Obstacles = new ReadOnlyCollection<Cell>(new List<Cell>(obstacles));
            Barriers = new ReadOnlyCollection<CellEdge>(new List<CellEdge>(this.barriers));
            EnemySpawns = new ReadOnlyCollection<EnemySpawn>(spawns);
        }
        public bool IsWalkable(Cell cell) { return walkable.Contains(cell); }
        public bool IsInsideFootprint(Cell cell) { return footprint.Contains(cell); }
        public bool CanTraverse(Cell from, Cell to)
        {
            return from.ManhattanDistance(to) == 1 && walkable.Contains(from) && walkable.Contains(to) &&
                !barriers.Contains(new CellEdge(from, to));
        }
        public static LevelDefinition CreatePrototype()
        {
            var cells = new List<Cell>();
            for (int x = 0; x <= 11; x++) for (int z = 0; z <= 13; z++)
                if (z <= 3 || x >= 8) cells.Add(new Cell(x, z));
            return new LevelDefinition(cells, new[] {
                new Cell(1,3), new Cell(2,3), new Cell(3,3), new Cell(2,2), new Cell(5,3), new Cell(11,9)
            }, new Cell(1,1), new Cell(10,12), new[] {
                new EnemySpawn(new Cell(6,1), EnemyKind.Approach),
                new EnemySpawn(new Cell(10,7), EnemyKind.Sweeper)
            });
        }
    }

    public sealed class EnemyState
    {
        public int Id { get; internal set; }
        public Cell Cell { get; internal set; }
        public Cell Facing { get; internal set; }
        public EnemyKind Kind { get; internal set; }
        public EnemyPhase Phase { get; internal set; }
        public int PhaseStartedBeat { get; internal set; }
        public int MaxHealth { get; internal set; }
        public int Health { get; internal set; }
        public bool IsAlive { get { return Phase != EnemyPhase.Defeated; } }
        public bool IsActive { get { return Phase != EnemyPhase.Dormant && IsAlive; } }
    }

    /// <summary>
    /// Pure deterministic rules. Runtime calls BeginBeat on the shared beat boundary, accepts one
    /// late action during the input window, then ResolveMidBeat at half a beat. No wall-clock or Unity dependency.
    /// Player input precedes approach movement at the boundary. Enemies never share or enter the player cell.
    /// </summary>
    public sealed class GameSimulation
    {
        private static readonly Cell[] Directions = { new Cell(1,0), new Cell(0,1), new Cell(-1,0), new Cell(0,-1) };
        private readonly List<EnemyState> enemies = new List<EnemyState>();
        private readonly ReadOnlyCollection<EnemyState> readonlyEnemies;
        private int lastResolvedBeat;
        private int lastEnemyFreezeBeat;
        private bool[] gateEntered;
        private bool[] enemyReleased;
        private int[] observationRemaining;
        private Cell cachedRouteFacing;
        public int CameraStage { get; private set; }
        public GuidedRouteRules GuidedRoute { get; private set; }
        public int RouteIndex { get { return GuidedRoute == null ? -1 : GuidedRoute.IndexOf(PlayerCell); } }
        public Cell RouteFacing { get { return GuidedRoute == null ? Facing : GuidedRoute.RestrictToRoute ? GuidedRoute.FacingAtCell(PlayerCell) : cachedRouteFacing; } }
        public int TurnSafeThroughBeat { get; private set; }
        public int TurnCount { get; private set; }
        public bool IsTurnSafe { get { return GuidedRoute != null && CurrentBeat >= 0 && CurrentBeat <= TurnSafeThroughBeat; } }
        public int ObservationBeatsRemaining
        {
            get
            {
                int remaining = 0;
                if (observationRemaining != null)
                    for (int i = 0; i < observationRemaining.Length; i++)
                        if (enemies[i].IsAlive && gateEntered[i] && !enemyReleased[i]) remaining = Math.Max(remaining, observationRemaining[i]);
                return remaining;
            }
        }
        public LevelDefinition Level { get; private set; }
        public CombatRules Rules { get; private set; }
        public int PlayerMaxHealth { get { return Rules.PlayerMaxHealth; } }
        public int PlayerHealth { get; private set; }
        public int PlayerAttackDamage { get { return Rules.PlayerAttackDamage; } }
        public Cell PlayerCell { get; private set; }
        public Cell Facing { get; private set; }
        public RunState State { get; private set; }
        public IReadOnlyList<EnemyState> Enemies { get { return readonlyEnemies; } }
        public bool IsDodging { get; private set; }
        public int LastActionBeat { get; private set; }
        public int CurrentBeat { get; private set; }
        public event Action<SimulationEvent> EventRaised;

        public GameSimulation(LevelDefinition level = null, CombatRules combatRules = null, GuidedRouteRules guidedRoute = null)
        {
            Level = level ?? LevelDefinition.CreatePrototype();
            Rules = combatRules ?? new CombatRules();
            GuidedRoute = guidedRoute;
            if (guidedRoute != null)
            {
                if (guidedRoute.Route[0] != Level.Start || guidedRoute.Route[guidedRoute.Route.Count - 1] != Level.Exit)
                    throw new ArgumentException("The guided route must connect the level start and exit.", nameof(guidedRoute));
                foreach (Cell point in guidedRoute.Route)
                    if (!Level.IsWalkable(point)) throw new ArgumentException("Every guided route point must be walkable.", nameof(guidedRoute));
                if (guidedRoute.RestrictToRoute)
                    for (int i = 1; i < guidedRoute.Route.Count; i++)
                        if (!Level.CanTraverse(guidedRoute.Route[i - 1], guidedRoute.Route[i]))
                            throw new ArgumentException("A restricted route cannot cross a wall barrier.", nameof(guidedRoute));
                if (guidedRoute.RestrictToRoute)
                    foreach (EnemySpawn spawn in Level.EnemySpawns)
                        if (guidedRoute.IndexOf(spawn.Cell) < 0) throw new ArgumentException("Guided enemies must spawn on the route.", nameof(guidedRoute));
            }
            readonlyEnemies = enemies.AsReadOnly();
            Reset();
        }
        public void Reset()
        {
            State = RunState.Running; PlayerCell = Level.Start;
            Facing = GuidedRoute == null ? new Cell(1,0) : GuidedRoute.FacingAt(0);
            CameraStage = 0;
            if (GuidedRoute != null && !GuidedRoute.RestrictToRoute)
            {
                CameraStage = GuidedRoute.AdvanceCameraStage(CameraStage, PlayerCell);
                cachedRouteFacing = GuidedRoute.FacingForCameraStage(CameraStage);
            }
            else cachedRouteFacing = Facing;
            TurnSafeThroughBeat = -1; TurnCount = 0; lastEnemyFreezeBeat = -1;
            gateEntered = new bool[Level.EnemySpawns.Count];
            enemyReleased = new bool[Level.EnemySpawns.Count];
            observationRemaining = new int[Level.EnemySpawns.Count];
            PlayerHealth = PlayerMaxHealth;
            IsDodging = false; CurrentBeat = -1; LastActionBeat = -1; lastResolvedBeat = -1;
            enemies.Clear();
            for (int i = 0; i < Level.EnemySpawns.Count; i++)
            {
                EnemySpawn spawn = Level.EnemySpawns[i];
                enemies.Add(new EnemyState { Id = i, Cell = spawn.Cell, Kind = spawn.Kind,
                    MaxHealth = Rules.EnemyMaxHealth(spawn.Kind), Health = Rules.EnemyMaxHealth(spawn.Kind),
                    Phase = EnemyPhase.Dormant, PhaseStartedBeat = -1, Facing = new Cell(0,-1) });
            }
            Raise(SimulationEventKind.Reset, PlayerCell, PlayerCell);
        }
        public void BeginBeat(int beat, PlayerCommand command = PlayerCommand.None)
        {
            if (beat < 0) throw new ArgumentOutOfRangeException(nameof(beat));
            if (State != RunState.Running || beat <= CurrentBeat) return;
            CurrentBeat = beat; IsDodging = false;
            Raise(SimulationEventKind.BeatStarted, PlayerCell, PlayerCell);
            if (IsTurnSafe) FreezeEnemyTimings();
            else
            {
                UpdateGuidedGates();
                foreach (EnemyState enemy in enemies) AdvanceEnemy(enemy, beat);
            }
            TryPlayerAction(command, beat);
            if (State != RunState.Running || IsTurnSafe) return;
            if (beat % 2 == 0)
                foreach (EnemyState enemy in enemies)
                    if (enemy.IsAlive && enemy.Kind == EnemyKind.Approach && enemy.IsActive) MoveApproach(enemy);
        }
        public bool TryPlayerAction(PlayerCommand command, int beat)
        {
            if (State != RunState.Running || beat != CurrentBeat || beat < 0 || command == PlayerCommand.None ||
                LastActionBeat == beat || lastResolvedBeat == beat || IsTurnSafe) return false;
            Cell direction = DirectionFor(command);
            if (command != PlayerCommand.Jump && direction == new Cell(0,0)) return false;
            LastActionBeat = beat;
            if (command == PlayerCommand.Jump)
            {
                IsDodging = true;
                Raise(SimulationEventKind.PlayerJumped, PlayerCell, PlayerCell);
                return true;
            }
            Facing = direction;
            Cell target = PlayerCell + direction;
            if (GuidedRoute != null && GuidedRoute.RestrictToRoute && (GuidedRoute.IndexOf(target) < 0 || Math.Abs(GuidedRoute.IndexOf(target) - RouteIndex) != 1))
            {
                Raise(SimulationEventKind.PlayerBlocked, PlayerCell, target);
                return true;
            }
            if (!Level.CanTraverse(PlayerCell, target))
            {
                Raise(SimulationEventKind.PlayerBlocked, PlayerCell, target);
                return true;
            }
            EnemyState enemyAtTarget = GetEnemyAt(target);
            if (enemyAtTarget != null)
            {
                if (!IsEnemyReleased(enemyAtTarget.Id))
                {
                    Raise(SimulationEventKind.PlayerBlocked, PlayerCell, target, -1, enemyAtTarget.Id);
                    return true;
                }
                Raise(SimulationEventKind.PlayerAttacked, PlayerCell, target, -1, enemyAtTarget.Id);
                enemyAtTarget.Health = Math.Max(0, enemyAtTarget.Health - PlayerAttackDamage);
                if (enemyAtTarget.Health == 0)
                {
                    enemyAtTarget.Phase = EnemyPhase.Defeated;
                    enemyAtTarget.PhaseStartedBeat = beat;
                }
                Raise(SimulationEventKind.EnemyDamaged, target, target, enemyAtTarget.Id, enemyAtTarget.Id);
                if (enemyAtTarget.Health == 0)
                    Raise(SimulationEventKind.EnemyDefeated, target, target, enemyAtTarget.Id, enemyAtTarget.Id);
                return true;
            }
            Cell oldRouteFacing = RouteFacing;
            Cell from = PlayerCell; PlayerCell = target;
            if (GuidedRoute != null && !GuidedRoute.RestrictToRoute)
            {
                CameraStage = GuidedRoute.AdvanceCameraStage(CameraStage, PlayerCell);
                cachedRouteFacing = GuidedRoute.FacingForCameraStage(CameraStage);
            }
            if (GuidedRoute != null && oldRouteFacing != RouteFacing) StartTurnSafety();
            Raise(SimulationEventKind.PlayerMoved, from, target);
            if (PlayerCell == Level.Exit)
            {
                State = RunState.Won;
                Raise(SimulationEventKind.Won, PlayerCell, PlayerCell);
            }
            return true;
        }
        public void ResolveMidBeat(int beat)
        {
            if (State != RunState.Running || beat != CurrentBeat || beat < 0 || lastResolvedBeat == beat) return;
            lastResolvedBeat = beat;
            if (IsTurnSafe) return;
            foreach (EnemyState enemy in enemies)
            {
                if (!enemy.IsAlive || enemy.Phase != EnemyPhase.Sweeping) continue;
                Raise(SimulationEventKind.EnemySwept, enemy.Cell, enemy.Cell + enemy.Facing + enemy.Facing, enemy.Id, enemy.Id);
                if (!IsInSweep(enemy, PlayerCell)) continue;
                if (IsDodging) Raise(SimulationEventKind.DodgeSucceeded, PlayerCell, PlayerCell, -1, enemy.Id);
                else
                {
                    PlayerHealth = Math.Max(0, PlayerHealth - Rules.SweepDamage);
                    Raise(SimulationEventKind.PlayerHurt, PlayerCell, PlayerCell, -1, enemy.Id);
                    if (PlayerHealth == 0)
                    {
                        State = RunState.Lost;
                        Raise(SimulationEventKind.Lost, PlayerCell, PlayerCell, -1, enemy.Id);
                        return;
                    }
                }
            }
        }
        public EnemyState GetEnemyAt(Cell cell)
        {
            foreach (EnemyState enemy in enemies) if (enemy.IsAlive && enemy.Cell == cell) return enemy;
            return null;
        }
        public bool IsSweepThreatened(Cell cell)
        {
            foreach (EnemyState enemy in enemies)
                if (enemy.IsAlive && (enemy.Phase == EnemyPhase.Telegraph || enemy.Phase == EnemyPhase.Sweeping) && IsInSweep(enemy, cell)) return true;
            return false;
        }
        private void AdvanceEnemy(EnemyState enemy, int beat)
        {
            if (!enemy.IsAlive || !IsEnemyReleased(enemy.Id)) return;
            if (enemy.Phase == EnemyPhase.Dormant)
            {
                if (GuidedRoute == null && PathDistance(enemy.Cell, PlayerCell, 5) < 0) return;
                enemy.Phase = enemy.Kind == EnemyKind.Approach ? EnemyPhase.Approaching : EnemyPhase.Ready;
                enemy.PhaseStartedBeat = beat;
            }
            if (enemy.Kind == EnemyKind.Approach) return;
            if (enemy.Phase == EnemyPhase.Telegraph && beat - enemy.PhaseStartedBeat >= (GuidedRoute == null ? 1 : GuidedRoute.SweepTelegraphBeats))
            { enemy.Phase = EnemyPhase.Sweeping; enemy.PhaseStartedBeat = beat; return; }
            if (enemy.Phase == EnemyPhase.Sweeping && beat > enemy.PhaseStartedBeat)
            {
                enemy.Phase = EnemyPhase.Recovering; enemy.PhaseStartedBeat = beat;
                Raise(SimulationEventKind.EnemyRecovered, enemy.Cell, enemy.Cell, enemy.Id, enemy.Id);
                return;
            }
            if (enemy.Phase == EnemyPhase.Recovering && beat > enemy.PhaseStartedBeat)
            { enemy.Phase = EnemyPhase.Ready; enemy.PhaseStartedBeat = beat; }
            if (enemy.Phase != EnemyPhase.Ready) return;
            Cell delta = PlayerCell - enemy.Cell;
            int distance = enemy.Cell.ManhattanDistance(PlayerCell);
            if (distance < 1 || distance > 2 || (delta.X != 0 && delta.Z != 0)) return;
            enemy.Facing = new Cell(Math.Sign(delta.X), Math.Sign(delta.Z));
            if (!IsInSweep(enemy, PlayerCell)) return;
            enemy.Phase = EnemyPhase.Telegraph; enemy.PhaseStartedBeat = beat;
            Raise(SimulationEventKind.EnemyTelegraphed, enemy.Cell, enemy.Cell + enemy.Facing + enemy.Facing, enemy.Id, enemy.Id);
        }
        private bool IsInSweep(EnemyState enemy, Cell cell)
        {
            Cell p = enemy.Cell;
            for (int i = 0; i < 2; i++)
            {
                Cell next = p + enemy.Facing;
                if (!Level.CanTraverse(p, next)) return false;
                p = next;
                if (p == cell) return true;
            }
            return false;
        }
        private void MoveApproach(EnemyState enemy)
        {
            int distance = enemy.Cell.ManhattanDistance(PlayerCell);
            if (distance == 0 || (distance == 1 && Level.CanTraverse(enemy.Cell, PlayerCell))) return;
            Cell next;
            bool hasNext = GuidedRoute == null || !GuidedRoute.RestrictToRoute ? TryNextPathStep(enemy, out next) : TryNextGuidedStep(enemy, out next);
            if (!hasNext || next == PlayerCell || GetEnemyAt(next) != null) return;
            Cell from = enemy.Cell; enemy.Cell = next; enemy.Facing = next - from;
            Raise(SimulationEventKind.EnemyMoved, from, next, enemy.Id, enemy.Id);
        }
        private bool TryNextPathStep(EnemyState enemy, out Cell next)
        {
            var queue = new Queue<Cell>();
            var previous = new Dictionary<Cell, Cell>();
            queue.Enqueue(enemy.Cell); previous[enemy.Cell] = enemy.Cell;
            while (queue.Count != 0)
            {
                Cell current = queue.Dequeue();
                if (current == PlayerCell)
                {
                    next = current;
                    while (previous[next] != enemy.Cell) next = previous[next];
                    return true;
                }
                foreach (Cell direction in Directions)
                {
                    Cell neighbor = current + direction;
                    if (!Level.CanTraverse(current, neighbor) || previous.ContainsKey(neighbor)) continue;
                    if (GuidedRoute != null && !GuidedRoute.RestrictToRoute && !InsideFreeApproachRoom(neighbor)) continue;
                    EnemyState occupying = GetEnemyAt(neighbor);
                    if (occupying != null && occupying != enemy) continue;
                    previous[neighbor] = current; queue.Enqueue(neighbor);
                }
            }
            next = enemy.Cell; return false;
        }
        private int PathDistance(Cell start, Cell goal, int maxDistance)
        {
            var queue = new Queue<Cell>();
            var distances = new Dictionary<Cell, int>();
            queue.Enqueue(start); distances[start] = 0;
            while (queue.Count != 0)
            {
                Cell current = queue.Dequeue(); int distance = distances[current];
                if (current == goal) return distance;
                if (distance >= maxDistance) continue;
                foreach (Cell direction in Directions)
                {
                    Cell neighbor = current + direction;
                    if (!Level.CanTraverse(current, neighbor) || distances.ContainsKey(neighbor)) continue;
                    distances[neighbor] = distance + 1; queue.Enqueue(neighbor);
                }
            }
            return -1;
        }
        public PlayerCommand GetRouteCommand(int step)
        {
            if (GuidedRoute == null || (step != -1 && step != 1)) return PlayerCommand.None;
            if (!GuidedRoute.RestrictToRoute)
            {
                Cell facing = RouteFacing;
                return facing.X != 0 ? (facing.X * step > 0 ? PlayerCommand.East : PlayerCommand.West) :
                    (facing.Z * step > 0 ? PlayerCommand.North : PlayerCommand.South);
            }
            int target = RouteIndex + step;
            if (target < 0 || target >= GuidedRoute.Route.Count) return PlayerCommand.None;
            Cell direction = GuidedRoute.Route[target] - PlayerCell;
            if (direction.X > 0) return PlayerCommand.East;
            if (direction.X < 0) return PlayerCommand.West;
            return direction.Z > 0 ? PlayerCommand.North : PlayerCommand.South;
        }
        public bool IsEnemyReleased(int enemyId)
        {
            if (enemyId < 0 || enemyId >= enemies.Count) throw new ArgumentOutOfRangeException(nameof(enemyId));
            return GuidedRoute == null || enemyReleased[enemyId];
        }
        public int EnemyObservationBeatsRemaining(int enemyId)
        {
            if (enemyId < 0 || enemyId >= enemies.Count) throw new ArgumentOutOfRangeException(nameof(enemyId));
            return GuidedRoute == null || !gateEntered[enemyId] ? 0 : observationRemaining[enemyId];
        }
        private void UpdateGuidedGates()
        {
            if (GuidedRoute == null) return;
            foreach (EnemyState enemy in enemies)
            {
                int id = enemy.Id;
                if (!enemy.IsAlive || enemyReleased[id]) continue;
                if (!gateEntered[id])
                {
                    if (GuidedRoute.RestrictToRoute)
                    {
                        int activation = enemy.Kind == EnemyKind.Approach ? GuidedRoute.ApproachActivationIndex : GuidedRoute.SweeperActivationIndex;
                        if (RouteIndex < activation) continue;
                    }
                    else
                    {
                        bool entered = enemy.Kind == EnemyKind.Approach ?
                            InsideFreeApproachRoom(PlayerCell) && PlayerCell.Z >= 9 : PlayerCell.X >= 11;
                        if (!entered) continue;
                    }
                    gateEntered[id] = true;
                    observationRemaining[id] = GuidedRoute.ObservationBeats;
                }
                else if (observationRemaining[id] > 0) observationRemaining[id]--;
                if (observationRemaining[id] == 0) enemyReleased[id] = true;
            }
        }
        private void StartTurnSafety()
        {
            TurnCount++;
            TurnSafeThroughBeat = CurrentBeat + GuidedRoute.SafeTurnBeats;
            // A turn can be triggered by late input after AdvanceEnemy. Re-arm any active sweep
            // before its midpoint so the new heading always gets a complete, visible warning.
            foreach (EnemyState enemy in enemies)
                if (enemy.IsAlive && enemy.Kind == EnemyKind.Sweeper &&
                    (enemy.Phase == EnemyPhase.Telegraph || enemy.Phase == EnemyPhase.Sweeping))
                {
                    enemy.Phase = EnemyPhase.Telegraph;
                    enemy.PhaseStartedBeat = CurrentBeat;
                    Raise(SimulationEventKind.EnemyTelegraphed, enemy.Cell, enemy.Cell + enemy.Facing + enemy.Facing, enemy.Id, enemy.Id);
                }
            FreezeEnemyTimings();
        }
        private void FreezeEnemyTimings()
        {
            if (lastEnemyFreezeBeat == CurrentBeat) return;
            lastEnemyFreezeBeat = CurrentBeat;
            foreach (EnemyState enemy in enemies)
                if (enemy.IsActive) enemy.PhaseStartedBeat++;
        }
        private bool TryNextGuidedStep(EnemyState enemy, out Cell next)
        {
            int enemyIndex = GuidedRoute.IndexOf(enemy.Cell);
            int nextIndex = enemyIndex + Math.Sign(RouteIndex - enemyIndex);
            if (nextIndex < GuidedRoute.ApproachMinIndex || nextIndex > GuidedRoute.ApproachMaxIndex ||
                nextIndex < 0 || nextIndex >= GuidedRoute.Route.Count)
            { next = enemy.Cell; return false; }
            next = GuidedRoute.Route[nextIndex];
            return next != enemy.Cell;
        }
        private static bool InsideFreeApproachRoom(Cell cell)
        { return cell.X >= 0 && cell.X <= 8 && cell.Z >= 6 && cell.Z <= 11; }
        public static Cell DirectionFor(PlayerCommand command)
        {
            switch (command)
            {
                case PlayerCommand.North: return new Cell(0,1);
                case PlayerCommand.South: return new Cell(0,-1);
                case PlayerCommand.West: return new Cell(-1,0);
                case PlayerCommand.East: return new Cell(1,0);
                default: return new Cell(0,0);
            }
        }
        private void Raise(SimulationEventKind kind, Cell from, Cell to, int actorId = -1, int enemyId = -1)
        {
            Action<SimulationEvent> callback = EventRaised;
            if (callback != null) callback(new SimulationEvent(kind, CurrentBeat, from, to, actorId, enemyId));
        }
    }
}
