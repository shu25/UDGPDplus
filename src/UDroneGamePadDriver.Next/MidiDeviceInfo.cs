namespace UDroneGamePadDriver.Next;

internal sealed record MidiDeviceInfo(int Id, string Name)
{
	public override string ToString()
	{
		return $"{Id}: {Name}";
	}
}
