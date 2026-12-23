using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace UDroneGamePadDriver.Next;

internal sealed class MidiOutput : IDisposable
{
	private nint handle = IntPtr.Zero;

	private int deviceId = -2;

	private readonly VirtualMidiPort virtualPort = new VirtualMidiPort();

	private readonly LoopbackHelper loopbackHelper = new LoopbackHelper();

	// Which virtual route OpenVirtualPort ended up using. The routes are
	// tried in this order; see docs/DRIVER.md for the rationale.
	public enum VirtualRoute
	{
		None,
		// A WinMM output already named UDGPD exists (our own kernel
		// driver, a saved Windows MIDI Services loopback, or a loopMIDI
		// port the user made). Sending to it is enough; its input side
		// is what VRChat opens.
		ExistingWinMmOutput,
		// UdgpdLoopbackHelper.exe created a Windows MIDI Services basic
		// loopback endpoint; we send to it through WinMM.
		LoopbackHelper,
		// teVirtualMIDI driver port owned by this process.
		TeVirtualMidi,
	}

	public VirtualRoute Route { get; private set; } = VirtualRoute.None;

	public bool IsOpen => handle != IntPtr.Zero || virtualPort.IsCreated;

	public bool IsVirtualPortCreated => Route != VirtualRoute.None && IsOpen;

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

	// Routes output to the virtual port named UDGPD, trying in order:
	// an existing WinMM output with that name (own kernel driver / saved
	// loopback / loopMIDI port), the Windows MIDI Services loopback
	// helper, and finally a teVirtualMIDI port owned by this process.
	// Returns false when none is available; the caller then falls back
	// to a manually selected device.
	public bool OpenVirtualPort()
	{
		// Keep an already-open virtual route alive across device rescans
		// so a VRChat client that has the port open does not lose it.
		if (Route != VirtualRoute.None && IsOpen)
		{
			deviceId = VirtualMidiPort.VirtualDeviceId;
			return true;
		}

		CloseWinMmHandle();
		deviceId = VirtualMidiPort.VirtualDeviceId;

		// 1. Existing output named UDGPD.
		if (TryOpenNamedOutput(VirtualMidiPort.DefaultPortName))
		{
			Route = VirtualRoute.ExistingWinMmOutput;
			return true;
		}

		// 2. Windows MIDI Services basic loopback via the helper process.
		if (loopbackHelper.TryEnsureStarted(VirtualMidiPort.DefaultPortName)
			&& WaitForNamedOutput(VirtualMidiPort.DefaultPortName, timeoutMs: 3000))
		{
			Route = VirtualRoute.LoopbackHelper;
			return true;
		}

		// 3. teVirtualMIDI port owned by this process.
		if (virtualPort.TryCreate())
		{
			Route = VirtualRoute.TeVirtualMidi;
			return true;
		}

		Route = VirtualRoute.None;
		return false;
	}

	private bool TryOpenNamedOutput(string name)
	{
		foreach (MidiDeviceInfo device in ListDevices())
		{
			if (string.Equals(device.Name, name, StringComparison.OrdinalIgnoreCase)
				&& NativeMethods.midiOutOpen(out handle, device.Id, IntPtr.Zero, IntPtr.Zero, 0) == 0)
			{
				return true;
			}
			handle = IntPtr.Zero;
		}
		return false;
	}

	private bool WaitForNamedOutput(string name, int timeoutMs)
	{
		int waited = 0;
		while (waited <= timeoutMs)
		{
			if (TryOpenNamedOutput(name))
			{
				return true;
			}
			System.Threading.Thread.Sleep(100);
			waited += 100;
		}
		return false;
	}

	private void CloseWinMmHandle()
	{
		if (handle != IntPtr.Zero)
		{
			NativeMethods.midiOutReset(handle);
			NativeMethods.midiOutClose(handle);
			handle = IntPtr.Zero;
		}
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
		Route = VirtualRoute.None;
		virtualPort.Close();
		CloseWinMmHandle();
		loopbackHelper.Stop();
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
