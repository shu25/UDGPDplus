namespace UDroneGamePadDriver.Next;

internal sealed record JoystickState(int[] Axes, uint Buttons)
{
	public bool IsButtonDown(int index)
	{
		if (index >= 0 && index < 32)
		{
			return (Buttons & (uint)(1 << index)) != 0;
		}
		return false;
	}
}
