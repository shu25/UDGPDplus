namespace UDroneGamePadDriver.Next;

internal sealed record JoystickDeviceInfo(InputSourceKind Kind, int Id, string Name, int Axes, int Buttons)
{
	public override string ToString()
	{
		return $"{Kind} {Id}: {Name} ({Axes} axes, {Buttons} buttons)";
	}
}
