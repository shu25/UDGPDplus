namespace UDroneGamePadDriver.Next;

internal static class ResetPulsePolicy
{
	// Long enough for VRChat/Udon to observe, while still sending only one ON
	// and one OFF MIDI message per physical press.
	public const int ReleaseDelayMs = 80;

	public static bool IsPulseAction(ButtonAction action) =>
		action is ButtonAction.Reset or ButtonAction.TimeAttackReset;
}
