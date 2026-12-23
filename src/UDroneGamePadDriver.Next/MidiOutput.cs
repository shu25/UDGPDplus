using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace UDroneGamePadDriver.Next;

internal sealed class MidiOutput : IDisposable
{
	private nint handle = IntPtr.Zero;

	private int deviceId = -2;

	private readonly VirtualMidiPort virtualPort = new VirtualMidiPort();

	public bool IsOpen => handle != IntPtr.Zero || virtualPort.IsCreated;

	public bool IsVirtualPortCreated => virtualPort.IsCreated;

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

	// Creates the built-in virtual port (named UDGPD) and routes output to
	// it. Returns false when the teVirtualMIDI driver is not installed;
	// the caller then falls back to a manually selected device.
	public bool OpenVirtualPort()
	{
		// Keep an already-created port alive across device rescans so a
		// VRChat client that has it open does not lose the device.
		if (handle != IntPtr.Zero)
		{
			NativeMethods.midiOutReset(handle);
			NativeMethods.midiOutClose(handle);
			handle = IntPtr.Zero;
		}
		deviceId = VirtualMidiPort.VirtualDeviceId;
		return virtualPort.TryCreate();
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
		if (virtualPort.IsCreated)
		{
			virtualPort.SendShortMessage(message & 0xFF, (message >> 8) & 0xFF, (message >> 16) & 0xFF);
			return;
		}

		// Retry only when WinMM reports that the driver rejected the message.
		// Successful messages are never duplicated here.
		if (NativeMethods.midiOutShortMsg(handle, message) != 0)
			NativeMethods.midiOutShortMsg(handle, message);
	}

	public void Close()
	{
		virtualPort.Close();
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
