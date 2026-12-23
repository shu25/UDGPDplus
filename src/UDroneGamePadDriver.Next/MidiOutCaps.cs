using System.Runtime.InteropServices;

namespace UDroneGamePadDriver.Next;

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
internal struct MidiOutCaps
{
	public ushort wMid;

	public ushort wPid;

	public uint vDriverVersion;

	[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
	public string szPname;

	public ushort wTechnology;

	public ushort wVoices;

	public ushort wNotes;

	public ushort wChannelMask;

	public uint dwSupport;
}
