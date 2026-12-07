using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    public sealed class BattleSimulation : IBattleSimulation
    {
        public const float TickSeconds = 1f / 20f;
        private const float GridCellWidth = 2f;
        private const float TravelSpeed = 12f;
        private const float MaxTravel = TravelSpeed * TickSeconds;

        private readonly UnitStore units;
        private readonly UnitSpatialGrid grid;
        private readonly SquadFrame[] squads;
        private readonly SquadSpawn[] definitions;
        private readonly SquadPassage[] passages;
        private readonly BattlefieldMap map;
        private readonly SquadPathfinder pathfinder;
        private readonly UnitAvoidance avoidance;
        private readonly float2[] targets;
        private readonly int[] livingUnits = new int[2];
        private readonly bool[] formationReady;
        private readonly int[] ticksOutOfFormation;
        private readonly bool[] flexibleTravel;
        private readonly bool[] destinationAssigned;
        private readonly CombatSystem combat;
        private readonly Queue<(int Squad, float2 Destination)> commands = new();
        private readonly Queue<(int Squad, SquadPassage Route)> passageQueue = new();
        private int passageOwner = -1;
        private long tick;
        private double stepMilliseconds;
        private bool phaseTimingEnabled;
        private TickPhaseTimings phaseTimings;
        private bool disposed;
        private EntityId inspectedUnit;
        private int pathSearches;
        internal MotionBackend SelectedMotionBackend { get; }

        public BattleSimulation(ReadOnlySpan<SquadSpawn> spawns, BattlefieldMap map = null)
            : this(spawns, map, MotionBackend.Serial)
        {
        }

        internal BattleSimulation(ReadOnlySpan<SquadSpawn> spawns, BattlefieldMap map, MotionBackend motionBackend)
        {
            SelectedMotionBackend = motionBackend;
            if (spawns.IsEmpty)
                throw new ArgumentException("Supply at least one squad.", nameof(spawns));

            int total = 0;
            foreach (var spawn in spawns)
            {
                if ((uint)spawn.Team >= 2 || spawn.MemberCount <= 0 || spawn.Columns <= 0 ||
                    !math.all(math.isfinite(spawn.Center)) || !math.isfinite(spawn.Spacing) || spawn.Spacing <= 0)
                    throw new ArgumentException("Each squad needs a team and a valid formation.", nameof(spawns));

                _ = UnitStats.For(spawn.Kind);
                total = checked(total + spawn.MemberCount);
                livingUnits[spawn.Team] = checked(livingUnits[spawn.Team] + spawn.MemberCount);
            }

            squads = new SquadFrame[spawns.Length];
            definitions = spawns.ToArray();
            passages = new SquadPassage[spawns.Length];
            formationReady = new bool[spawns.Length];
            ticksOutOfFormation = new int[spawns.Length];
            flexibleTravel = new bool[spawns.Length];
            destinationAssigned = new bool[spawns.Length];
            combat = new CombatSystem(total, spawns.Length);
            Array.Fill(formationReady, true);
            avoidance = new UnitAvoidance(total, MaxTravel, map, motionBackend);
            try
            {
                targets = new float2[total];
                this.map = map;
                if (map != null)
                    pathfinder = new SquadPathfinder(map);
                units = new UnitStore(total);
                float2 origin = map?.Min ?? new float2(-55, -38);
                float2 upper = map?.Max ?? new float2(55, 38);
                grid = new UnitSpatialGrid(origin,
                    (int2)math.ceil((upper - origin) / GridCellWidth), GridCellWidth, total);
                for (int index = 0; index < spawns.Length; index++)
                {
                    var spawn = spawns[index];
                    squads[index] = new SquadFrame(spawn.Team, spawn.Center, spawn.Center);
                    for (int member = 0; member < spawn.MemberCount; member++)
                    {
                        float2 offset = spawn.OffsetAt(member);
                        float2 position = spawn.Center + offset;
                        if (map != null && !map.CanTraverse(position, position))
                            throw new ArgumentException("A squad spawns outside the battlefield or in a wall.", nameof(spawns));
                        units.TryCreate(position, default, out _, new FormationSlot(index, offset, member), spawn.Kind);
                    }
                }

                grid.Rebuild(units.Positions);
                avoidance.ValidateSpawn(units.Positions, grid);
            }
            catch
            {
                grid?.Dispose();
                units?.Dispose();
                avoidance.Dispose();
                throw;
            }
        }

        public bool TryQueueMove(int squad, float2 destination)
        {
            ThrowIfDisposed();
            if (combat.Outcome is BattleOutcome.Team0Wins or BattleOutcome.Team1Wins or BattleOutcome.Draw ||
                (uint)squad >= (uint)squads.Length || !math.all(math.isfinite(destination)))
                return false;

            commands.Enqueue((squad, destination));
            return true;
        }

        public bool StartBattle()
        {
            ThrowIfDisposed();
            return livingUnits[0] > 0 && livingUnits[1] > 0 && combat.StartBattle();
        }

        public void EnablePhaseTimings()
        {
            ThrowIfDisposed();
            phaseTimingEnabled = true;
        }

        public void Step()
        {
            ThrowIfDisposed();
            long startTime = Stopwatch.GetTimestamp();
            double commands = 0, admission = 0, advance = 0, prepare = 0, motion = 0;
            double resolve = 0, passageUpdate = 0, recovery = 0, rebuild = 0;
            long phaseStart = phaseTimingEnabled ? startTime : 0;
            ApplyCommands();
            long phaseEnd = phaseTimingEnabled ? Stopwatch.GetTimestamp() : 0;
            if (phaseTimingEnabled) { commands = ElapsedMilliseconds(phaseStart, phaseEnd); phaseStart = phaseEnd; }
            AdmitPassage();
            if (phaseTimingEnabled) { phaseEnd = Stopwatch.GetTimestamp(); admission = ElapsedMilliseconds(phaseStart, phaseEnd); phaseStart = phaseEnd; }
            AdvanceSquads();
            if (phaseTimingEnabled) { phaseEnd = Stopwatch.GetTimestamp(); advance = ElapsedMilliseconds(phaseStart, phaseEnd); phaseStart = phaseEnd; }
            combat.Prepare(units, grid, squads, passages, formationReady, tick);
            if (phaseTimingEnabled) { phaseEnd = Stopwatch.GetTimestamp(); prepare = ElapsedMilliseconds(phaseStart, phaseEnd); phaseStart = phaseEnd; }
            CommitUnitMotion();
            if (phaseTimingEnabled) { phaseEnd = Stopwatch.GetTimestamp(); motion = ElapsedMilliseconds(phaseStart, phaseEnd); phaseStart = phaseEnd; }
            combat.Resolve(units, squads, livingUnits);
            if (phaseTimingEnabled) { phaseEnd = Stopwatch.GetTimestamp(); resolve = ElapsedMilliseconds(phaseStart, phaseEnd); phaseStart = phaseEnd; }
            UpdatePassages();
            if (phaseTimingEnabled) { phaseEnd = Stopwatch.GetTimestamp(); passageUpdate = ElapsedMilliseconds(phaseStart, phaseEnd); phaseStart = phaseEnd; }
            RestoreStalledFormations();
            if (phaseTimingEnabled) { phaseEnd = Stopwatch.GetTimestamp(); recovery = ElapsedMilliseconds(phaseStart, phaseEnd); phaseStart = phaseEnd; }
            grid.Rebuild(units.Positions);
            if (phaseTimingEnabled) { phaseEnd = Stopwatch.GetTimestamp(); rebuild = ElapsedMilliseconds(phaseStart, phaseEnd); }
            if (phaseTimingEnabled)
                phaseTimings = new TickPhaseTimings(commands, admission, advance, prepare, motion, resolve, passageUpdate,
                    recovery, rebuild, avoidance.JobScheduleMilliseconds, avoidance.JobCompletionWaitMilliseconds);
            tick++;
            stepMilliseconds = ElapsedMilliseconds(startTime, Stopwatch.GetTimestamp());
        }

        private static double ElapsedMilliseconds(long start, long end) =>
            (end - start) * (1000d / Stopwatch.Frequency);

        public void InspectUnit(float2 point, float radius)
        {
            ThrowIfDisposed();
            var query = grid.QueryRadius(point, radius);
            var positions = units.Positions;
            inspectedUnit = default;
            double nearest = double.PositiveInfinity;
            while (query.MoveNext())
            {
                int row = query.Current;
                double distance = math.lengthsq((double2)positions[row] - (double2)point);
                var entity = units.GetEntityAtRow(row);
                if (distance < nearest || (distance == nearest && entity.Slot < inspectedUnit.Slot))
                {
                    nearest = distance;
                    inspectedUnit = entity;
                }
            }
        }

        public BattleFrame ReadFrame()
        {
            ThrowIfDisposed();
            units.TryGetRow(inspectedUnit, out int inspectedRow);
            return new BattleFrame(tick, units, squads, grid, inspectedRow, passages, pathSearches, passageOwner,
                combat.Outcome, livingUnits, combat.AttackBuffer, combat.AttackCount, stepMilliseconds,
                avoidance.CandidatesExamined + combat.CandidatesExamined, phaseTimings,
                units.NativePayloadBytes + grid.NativePayloadBytes + avoidance.NativePayloadBytes);
        }

        internal int TargetSearchesLastStep => combat.TargetSearchesThisTick;

        private void ApplyCommands()
        {
            while (commands.TryDequeue(out var command))
            {
                var squad = squads[command.Squad];
                var result = PlanMove(command.Squad, command.Destination);
                float2 destination = result == MoveOrderStatus.Accepted ? command.Destination : squad.Destination;
                if (!squad.Destination.Equals(destination))
                {
                    flexibleTravel[command.Squad] = false;
                    destinationAssigned[command.Squad] = false;
                    ticksOutOfFormation[command.Squad] = 0;
                }
                squads[command.Squad] = new SquadFrame(squad.Team, squad.Center, destination, result, squad.FormationMotion);
            }
        }

        private MoveOrderStatus PlanMove(int index, float2 destination)
        {
            var squad = squads[index];
            if (map == null)
                return MoveOrderStatus.Accepted;

            var spawn = definitions[index];
            bool canMoveDirectly = true;
            for (int member = 0; member < spawn.MemberCount; member++)
            {
                float2 offset = spawn.OffsetAt(member);
                float2 goal = destination + offset;
                if (!map.CanTraverse(destination, goal))
                    return MoveOrderStatus.DestinationBlocked;
                canMoveDirectly &= map.CanTraverse(squad.Center + offset, goal);
            }

            if (DestinationReserved(index, destination))
                return MoveOrderStatus.DestinationOccupied;

            if (passages[index] != null)
            {
                if (squad.Destination.Equals(destination))
                    return MoveOrderStatus.Accepted;
                if (passageOwner == index || !passages[index].RequiresPassage)
                    return MoveOrderStatus.PassageInProgress;
            }
            if (canMoveDirectly)
            {
                passages[index] = null;
                return MoveOrderStatus.Accepted;
            }

            for (int member = 0; member < spawn.MemberCount; member++)
            {
                if (!map.CanTraverse(squad.Center + spawn.OffsetAt(member), squad.Center))
                    return MoveOrderStatus.NoRoute;
            }

            pathSearches++;
            float2[] route = pathfinder.FindRoute(squad.Center, destination);
            if (route == null)
                return MoveOrderStatus.NoRoute;

            var passage = new SquadPassage(route, spawn, map);
            passages[index] = passage;
            if (passage.RequiresPassage)
                passageQueue.Enqueue((index, passage));
            return MoveOrderStatus.Accepted;
        }

        private bool DestinationReserved(int index, float2 destination)
        {
            for (int other = 0; other < squads.Length; other++)
            {
                if (other == index)
                    continue;

                const float diameter = 2 * BattlefieldMap.UnitRadius;
                float2 area = definitions[index].HalfExtents + definitions[other].HalfExtents + diameter;
                if (math.all(math.abs(squads[other].Destination - destination) < area))
                    return true;
            }
            return false;
        }

        private void AdmitPassage()
        {
            if (passageOwner >= 0 && passages[passageOwner] != null)
                return;

            passageOwner = -1;
            while (passageQueue.TryDequeue(out var request))
            {
                if (passages[request.Squad] != request.Route)
                    continue;

                var route = RouteAroundParkedSquads(request.Squad, request.Route);
                if (route == null)
                {
                    var squad = squads[request.Squad];
                    squads[request.Squad] = new SquadFrame(squad.Team, squad.Center, squad.Center, MoveOrderStatus.PassageBlocked);
                    passages[request.Squad] = null;
                    continue;
                }

                passages[request.Squad] = route;
                if (!route.RequiresPassage)
                    continue;

                passageOwner = request.Squad;
                break;
            }
        }

        private SquadPassage RouteAroundParkedSquads(int moving, SquadPassage route)
        {
            List<BattlefieldWall> occupied = null;
            List<BattlefieldWall> formationObstacles = null;
            for (int other = 0; other < squads.Length; other++)
            {
                if (other == moving || passages[other] != null || !squads[other].Center.Equals(squads[other].Destination))
                    continue;

                occupied ??= new List<BattlefieldWall>(map.Walls.ToArray());
                formationObstacles ??= new List<BattlefieldWall>();
                float2 extent = definitions[other].HalfExtents + BattlefieldMap.UnitRadius;
                float2 center = squads[other].Center;
                occupied.Add(new BattlefieldWall(center - extent, center + extent));
                extent += definitions[moving].HalfExtents;
                formationObstacles.Add(new BattlefieldWall(center - extent, center + extent));
            }
            if (occupied == null)
                return route;

            var formationMap = new BattlefieldMap(map.Min, map.Max, formationObstacles.ToArray());
            var points = route.Points;
            for (int index = 1; index < points.Length; index++)
            {
                if (formationMap.CanTraverse(points[index - 1], points[index]))
                    continue;

                var planningMap = new BattlefieldMap(map.Min, map.Max, occupied.ToArray());
                pathSearches++;
                var squad = squads[moving];
                var detour = new SquadPathfinder(planningMap).FindRoute(squad.Center, squad.Destination);
                return detour == null ? null : new SquadPassage(detour, definitions[moving], planningMap);
            }
            return route;
        }

        private void AdvanceSquads()
        {
            for (int index = 0; index < squads.Length; index++)
            {
                var squad = squads[index];
                var passage = passages[index];
                bool queued = passage?.RequiresPassage == true && passageOwner != index;
                if (queued)
                {
                    if (CanApproachPassage(index, passage))
                        passage.Advance(MaxTravel, formationReady[index], false, canEnter: false);
                }
                else if (passage == null || passage.IsInFormation)
                {
                    if (!flexibleTravel[index])
                        flexibleTravel[index] = passage?.IsDeparting == true || MarchCorridorIsObstructed(index, squad, passage);
                    passage?.Advance(MaxTravel, formationReady[index], flexibleTravel[index]);
                }
                float2 center = passage == null
                    ? SquadPassage.MoveTowards(squad.Center, squad.Destination, MaxTravel)
                    : passage.Center;
                if (center.Equals(squad.Destination) && flexibleTravel[index] && !destinationAssigned[index] &&
                    MembersNearDestination(index, squad.Destination))
                {
                    FormationRestoration.Assign(units, index, definitions[index], squad.Destination, map);
                    destinationAssigned[index] = true;
                }

                FormationMotion motion;
                if (queued)
                    motion = center.Equals(squad.Center) && formationReady[index]
                        ? FormationMotion.WaitingForPassage
                        : FormationMotion.Marching;
                else if (passage?.IsInFormation == false)
                    motion = FormationMotion.SingleFile;
                else if (center.Equals(squad.Destination) && squad.Center.Equals(squad.Destination) && formationReady[index])
                {
                    flexibleTravel[index] = false;
                    motion = FormationMotion.Holding;
                }
                else if (center.Equals(squad.Destination) && (destinationAssigned[index] ||
                    (!flexibleTravel[index] && center.Equals(squad.Center))))
                    motion = FormationMotion.Reforming;
                else
                    motion = flexibleTravel[index] ? FormationMotion.Weaving : FormationMotion.Marching;

                squads[index] = new SquadFrame(squad.Team, center, squad.Destination, squad.MoveOrder, motion);
            }
        }

        private bool CanApproachPassage(int index, SquadPassage route)
        {
            if (passageOwner < 0 || route.IsAtMarchLimit)
                return false;

            var owner = passages[passageOwner];
            const float clearance = 2 * BattlefieldMap.UnitRadius + 0.25f;
            float2 start = route.Center;
            float2 next = route.LookAhead(MaxTravel);
            float2 extent = definitions[index].HalfExtents + clearance;
            float2 min = math.min(start, next) - extent;
            float2 max = math.max(start, next) + extent;
            float2 ownerExtent = definitions[passageOwner].HalfExtents;
            if (owner.IntersectsRemainingCorridor(min - ownerExtent, max + ownerExtent))
                return false;

            for (int other = 0; other < squads.Length; other++)
            {
                if (other == index || other == passageOwner)
                    continue;

                float2 center = squads[other].Center;
                float2 bounds = definitions[other].HalfExtents;
                if (math.all(center >= min - bounds & center <= max + bounds))
                    return false;
            }
            return true;
        }

        private bool MarchCorridorIsObstructed(int index, SquadFrame squad, SquadPassage passage)
        {
            const int lookAheadTicks = 6;
            float2 ahead = passage?.LookAhead(MaxTravel * lookAheadTicks) ??
                SquadPassage.MoveTowards(squad.Center, squad.Destination, MaxTravel * lookAheadTicks);
            float2 movement = ahead - squad.Center;
            if (math.lengthsq(movement) < 0.000001f)
                return false;

            var definition = definitions[index];
            if (map != null)
            {
                for (int member = 0; member < definition.MemberCount; member++)
                {
                    float2 slot = definition.OffsetAt(member);
                    if (!map.CanTraverse(squad.Center + slot, ahead + slot))
                        return true;
                }
            }

            float2 extent = definition.HalfExtents + 2 * BattlefieldMap.UnitRadius;
            float range = math.length(extent) + math.length(movement) + MaxTravel * lookAheadTicks;
            var query = grid.QueryRadius(squad.Center, range);
            var positions = units.Positions;
            var velocities = units.Velocities;
            var slots = units.Formations;
            while (query.MoveNext())
            {
                int row = query.Current;
                if (slots[row].Squad == index)
                    continue;

                float2 relative = positions[row] - squad.Center;
                float2 relativeTravel = velocities[row] * (lookAheadTicks * TickSeconds) - movement;
                if (BattlefieldMap.IntersectsBox(relative, relativeTravel, -extent, extent))
                    return true;
            }
            return false;
        }

        private bool MembersNearDestination(int index, float2 destination)
        {
            var positions = units.Positions;
            var slots = units.Formations;
            float2 area = definitions[index].HalfExtents + 1.5f;
            for (int row = 0; row < slots.Length; row++)
            {
                if (slots[row].Squad == index && math.any(math.abs(positions[row] - destination) > area))
                    return false;
            }
            return true;
        }

        private void CommitUnitMotion()
        {
            var positions = units.Positions;
            var formations = units.Formations;
            for (int row = 0; row < units.Count; row++)
            {
                var slot = formations[row];
                var squad = squads[slot.Squad];
                var passage = passages[slot.Squad];
                float2 current = positions[row];
                bool engaged = combat.IsEngaged(slot.Squad);
                bool hasTarget = engaged && combat.HasTarget(row);
                if (hasTarget)
                    targets[row] = combat.MovementTarget(row);
                else if (engaged)
                    targets[row] = current;
                else if (squad.FormationMotion == FormationMotion.Weaving)
                    targets[row] = WeavingTarget(current, slot, squad, passage);
                else
                    targets[row] = passage?.Target(slot.Member, slot.Offset, MaxTravel) ?? squad.Center + slot.Offset;
                float2 preferred = SquadPassage.MoveTowards(current, targets[row], MaxTravel);
                avoidance.SetPreferred(row, current, preferred,
                    engaged ? FormationMotion.Weaving : squad.FormationMotion, map);
            }

            avoidance.Solve(positions, units.Velocities, formations, grid, map);
            Array.Fill(formationReady, true);
            for (int row = 0; row < units.Count; row++)
            {
                var slot = formations[row];
                float2 move = avoidance.GetDisplacement(row);
                float2 position = positions[row] + move;
                units.CommitMotion(row, position, move / TickSeconds);
                passages[slot.Squad]?.CommitMember(slot.Member, position, targets[row]);
                var route = passages[slot.Squad];
                float2 reference = route?.IsInFormation == false ? targets[row] : squads[slot.Squad].Center + slot.Offset;
                if (!combat.IsEngaged(slot.Squad))
                    formationReady[slot.Squad] &= math.distancesq(position, reference) <= 0.00000001f;
            }

            for (int squad = 0; squad < squads.Length; squad++)
            {
                if (combat.IsEngaged(squad))
                {
                    var frame = squads[squad];
                    squads[squad] = new SquadFrame(frame.Team, frame.Center, frame.Destination,
                        frame.MoveOrder, FormationMotion.Engaged);
                }
            }
        }

        private float2 WeavingTarget(float2 position, FormationSlot slot, SquadFrame squad, SquadPassage passage)
        {
            if (passage == null)
                return DetourAroundParkedSquads(slot.Squad, position, squad.Destination + slot.Offset);

            const float lookAhead = MaxTravel * 4;
            float2 ahead = passage.LookAhead(lookAhead);
            if (passage.IsAtMarchLimit || ahead.Equals(squad.Destination))
                return ahead + slot.Offset;

            float2 forward = math.normalizesafe(ahead - squad.Center);
            float2 lateral = new float2(-forward.y, forward.x);
            float width = math.dot(math.abs(lateral), definitions[slot.Squad].HalfExtents);
            float offset = math.clamp(math.dot(position - squad.Center, lateral), -width, width);
            float2 target = ahead + lateral * offset;
            return map.CanTraverse(position, target) ? target : ahead;
        }

        private float2 DetourAroundParkedSquads(int squad, float2 start, float2 goal)
        {
            const float clearance = 2 * BattlefieldMap.UnitRadius;
            for (int other = 0; other < squads.Length; other++)
            {
                if (other == squad || squads[other].FormationMotion != FormationMotion.Holding ||
                    definitions[other].Spacing >= 2 * clearance)
                    continue;

                float2 center = squads[other].Center;
                float2 extent = definitions[other].HalfExtents + clearance;
                float2 min = center - extent;
                float2 max = center + extent;
                if (!BattlefieldMap.IntersectsBox(start, goal - start, min, max) ||
                    !math.any(start < min | start > max))
                    continue;

                goal = DetourAroundBox(start, goal, min, max);
            }
            return goal;
        }

        private float2 DetourAroundBox(float2 start, float2 goal, float2 min, float2 max)
        {
            float2 lower = min - 0.15f;
            float2 upper = max + 0.15f;
            Span<float2> corners = stackalloc float2[4]
            {
                lower, new float2(lower.x, upper.y), upper, new float2(upper.x, lower.y)
            };
            float best = float.PositiveInfinity;
            float2 waypoint = goal;
            for (int first = 0; first < corners.Length; first++)
            {
                float2 entry = corners[first];
                if (math.distancesq(start, entry) < 0.01f || !ClearOfBox(start, entry, min, max))
                    continue;

                for (int last = 0; last < corners.Length; last++)
                {
                    float2 exit = corners[last];
                    if (!ClearOfBox(entry, exit, min, max) || !ClearOfBox(exit, goal, min, max))
                        continue;

                    float length = math.distance(start, entry) + math.distance(entry, exit) + math.distance(exit, goal);
                    if (length < best)
                    {
                        best = length;
                        waypoint = entry;
                    }
                }
            }
            return waypoint;
        }

        private bool ClearOfBox(float2 start, float2 goal, float2 min, float2 max) =>
            !BattlefieldMap.IntersectsBox(start, goal - start, min, max) && (map == null || map.CanTraverse(start, goal));

        private void UpdatePassages()
        {
            for (int index = 0; index < passages.Length; index++)
            {
                var passage = passages[index];
                if (passage == null)
                    continue;

                if (passage.FinishTick())
                {
                    var formations = units.Formations;
                    for (int row = 0; row < units.Count; row++)
                    {
                        var slot = formations[row];
                        if (slot.Squad == index)
                            units.SetFormationSlot(row, passage.ReformedSlot(slot));
                    }
                }
                if (passage.IsComplete)
                {
                    passages[index] = null;
                    if (passageOwner == index)
                        passageOwner = -1;
                }
            }
        }

        private void RestoreStalledFormations()
        {
            const int retryAfter = 40;
            for (int squad = 0; squad < squads.Length; squad++)
            {
                var route = passages[squad];
                var frame = squads[squad];
                bool canRestore = route != null ? route.IsInFormation && route.IsAtMarchLimit
                    : frame.Center.Equals(frame.Destination);
                if (formationReady[squad] || !canRestore)
                {
                    ticksOutOfFormation[squad] = 0;
                    continue;
                }
                if (++ticksOutOfFormation[squad] == retryAfter)
                {
                    FormationRestoration.Assign(units, squad, definitions[squad], route?.Center ?? frame.Center, map);
                    ticksOutOfFormation[squad] = 0;
                }
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(BattleSimulation));
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            commands.Clear();
            passageQueue.Clear();
            grid.Dispose();
            units.Dispose();
            avoidance.Dispose();
        }
    }
}
