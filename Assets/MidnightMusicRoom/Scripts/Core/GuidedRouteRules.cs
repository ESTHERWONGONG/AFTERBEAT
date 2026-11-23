using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MidnightMusicRoom.Core
{
    /// <summary>Optional one-dimensional route inside a three-dimensional room footprint.</summary>
    public sealed class GuidedRouteRules
    {
        private readonly Dictionary<Cell, int> indices = new Dictionary<Cell, int>();
        public IReadOnlyList<Cell> Route { get; private set; }
        public int ApproachActivationIndex { get; private set; }
        public int SweeperActivationIndex { get; private set; }
        public int ObservationBeats { get; private set; }
        public int SafeTurnBeats { get; private set; }
        public int SweepTelegraphBeats { get; private set; }
        public int ApproachMinIndex { get; private set; }
        public int ApproachMaxIndex { get; private set; }
        public bool RestrictToRoute { get; private set; }

        public GuidedRouteRules(IEnumerable<Cell> route, int approachActivationIndex = 0,
            int sweeperActivationIndex = 0, int observationBeats = 4, int safeTurnBeats = 1,
            int sweepTelegraphBeats = 2, int approachMinIndex = 0, int approachMaxIndex = int.MaxValue,
            bool restrictToRoute = true)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            var points = new List<Cell>(route);
            if (points.Count < 2) throw new ArgumentException("A guided route needs at least two cells.", nameof(route));
            for (int i = 0; i < points.Count; i++)
            {
                if (indices.ContainsKey(points[i])) throw new ArgumentException("Route cells must be unique.", nameof(route));
                if (i > 0 && points[i].ManhattanDistance(points[i - 1]) != 1)
                    throw new ArgumentException("Consecutive route cells must be adjacent.", nameof(route));
                indices.Add(points[i], i);
            }
            if (approachActivationIndex < 0 || approachActivationIndex >= points.Count ||
                sweeperActivationIndex < 0 || sweeperActivationIndex >= points.Count ||
                observationBeats < 0 || safeTurnBeats < 1 || sweepTelegraphBeats < 1 ||
                approachMinIndex < 0 || approachMinIndex >= points.Count || approachMaxIndex < approachMinIndex)
                throw new ArgumentOutOfRangeException("Guided route tuning must refer to valid indices and positive safe timings.");
            Route = new ReadOnlyCollection<Cell>(points);
            ApproachActivationIndex = approachActivationIndex;
            SweeperActivationIndex = sweeperActivationIndex;
            ObservationBeats = observationBeats;
            SafeTurnBeats = safeTurnBeats;
            SweepTelegraphBeats = sweepTelegraphBeats;
            ApproachMinIndex = approachMinIndex;
            ApproachMaxIndex = Math.Min(approachMaxIndex, points.Count - 1);
            RestrictToRoute = restrictToRoute;
        }
        public int IndexOf(Cell cell) { int index; return indices.TryGetValue(cell, out index) ? index : -1; }
        public Cell FacingAt(int index)
        {
            if (index < 0 || index >= Route.Count) throw new ArgumentOutOfRangeException(nameof(index));
            return index < Route.Count - 1 ? Route[index + 1] - Route[index] : Route[index] - Route[index - 1];
        }
        public Cell FacingAtCell(Cell cell)
        {
            if (RestrictToRoute) return FacingAt(IndexOf(cell));
            // Canonical initial heading. A running free game keeps its own stage history,
            // so input and camera use GameSimulation.RouteFacing inside the transition bands.
            return FacingForCameraStage(AdvanceCameraStage(0, cell));
        }
        internal int AdvanceCameraStage(int previousStage, Cell cell)
        {
            if (previousStage < 0 || previousStage > 2)
                throw new ArgumentOutOfRangeException(nameof(previousStage));
            // Distinct entry/exit bands prevent side-steps along a doorway from repeatedly
            // requesting 90-degree turns. Stages: entrance north, rehearsal east, final north.
            if (previousStage == 2)
            {
                if (cell.X > 13 && cell.Z > 8) return 2;
                return cell.X <= 4 && cell.Z <= 8 ? 0 : 1;
            }
            if (previousStage == 1)
            {
                if (cell.X >= 15 && cell.Z >= 10) return 2;
                return cell.X <= 4 && cell.Z <= 8 ? 0 : 1;
            }
            if (cell.X >= 15 && cell.Z >= 10) return 2;
            return cell.Z >= 10 || (cell.Z >= 6 && cell.X >= 5) ? 1 : 0;
        }
        internal Cell FacingForCameraStage(int stage)
        {
            return stage == 1 ? new Cell(1, 0) : new Cell(0, 1);
        }
        public static GuidedRouteRules CreateBC1()
        {
            var points = new List<Cell>();
            for (int z = 1; z <= 10; z++) points.Add(new Cell(3, z));
            for (int x = 4; x <= 15; x++) points.Add(new Cell(x, 10));
            points.Add(new Cell(15, 11)); points.Add(new Cell(15, 12));
            return new GuidedRouteRules(points, 9, 17, 4, 1, 2, 5, 14);
        }
        public static GuidedRouteRules CreateBC1Free()
        {
            return new GuidedRouteRules(CreateBC1().Route, 9, 17, 4, 1, 2, 5, 14, false);
        }
    }
}
