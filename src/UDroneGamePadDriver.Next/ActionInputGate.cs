using System;
using System.Collections.Generic;

namespace UDroneGamePadDriver.Next;

internal sealed class ActionInputGate
{
	public bool[] Apply(IReadOnlyList<bool> rawInputs)
	{
		bool resetActive = (rawInputs.Count > 0 && rawInputs[0]) ||
			(rawInputs.Count > 1 && rawInputs[1]);
		bool[] result = new bool[rawInputs.Count];
		for (int i = 0; i < result.Length; i++)
			result[i] = rawInputs[i] && (!resetActive || i is 0 or 1);
		return result;
	}

	public void Reset()
	{
	}
}
