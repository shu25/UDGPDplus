using UDroneGamePadDriver.Next;

static void Expect(bool[] actual, params int[] activeRows)
{
	HashSet<int> expected = new(activeRows);
	for (int i = 0; i < actual.Length; i++)
		if (actual[i] != expected.Contains(i)) throw new Exception($"row {i}: expected {expected.Contains(i)}, got {actual[i]}");
}

ActionInputGate gate = new();
Expect(gate.Apply(new[] { false, false, true, true, false, false }), 2, 3);
Expect(gate.Apply(new[] { false, false, true, true, true, false }), 2, 3, 4);
Expect(gate.Apply(new[] { false, false, false, true, true, false }), 3, 4);
Expect(gate.Apply(new[] { false, false, false, false, false, false }));

gate.Reset();
Expect(gate.Apply(new[] { true, true, true, true, false, false }), 0, 1);
Expect(gate.Apply(new[] { false, true, true, true, false, false }), 1);
Expect(gate.Apply(new[] { false, false, true, true, false, false }), 2, 3);

gate.Reset();
Expect(gate.Apply(new[] { false, true, false, true, false, false }), 1);
Expect(gate.Apply(new[] { true, true, false, true, false, false }), 0, 1);
Expect(gate.Apply(new[] { false, false, false, false, false, false }));

Console.WriteLine("Simultaneous action and reset exclusivity checks passed.");

if (!ResetPulsePolicy.IsPulseAction(ButtonAction.Reset) ||
	!ResetPulsePolicy.IsPulseAction(ButtonAction.TimeAttackReset) ||
	ResetPulsePolicy.IsPulseAction(ButtonAction.FlipOver) ||
	ResetPulsePolicy.ReleaseDelayMs != 80)
	throw new Exception("Reset pulse policy check failed.");

Console.WriteLine("Reset pulse policy checks passed.");

AxisIdlePolicy idle = new();
int[] centered = Enumerable.Repeat(32768, 8).ToArray();
if (!idle.ShouldSend(centered, 0, true, 1, 1500)) throw new Exception("First idle sample must send.");
int[] noise = centered.ToArray();
noise[0] += 500;
if (!idle.ShouldSend(noise, 1499, true, 1, 1500)) throw new Exception("Noise must send before idle delay.");
if (idle.ShouldSend(noise, 1500, true, 1, 1500) || !idle.IsSleeping) throw new Exception("Stable noise must sleep after configured delay.");
int[] moved = noise.ToArray();
moved[0] += 700;
if (!idle.ShouldSend(moved, 1501, true, 1, 1500) || idle.IsSleeping) throw new Exception("Large movement must wake immediately.");
if (!idle.ShouldSend(moved, 5000, false, 1, 1500)) throw new Exception("Disabled policy must always send.");

Console.WriteLine("Axis idle policy checks passed.");
