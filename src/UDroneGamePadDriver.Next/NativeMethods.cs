using System.Runtime.InteropServices;

namespace UDroneGamePadDriver.Next;

internal static class NativeMethods
{
	public const int MaxAxes = 8;

	public const int MaxButtons = 32;

	public const int JoyReturnAll = 255;

	public const int JoyErrNoError = 0;

	[DllImport("winmm.dll")]
	public static extern uint joyGetNumDevs();

	[DllImport("winmm.dll", CharSet = CharSet.Auto)]
	public static extern int joyGetDevCaps(uint uJoyID, ref JoyCaps pjc, uint cbjc);

	[DllImport("winmm.dll")]
	public static extern int joyGetPosEx(uint uJoyID, ref JoyInfoEx pji);

	[DllImport("winmm.dll")]
	public static extern int midiOutGetNumDevs();

	[DllImport("winmm.dll", CharSet = CharSet.Auto)]
	public static extern int midiOutGetDevCaps(nint uDeviceID, ref MidiOutCaps caps, uint cbMidiOutCaps);

	[DllImport("winmm.dll")]
	public static extern int midiOutOpen(out nint handle, int deviceId, nint callback, nint instance, int flags);

	[DllImport("winmm.dll")]
	public static extern int midiOutShortMsg(nint handle, int message);

	[DllImport("winmm.dll")]
	public static extern int midiOutReset(nint handle);

	[DllImport("winmm.dll")]
	public static extern int midiOutClose(nint handle);

	[DllImport("winmm.dll")]
	public static extern int timeBeginPeriod(uint period);

	[DllImport("winmm.dll")]
	public static extern int timeEndPeriod(uint period);

	[DllImport("xinput1_4.dll")]
	public static extern int XInputGetState(int dwUserIndex, out XInputState state);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DestroyIcon(nint handle);
}
