using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace UDroneGamePadDriver.Next;

internal sealed class AxisBinding
{
	public AxisTarget Target { get; set; }

	public int SourceAxis { get; set; }

	public int MidiChannel { get; set; } = 1;

	public int MidiCc { get; set; }

	public bool Enabled { get; set; } = true;

	public bool Invert { get; set; }

	public int Min { get; set; }

	public int Center { get; set; } = 32767;

	public int Max { get; set; } = 65535;

	public static List<AxisBinding> Defaults()
	{
		int num = 4;
		List<AxisBinding> list = new List<AxisBinding>(num);
		CollectionsMarshal.SetCount(list, num);
		Span<AxisBinding> span = CollectionsMarshal.AsSpan(list);
		int num2 = 0;
		span[num2] = new AxisBinding
		{
			Target = AxisTarget.Yaw,
			SourceAxis = 3,
			MidiChannel = 1,
			MidiCc = 64
		};
		num2++;
		span[num2] = new AxisBinding
		{
			Target = AxisTarget.Throttle,
			SourceAxis = 2,
			MidiChannel = 2,
			MidiCc = 64
		};
		num2++;
		span[num2] = new AxisBinding
		{
			Target = AxisTarget.Roll,
			SourceAxis = 0,
			MidiChannel = 3,
			MidiCc = 64
		};
		num2++;
		span[num2] = new AxisBinding
		{
			Target = AxisTarget.Pitch,
			SourceAxis = 1,
			MidiChannel = 4,
			MidiCc = 64
		};
		num2++;
		return list;
	}
}
