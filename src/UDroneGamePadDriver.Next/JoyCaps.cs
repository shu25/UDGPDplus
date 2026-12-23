using System.Runtime.InteropServices;

namespace UDroneGamePadDriver.Next;

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
internal struct JoyCaps
{
	public ushort wMid;

	public ushort wPid;

	[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
	public string szPname;

	public uint wXmin;

	public uint wXmax;

	public uint wYmin;

	public uint wYmax;

	public uint wZmin;

	public uint wZmax;

	public uint wNumButtons;

	public uint wPeriodMin;

	public uint wPeriodMax;

	public uint wRmin;

	public uint wRmax;

	public uint wUmin;

	public uint wUmax;

	public uint wVmin;

	public uint wVmax;

	public uint wCaps;

	public uint wMaxAxes;

	public uint wNumAxes;

	public uint wMaxButtons;

	[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
	public string szRegKey;

	[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
	public string szOEMVxD;
}
