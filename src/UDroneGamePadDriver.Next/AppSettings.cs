using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace UDroneGamePadDriver.Next;

internal sealed class AppSettings
{
	public string Language { get; set; } = "ja";

	public InputSourceKind DeviceKind { get; set; }

	public int DeviceId { get; set; }

	public int MidiDeviceId { get; set; } = -1;

	public int MidiChannel { get; set; } = 1;

	public bool MidiOutputEnabled { get; set; } = true;

	// Create the built-in virtual MIDI port (UDGPD) at startup so loopMIDI
	// does not need to be running. Requires the teVirtualMIDI driver to be
	// installed once; see docs/VIRTUAL_MIDI.md.
	public bool AutoCreateVirtualMidiPort { get; set; } = true;

	public bool SendVrcHeartbeat { get; set; }

	public string ModePreset { get; set; } = "mode2";

	public int PollIntervalMs { get; set; } = 10;

	public int DeadZonePercent { get; set; } = 3;

	public int SmoothingPercent { get; set; }

	public bool SleepAxisOutputWhenIdle { get; set; } = true;

	public int AxisIdleThresholdPercent { get; set; } = 1;

	public int AxisIdleDelayMs { get; set; } = 1000;

	public List<AxisBinding> Axes { get; set; } = AxisBinding.Defaults();

	public List<ButtonBinding> Buttons { get; set; } = ButtonBinding.Defaults();

	public bool ShowAdvancedMidiMappings { get; set; }

	public List<MidiMapping> AdvancedMidiMappings { get; set; } = new();

	public static string SettingsPath
	{
		get
		{
			string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UDroneGamePadDriver.Next");
			Directory.CreateDirectory(text);
			return Path.Combine(text, "settings.json");
		}
	}

	public static AppSettings Load()
	{
		try
		{
			if (File.Exists(SettingsPath))
			{
				AppSettings appSettings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath).Replace("\"DeviceKind\": \"Joystick\"", "\"DeviceKind\": \"Winmm\""));
				if (appSettings != null)
				{
					appSettings.EnsureDefaults();
					return appSettings;
				}
			}
		}
		catch
		{
		}
		AppSettings appSettings2 = new AppSettings();
		appSettings2.ApplyPreset("mode2");
		return appSettings2;
	}

	public void Save()
	{
		string contents = JsonSerializer.Serialize(this, new JsonSerializerOptions
		{
			WriteIndented = true
		});
		File.WriteAllText(SettingsPath, contents);
	}

	public void EnsureDefaults()
	{
		if (Axes == null)
		{
			List<AxisBinding> list = (Axes = AxisBinding.Defaults());
		}
		if (Buttons == null)
		{
			List<ButtonBinding> list3 = (Buttons = ButtonBinding.Defaults());
		}
		AdvancedMidiMappings ??= new List<MidiMapping>();
		foreach (MidiMapping mapping in AdvancedMidiMappings)
		{
			mapping.Button = Math.Clamp(mapping.Button, 0, 31);
			mapping.Axis = Math.Clamp(mapping.Axis, 0, 7);
			mapping.RangeMinPercent = Math.Clamp(mapping.RangeMinPercent, 0, 100);
			mapping.RangeMaxPercent = Math.Clamp(mapping.RangeMaxPercent, 0, 100);
			mapping.MidiChannel = Math.Clamp(mapping.MidiChannel, 1, 16);
			mapping.Number = Math.Clamp(mapping.Number, 0, 127);
		}
		MidiChannel = Math.Clamp(MidiChannel, 1, 16);
		DeadZonePercent = Math.Clamp(DeadZonePercent, 0, 25);
		SmoothingPercent = Math.Clamp(SmoothingPercent, 0, 95);
		AxisIdleThresholdPercent = Math.Clamp(AxisIdleThresholdPercent, 0, 10);
		AxisIdleDelayMs = Math.Clamp(AxisIdleDelayMs, 100, 60000);
		// Retained only so older settings.json files remain readable. The old
		// heartbeat packet was identical to Reset release and is no longer sent.
		SendVrcHeartbeat = false;
		if (Axes.Count == 0)
		{
			Axes = AxisBinding.Defaults();
		}
		if (Buttons.Count == 0)
		{
			Buttons = ButtonBinding.Defaults();
		}
		string text = DeviceKind.ToString();
		if (text == "Joystick")
		{
			DeviceKind = InputSourceKind.Winmm;
		}
		// Flight controls favor reliable low-latency delivery over CPU savings.
		PollIntervalMs = 10;
		if (SmoothingPercent == 15)
		{
			SmoothingPercent = 0;
		}
		foreach (ButtonBinding button2 in Buttons)
		{
			int button = button2.Button;
			if ((button < 0 || button >= 32) ? true : false)
			{
				button2.Button = 0;
			}
			button = button2.Axis;
			if ((button < 0 || button >= 8) ? true : false)
			{
				button2.Axis = 0;
			}
			button2.RangeMinPercent = Math.Clamp(button2.RangeMinPercent, 0, 100);
			button2.RangeMaxPercent = Math.Clamp(button2.RangeMaxPercent, 0, 100);
			if (button2.Action == ButtonAction.Fire && button2.MidiChannel == 2 && button2.Note == 1)
			{
				button2.MidiChannel = 4;
			}
		}
		List<ButtonBinding> oldButtons = Buttons;
		Queue<ButtonBinding> custom = new Queue<ButtonBinding>(oldButtons.Where((ButtonBinding b) => b.Action == ButtonAction.CustomNote));
		Buttons = ButtonBinding.Defaults().Select(delegate(ButtonBinding fallback)
		{
			ButtonBinding buttonBinding2;
			if (fallback.Action != ButtonAction.CustomNote)
			{
				buttonBinding2 = oldButtons.FirstOrDefault((ButtonBinding b) => b.Action == fallback.Action);
				if (buttonBinding2 == null)
				{
					return fallback;
				}
			}
			else
			{
				if (custom.Count <= 0)
				{
					return fallback;
				}
				buttonBinding2 = custom.Dequeue();
			}
			return buttonBinding2;
		}).ToList();
		foreach (ButtonBinding button3 in Buttons)
		{
			ButtonBinding buttonBinding = button3;
			buttonBinding.MidiChannel = button3.Action switch
			{
				ButtonAction.Reset => 1, 
				ButtonAction.TimeAttackReset => 3, 
				ButtonAction.FlipOver => 2, 
				ButtonAction.Fire => 4, 
				_ => Math.Clamp(button3.MidiChannel, 1, 16), 
			};
			button3.Note = Math.Clamp(button3.Note, 0, 127);
			if (button3.Action is ButtonAction.Reset or ButtonAction.TimeAttackReset)
				button3.Momentary = true;
		}
		Axes = (from fallback in AxisBinding.Defaults()
			select Axes.FirstOrDefault((AxisBinding a) => a.Target == fallback.Target) ?? fallback).ToList();
		foreach (AxisBinding axis in Axes)
		{
			axis.SourceAxis = Math.Clamp(axis.SourceAxis, 0, 7);
			axis.MidiChannel = Math.Clamp(axis.MidiChannel, 1, 16);
			axis.Min = Math.Clamp(axis.Min, 0, 65534);
			axis.Max = Math.Clamp(axis.Max, axis.Min + 1, 65535);
			axis.Center = Math.Clamp(axis.Center, axis.Min, axis.Max);
		}
	}

	public void ApplyPreset(string preset)
	{
		ModePreset = preset;
		Axes = AxisBinding.Defaults();
		AxisBinding axisBinding = Axes[0];
		AxisBinding axisBinding2 = Axes[1];
		AxisBinding axisBinding3 = Axes[2];
		AxisBinding axisBinding4 = Axes[3];
		foreach (AxisBinding axis in Axes)
		{
			axis.Invert = false;
		}
		axisBinding.Target = AxisTarget.Yaw;
		axisBinding2.Target = AxisTarget.Throttle;
		axisBinding3.Target = AxisTarget.Roll;
		axisBinding4.Target = AxisTarget.Pitch;
		axisBinding.MidiChannel = 1;
		axisBinding2.MidiChannel = 2;
		axisBinding3.MidiChannel = 3;
		axisBinding4.MidiChannel = 4;
		axisBinding.SourceAxis = 5;
		switch (preset)
		{
		case "mode1":
			axisBinding.SourceAxis = 5;
			axisBinding2.SourceAxis = 1;
			axisBinding3.SourceAxis = 0;
			axisBinding4.SourceAxis = 2;
			break;
		case "mode3":
			axisBinding.SourceAxis = 0;
			axisBinding2.SourceAxis = 1;
			axisBinding3.SourceAxis = 5;
			axisBinding4.SourceAxis = 2;
			break;
		case "mode4":
			axisBinding.SourceAxis = 0;
			axisBinding2.SourceAxis = 2;
			axisBinding3.SourceAxis = 5;
			axisBinding4.SourceAxis = 1;
			break;
		default:
			axisBinding.SourceAxis = 3;
			axisBinding2.SourceAxis = 2;
			axisBinding3.SourceAxis = 0;
			axisBinding4.SourceAxis = 1;
			break;
		}
	}
}
