namespace BattleScale.Simulation
{
public readonly struct BattleStepMetrics
{
	public double TargetPreparationMilliseconds { get; }

	public long TargetPreparationCandidates { get; }

	public double UnitMotionMilliseconds { get; }

	public long UnitMotionCandidates { get; }

	public double PreferredTargetMilliseconds { get; }

	public double AvoidanceSolveMilliseconds { get; }

	public double PositionCommitMilliseconds { get; }

	public double CombatResolveMilliseconds { get; }

	public long CombatResolveCandidates { get; }

	public double GridAndRemainingMilliseconds { get; }

	public long GridAndRemainingCandidates { get; }

	public AvoidanceStepMetrics Avoidance { get; }

	public BattleStepMetrics(double targetPreparationMilliseconds, long targetPreparationCandidates, double unitMotionMilliseconds, long unitMotionCandidates, double combatResolveMilliseconds, long combatResolveCandidates, double gridAndRemainingMilliseconds, long gridAndRemainingCandidates, AvoidanceStepMetrics avoidance)
		: this(targetPreparationMilliseconds, targetPreparationCandidates, unitMotionMilliseconds, unitMotionCandidates, combatResolveMilliseconds, combatResolveCandidates, gridAndRemainingMilliseconds, gridAndRemainingCandidates, 0.0, 0.0, 0.0, avoidance)
	{
	}

	public BattleStepMetrics(double targetPreparationMilliseconds, long targetPreparationCandidates, double unitMotionMilliseconds, long unitMotionCandidates, double combatResolveMilliseconds, long combatResolveCandidates, double gridAndRemainingMilliseconds, long gridAndRemainingCandidates, double preferredTargetMilliseconds, double avoidanceSolveMilliseconds, double positionCommitMilliseconds, AvoidanceStepMetrics avoidance)
	{
		TargetPreparationMilliseconds = targetPreparationMilliseconds;
		TargetPreparationCandidates = targetPreparationCandidates;
		UnitMotionMilliseconds = unitMotionMilliseconds;
		UnitMotionCandidates = unitMotionCandidates;
		PreferredTargetMilliseconds = preferredTargetMilliseconds;
		AvoidanceSolveMilliseconds = avoidanceSolveMilliseconds;
		PositionCommitMilliseconds = positionCommitMilliseconds;
		CombatResolveMilliseconds = combatResolveMilliseconds;
		CombatResolveCandidates = combatResolveCandidates;
		GridAndRemainingMilliseconds = gridAndRemainingMilliseconds;
		GridAndRemainingCandidates = gridAndRemainingCandidates;
		Avoidance = avoidance;
	}
}
}
