using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal static class FormationRestoration
{
	public static void Assign(UnitStore units, int squad, SquadSpawn definition, float2 center, BattlefieldMap map)
	{
		int memberCount = definition.MemberCount;
		int[] array = new int[memberCount];
		NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
		int num = 0;
		for (int i = 0; i < formations.Length; i++)
		{
			if (formations[i].Squad == squad)
			{
				array[num++] = i;
			}
		}
		if (num != memberCount)
		{
			return;
		}
		NativeArray<float2>.ReadOnly positions = units.Positions;
		double[,] array2 = new double[memberCount, memberCount];
		for (int j = 0; j < memberCount; j++)
		{
			for (int k = 0; k < memberCount; k++)
			{
				float2 @float = positions[array[j]];
				float2 float2 = center + definition.OffsetAt(k);
				double num2 = math.distancesq((double2)@float, (double2)float2);
				array2[j, k] = ((map == null || map.CanTraverse(@float, float2)) ? num2 : (num2 + 1000000000000.0));
			}
		}
		int[] array3 = new int[memberCount + 1];
		int[] array4 = new int[memberCount + 1];
		double[] array5 = new double[memberCount + 1];
		double[] array6 = new double[memberCount + 1];
		double[] array7 = new double[memberCount + 1];
		bool[] array8 = new bool[memberCount + 1];
		for (int l = 1; l <= memberCount; l++)
		{
			Array.Clear(array8, 0, array8.Length);
			Array.Fill(array7, double.PositiveInfinity);
			array3[0] = l;
			int num3 = 0;
			do
			{
				array8[num3] = true;
				int num4 = array3[num3];
				int num5 = 0;
				double num6 = double.PositiveInfinity;
				for (int m = 1; m <= memberCount; m++)
				{
					if (!array8[m])
					{
						double num7 = array2[num4 - 1, m - 1] - array5[num4] - array6[m];
						if (num7 < array7[m])
						{
							array7[m] = num7;
							array4[m] = num3;
						}
						if (array7[m] < num6)
						{
							num6 = array7[m];
							num5 = m;
						}
					}
				}
				for (int n = 0; n <= memberCount; n++)
				{
					if (array8[n])
					{
						array5[array3[n]] += num6;
						array6[n] -= num6;
					}
					else
					{
						array7[n] -= num6;
					}
				}
				num3 = num5;
			}
			while (array3[num3] != 0);
			while (num3 != 0)
			{
				array3[num3] = array3[array4[num3]];
				num3 = array4[num3];
			}
		}
		for (int num8 = 1; num8 <= memberCount; num8++)
		{
			units.SetFormationSlot(array[array3[num8] - 1], new FormationSlot(squad, definition.OffsetAt(num8 - 1), num8 - 1));
		}
	}
}
}
