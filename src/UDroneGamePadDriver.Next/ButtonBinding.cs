using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace UDroneGamePadDriver.Next;

internal sealed class ButtonBinding
{
	public ActionInputKind InputKind { get; set; }

	public int Button { get; set; }

	public int Axis { get; set; }

	public int RangeMinPercent { get; set; } = 75;

	public int RangeMaxPercent { get; set; } = 100;

	public ButtonAction Action { get; set; } = ButtonAction.CustomNote;

	public bool Enabled { get; set; } = true;

	public int MidiChannel { get; set; } = 1;

	public int Note { get; set; }

	public bool Momentary { get; set; } = true;

	public static List<ButtonBinding> Defaults()
	{
		int num = 6;
		List<ButtonBinding> list = new List<ButtonBinding>(num);
		CollectionsMarshal.SetCount(list, num);
		Span<ButtonBinding> span = CollectionsMarshal.AsSpan(list);
		int num2 = 0;
		span[num2] = new ButtonBinding
		{
			Action = ButtonAction.Reset,
			Button = 0,
			MidiChannel = 1
		};
		num2++;
		span[num2] = new ButtonBinding
		{
			Action = ButtonAction.TimeAttackReset,
			Button = 0,
			MidiChannel = 3
		};
		num2++;
		span[num2] = new ButtonBinding
		{
			Action = ButtonAction.FlipOver,
			Button = 1,
			MidiChannel = 2
		};
		num2++;
		span[num2] = new ButtonBinding
		{
			Action = ButtonAction.Fire,
			Button = 3,
			MidiChannel = 4,
			Note = 1
		};
		num2++;
		span[num2] = new ButtonBinding
		{
			Action = ButtonAction.CustomNote,
			Button = 4,
			Note = 64,
			Enabled = false
		};
		num2++;
		span[num2] = new ButtonBinding
		{
			Action = ButtonAction.CustomNote,
			Button = 5,
			Note = 65,
			Enabled = false
		};
		num2++;
		return list;
	}
}
