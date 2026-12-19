using System;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
public interface IBattleSimulation : IDisposable
{
	bool TryQueueMove(int squad, float2 destination);

	bool TryRecruit(int squad, int memberCount);

	bool StartBattle();

	void InspectUnit(float2 point, float radius);

	void Step();

	BattleFrame ReadFrame();
}
}
