using System;
using System.Runtime.InteropServices;

namespace UDroneGamePadDriver.Next;

// Creates a named virtual MIDI port owned by this process, so VRChat can open
// it as a MIDI input device (--midi=UDGPD) without the user running loopMIDI
// or creating a port by hand.
//
// This talks to the teVirtualMIDI driver (the driver loopMIDI/rtpMIDI
// install) through its public DLL interface. The driver itself is NOT
// bundled with UDGPD+: its SDK licence does not allow redistribution
// without the author's prior clearance. If the driver is not installed,
// TryCreate simply fails and the app falls back to the manually selected
// MIDI output device (the previous loopMIDI workflow). See
// docs/VIRTUAL_MIDI.md for the licensing background and the Windows MIDI
// Services alternative.
internal sealed class VirtualMidiPort : IDisposable
{
	public const string DefaultPortName = "UDGPD";

	// Pseudo device id used in the output-device combo box and settings.
	public const int VirtualDeviceId = -100;

	private const int FlagParseRx = 1;
	private const int FlagParseTx = 2;
	private const int FlagInstantiateRx = 4;
	private const int FlagInstantiateTx = 8;

	private nint port = IntPtr.Zero;

	// Kept alive for the lifetime of the port; the driver may call it from
	// another thread with data other applications send to our port.
	private readonly VirtualMidiCallback callback;

	public bool IsCreated => port != IntPtr.Zero;

	public string PortName { get; private set; } = DefaultPortName;

	public VirtualMidiPort()
	{
		callback = OnDataReceived;
	}

	// Returns true when the virtual port exists after the call.
	// Safe to call repeatedly; an already-created port is kept.
	public bool TryCreate(string portName = DefaultPortName)
	{
		if (IsCreated)
		{
			return true;
		}

		try
		{
			port = virtualMIDICreatePortEx2(
				portName,
				callback,
				IntPtr.Zero,
				65535,
				FlagParseRx | FlagParseTx | FlagInstantiateRx | FlagInstantiateTx);
		}
		catch (DllNotFoundException)
		{
			// teVirtualMIDI driver not installed.
			port = IntPtr.Zero;
		}
		catch (EntryPointNotFoundException)
		{
			port = IntPtr.Zero;
		}

		if (IsCreated)
		{
			PortName = portName;
		}

		return IsCreated;
	}

	public void SendShortMessage(int status, int data1, int data2)
	{
		if (!IsCreated)
		{
			return;
		}

		Span<byte> message = stackalloc byte[3];
		message[0] = (byte)Math.Clamp(status, 0, 255);
		message[1] = (byte)Math.Clamp(data1, 0, 127);
		message[2] = (byte)Math.Clamp(data2, 0, 127);
		virtualMIDISendData(port, message, message.Length);
	}

	public void Close()
	{
		if (IsCreated)
		{
			virtualMIDIClosePort(port);
			port = IntPtr.Zero;
		}
	}

	public void Dispose()
	{
		Close();
	}

	// Data sent by other applications to our port is not used by UDGPD+.
	private static void OnDataReceived(nint portHandle, nint data, int length, nint instance)
	{
	}

	[UnmanagedFunctionPointer(CallingConvention.Winapi)]
	private delegate void VirtualMidiCallback(nint portHandle, nint data, int length, nint instance);

	[DllImport("teVirtualMIDI.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Winapi)]
	private static extern nint virtualMIDICreatePortEx2(
		string portName,
		VirtualMidiCallback callback,
		nint instance,
		int maxSysexLength,
		int flags);

	[DllImport("teVirtualMIDI.dll", CallingConvention = CallingConvention.Winapi)]
	private static extern void virtualMIDIClosePort(nint portHandle);

	[DllImport("teVirtualMIDI.dll", CallingConvention = CallingConvention.Winapi)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool virtualMIDISendData(nint portHandle, ReadOnlySpan<byte> data, int length);
}
