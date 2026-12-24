using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace UDroneGamePadDriver.Next;

// Sends MIDI to an existing WinMM output device selected by the user.
//
// UDGPD+ does not create a virtual MIDI port itself. The intended setup is
// a loopback port created beforehand with loopMIDI (or an equivalent tool),
// named UDGPD by default: UDGPD+ sends to that output, and VRChat opens
// the same port as a MIDI input with --midi=UDGPD. See docs/CONNECTION.md.
//
// A self-built virtual MIDI driver / automatic port creation was explored
// and is on hold; see the README for the background.
internal sealed class MidiOutput : IDisposable
{
	// Recommended name for the loopback port the user creates in loopMIDI.
	// VRChat matches --midi=<name> as a partial, case-insensitive match,
	// so a unique name avoids opening the wrong port.
	public const string DefaultPortName = "UDGPD";

	private nint handle = IntPtr.Zero;

	private int deviceId = -2;

	public bool IsOpen => handle != IntPtr.Zero;

	// Send failures are recorded, never retried blindly: re-sending a
	// button ON/OFF pulse could toggle the receiver twice.
	public int SendErrorCount { get; private set; }

	public int LastSendErrorCode { get; private set; }

	public static List<MidiDeviceInfo> ListDevices()
	{
		List<MidiDeviceInfo> list = new List<MidiDeviceInfo>();
		int num = NativeMethods.midiOutGetNumDevs();
		for (int i = 0; i < num; i++)
		{
			MidiOutCaps caps = default(MidiOutCaps);
			if (NativeMethods.midiOutGetDevCaps(i, ref caps, (uint)Marshal.SizeOf<MidiOutCaps>()) == 0)
			{
				list.Add(new MidiDeviceInfo(i, string.IsNullOrWhiteSpace(caps.szPname) ? $"MIDI {i}" : caps.szPname));
			}
		}
		return list;
	}

	// All outputs whose name matches exactly (case-insensitive). When more
	// than one output shares the name, callers must not auto-select by
	// enumeration order: the ports cannot be told apart by name alone, and
	// VRChat's partial name match could open a different one than we send
	// to. The user picks manually in that case.
	public static List<MidiDeviceInfo> FindOutputsByName(string name)
	{
		List<MidiDeviceInfo> matches = new List<MidiDeviceInfo>();
		foreach (MidiDeviceInfo device in ListDevices())
		{
			if (string.Equals(device.Name, name, StringComparison.OrdinalIgnoreCase))
			{
				matches.Add(device);
			}
		}
		return matches;
	}

	public void Open(int newDeviceId)
	{
		if (newDeviceId != deviceId || handle == IntPtr.Zero)
		{
			Close();
			deviceId = newDeviceId;
			if (newDeviceId >= 0 && NativeMethods.midiOutOpen(out handle, newDeviceId, IntPtr.Zero, IntPtr.Zero, 0) != 0)
			{
				handle = IntPtr.Zero;
			}
		}
	}

	public void SendControlChange(int channel, int controller, int value)
	{
		if (IsOpen)
		{
			int message = 0xB0 | NormalizeChannel(channel) | (Clamp7(controller) << 8) | (Clamp7(value) << 16);
			SendShortMessage(message);
		}
	}

	public void SendLegacyAxisValue(int channel, int value14)
	{
		if (IsOpen)
		{
			int num = Math.Clamp(value14, 0, 16383);
			int num2 = 0xB0 | NormalizeChannel(channel);
			int num3 = (num >> 7) & 0x7F;
			int num4 = num & 0x7F;
			int message = num2 | (num3 << 8) | (num4 << 16);
			SendShortMessage(message);
		}
	}

	public void SendRawShortMessage(int status, int data1, int data2)
	{
		if (IsOpen)
		{
			int message = Math.Clamp(status, 0, 255) | (Clamp7(data1) << 8) | (Clamp7(data2) << 16);
			SendShortMessage(message);
		}
	}

	public void SendNote(int channel, int note, bool down)
	{
		if (IsOpen)
		{
			int num = (down ? 144 : 128) | NormalizeChannel(channel);
			int num2 = (down ? 127 : 0);
			int message = num | (Clamp7(note) << 8) | (num2 << 16);
			SendShortMessage(message);
		}
	}

	public void SendLegacyButtonSignal(int channel, bool down)
	{
		SendRawShortMessage(0x90 | NormalizeChannel(channel), down ? 1 : 0, 0);
	}

	private void SendShortMessage(int message)
	{
		// Never re-send on failure: a duplicated ON/OFF pulse can toggle
		// the receiver twice. Record the error instead; axis values are
		// re-sent every 10 ms anyway, so a dropped one self-heals.
		int result = NativeMethods.midiOutShortMsg(handle, message);
		if (result != 0)
		{
			SendErrorCount++;
			LastSendErrorCode = result;
			System.Diagnostics.Debug.WriteLine(
				$"UDGPD+: midiOutShortMsg failed (code {result}, message 0x{message:X6}, total errors {SendErrorCount}).");
		}
	}

	public void Close()
	{
		if (handle != IntPtr.Zero)
		{
			NativeMethods.midiOutReset(handle);
			NativeMethods.midiOutClose(handle);
			handle = IntPtr.Zero;
		}
	}

	public void Dispose()
	{
		Close();
	}

	private static int NormalizeChannel(int channel)
	{
		return Math.Clamp(channel - 1, 0, 15);
	}

	private static int Clamp7(int value)
	{
		return Math.Clamp(value, 0, 127);
	}
}
