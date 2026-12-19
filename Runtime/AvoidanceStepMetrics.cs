namespace BattleScale.Simulation
{
public readonly struct AvoidanceStepMetrics
{
	public double ChooseMilliseconds { get; }

	public double NeighborSearchMilliseconds { get; }

	public long NeighborCandidates { get; }

	public double OrcaSolveMilliseconds { get; }

	public long OrcaDirectSolves { get; }

	public long OrcaFallbacks { get; }

	public long OrcaTrySolveCalls { get; }

	public double ConflictClosureMilliseconds { get; }

	public long ConflictSweeps { get; }

	public long ConflictCandidates { get; }

	public double RecoveryMilliseconds { get; }

	public long RecoveryAttempts { get; }

	public long RecoveryCandidates { get; }

	public double ParallelScheduleCompleteMilliseconds { get; }

	public double ChooseWallMilliseconds { get; }

	public double ConstraintSampleMilliseconds { get; }
	public int SampledOrcaRows { get; }

	public AvoidanceStepMetrics(double chooseMilliseconds, double neighborSearchMilliseconds, long neighborCandidates, double orcaSolveMilliseconds, long orcaDirectSolves, long orcaFallbacks, long orcaTrySolveCalls, double conflictClosureMilliseconds, long conflictSweeps, long conflictCandidates, double recoveryMilliseconds, long recoveryAttempts, long recoveryCandidates)
		: this(chooseMilliseconds, neighborSearchMilliseconds, neighborCandidates, orcaSolveMilliseconds, orcaDirectSolves, orcaFallbacks, orcaTrySolveCalls, conflictClosureMilliseconds, conflictSweeps, conflictCandidates, recoveryMilliseconds, recoveryAttempts, recoveryCandidates, 0.0, 0.0)
	{
	}

	public AvoidanceStepMetrics(double chooseMilliseconds, double neighborSearchMilliseconds, long neighborCandidates, double orcaSolveMilliseconds, long orcaDirectSolves, long orcaFallbacks, long orcaTrySolveCalls, double conflictClosureMilliseconds, long conflictSweeps, long conflictCandidates, double recoveryMilliseconds, long recoveryAttempts, long recoveryCandidates, double parallelScheduleCompleteMilliseconds)
		: this(chooseMilliseconds, neighborSearchMilliseconds, neighborCandidates, orcaSolveMilliseconds, orcaDirectSolves, orcaFallbacks, orcaTrySolveCalls, conflictClosureMilliseconds, conflictSweeps, conflictCandidates, recoveryMilliseconds, recoveryAttempts, recoveryCandidates, parallelScheduleCompleteMilliseconds, 0.0)
	{
	}

	public AvoidanceStepMetrics(double chooseMilliseconds, double neighborSearchMilliseconds, long neighborCandidates, double orcaSolveMilliseconds, long orcaDirectSolves, long orcaFallbacks, long orcaTrySolveCalls, double conflictClosureMilliseconds, long conflictSweeps, long conflictCandidates, double recoveryMilliseconds, long recoveryAttempts, long recoveryCandidates, double parallelScheduleCompleteMilliseconds, double chooseWallMilliseconds,
		double constraintSampleMilliseconds = 0, int sampledOrcaRows = 0)
	{
		ChooseMilliseconds = chooseMilliseconds;
		NeighborSearchMilliseconds = neighborSearchMilliseconds;
		NeighborCandidates = neighborCandidates;
		OrcaSolveMilliseconds = orcaSolveMilliseconds;
		OrcaDirectSolves = orcaDirectSolves;
		OrcaFallbacks = orcaFallbacks;
		OrcaTrySolveCalls = orcaTrySolveCalls;
		ConflictClosureMilliseconds = conflictClosureMilliseconds;
		ConflictSweeps = conflictSweeps;
		ConflictCandidates = conflictCandidates;
		RecoveryMilliseconds = recoveryMilliseconds;
		RecoveryAttempts = recoveryAttempts;
		RecoveryCandidates = recoveryCandidates;
		ParallelScheduleCompleteMilliseconds = parallelScheduleCompleteMilliseconds;
		ChooseWallMilliseconds = chooseWallMilliseconds;
		ConstraintSampleMilliseconds = constraintSampleMilliseconds;
		SampledOrcaRows = sampledOrcaRows;
	}
}
}
