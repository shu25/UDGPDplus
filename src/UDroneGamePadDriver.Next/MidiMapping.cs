namespace UDroneGamePadDriver.Next;

// Reserved for the hidden advanced mapping mode. Keeping this independent from
// UDrone's fixed actions lets a later UI expose arbitrary controller-to-MIDI routes
// without migrating the normal button settings again.
internal sealed class MidiMapping
{
	public bool Enabled { get; set; }
	public string Name { get; set; } = "Mapping";
	public ActionInputKind InputKind { get; set; }
	public int Button { get; set; }
	public int Axis { get; set; }
	public int RangeMinPercent { get; set; }
	public int RangeMaxPercent { get; set; } = 100;
	public MidiMessageKind MessageKind { get; set; }
	public int MidiChannel { get; set; } = 1;
	public int Number { get; set; }
	public bool Momentary { get; set; } = true;
}

internal enum MidiMessageKind
{
	Note,
	ControlChange,
	Legacy14BitAxis
}
