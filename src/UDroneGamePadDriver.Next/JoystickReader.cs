using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Vortice.DirectInput;
using DInputJoystickState = Vortice.DirectInput.JoystickState;

namespace UDroneGamePadDriver.Next;

internal sealed class JoystickReader : IDisposable
{
	private IDirectInput8? directInput;
	private readonly Dictionary<int, DeviceInstance> directInputDevices = new();
	private IDirectInputDevice8? activeDirectInputDevice;
	private int activeDirectInputId = -1;

	public List<JoystickDeviceInfo> ListDevices(nint windowHandle)
	{
		List<JoystickDeviceInfo> devices = new();
		devices.AddRange(ListDirectInputDevices());
		devices.AddRange(ListWinmmDevices());
		devices.AddRange(ListXInputDevices());
		return devices;
	}

	public JoystickState? Read(JoystickDeviceInfo? device)
	{
		if (device == null) return null;
		return device.Kind switch
		{
			InputSourceKind.DirectInput => ReadDirectInput(device.Id),
			InputSourceKind.XInput => ReadXInput(device.Id),
			_ => ReadWinmm(device.Id)
		};
	}

	private List<JoystickDeviceInfo> ListDirectInputDevices()
	{
		List<JoystickDeviceInfo> result = new();
		try
		{
			directInput ??= DInput.DirectInput8Create();
			directInputDevices.Clear();
			int id = 0;
			foreach (DeviceInstance instance in directInput.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly))
			{
				directInputDevices[id] = instance;
				string name = string.IsNullOrWhiteSpace(instance.ProductName) ? instance.InstanceName : instance.ProductName;
				result.Add(new JoystickDeviceInfo(InputSourceKind.DirectInput, id, name, 8, 32));
				id++;
			}
		}
		catch
		{
			// WinMM and XInput remain available if DirectInput initialization fails.
		}
		return result;
	}

	private JoystickState? ReadDirectInput(int deviceId)
	{
		try
		{
			if (!directInputDevices.TryGetValue(deviceId, out DeviceInstance instance)) return null;
			if (activeDirectInputDevice == null || activeDirectInputId != deviceId)
			{
				activeDirectInputDevice?.Unacquire();
				activeDirectInputDevice?.Dispose();
				activeDirectInputDevice = directInput!.CreateDevice(instance.InstanceGuid);
				activeDirectInputDevice.SetDataFormat<RawJoystickState>();
				activeDirectInputDevice.Acquire();
				activeDirectInputId = deviceId;
			}

			activeDirectInputDevice.Poll();
			DInputJoystickState state = activeDirectInputDevice.GetCurrentJoystickState();
			int[] sliders = state.Sliders ?? Array.Empty<int>();
			int[] axes =
			{
				ClampAxis(state.X), ClampAxis(state.Y), ClampAxis(state.Z),
				ClampAxis(state.RotationX), ClampAxis(state.RotationY), ClampAxis(state.RotationZ),
				ClampAxis(sliders.Length > 0 ? sliders[0] : 0), ClampAxis(sliders.Length > 1 ? sliders[1] : 0)
			};
			uint buttons = 0;
			bool[] sourceButtons = state.Buttons ?? Array.Empty<bool>();
			for (int i = 0; i < Math.Min(32, sourceButtons.Length); i++)
				if (sourceButtons[i]) buttons |= 1u << i;
			return new JoystickState(axes, buttons);
		}
		catch
		{
			try { activeDirectInputDevice?.Acquire(); } catch { }
			return null;
		}
	}

	private static List<JoystickDeviceInfo> ListWinmmDevices()
	{
		List<JoystickDeviceInfo> list = new();
		uint count = NativeMethods.joyGetNumDevs();
		for (uint id = 0; id < count; id++)
		{
			JoyCaps caps = default;
			if (NativeMethods.joyGetDevCaps(id, ref caps, (uint)Marshal.SizeOf<JoyCaps>()) == 0)
			{
				int axes = (int)Math.Clamp(caps.wNumAxes == 0 ? 6u : caps.wNumAxes, 1u, 6u);
				int buttons = (int)Math.Clamp(caps.wNumButtons == 0 ? 32u : caps.wNumButtons, 1u, 32u);
				list.Add(new JoystickDeviceInfo(InputSourceKind.Winmm, (int)id, caps.szPname, axes, buttons));
			}
		}
		return list;
	}

	private static List<JoystickDeviceInfo> ListXInputDevices()
	{
		List<JoystickDeviceInfo> list = new();
		for (int i = 0; i < 4; i++)
		{
			try { if (NativeMethods.XInputGetState(i, out _) == 0) list.Add(new JoystickDeviceInfo(InputSourceKind.XInput, i, $"XInput Gamepad {i}", 6, 12)); }
			catch (DllNotFoundException) { break; }
		}
		return list;
	}

	private static JoystickState? ReadWinmm(int deviceId)
	{
		JoyInfoEx state = new() { dwSize = (uint)Marshal.SizeOf<JoyInfoEx>(), dwFlags = 255u };
		if (NativeMethods.joyGetPosEx((uint)deviceId, ref state) != 0) return null;
		return new JoystickState(new[] { (int)state.dwXpos, (int)state.dwYpos, (int)state.dwZpos, (int)state.dwRpos, (int)state.dwUpos, (int)state.dwVpos, 0, 0 }, state.dwButtons);
	}

	private static JoystickState? ReadXInput(int deviceId)
	{
		try
		{
			if (NativeMethods.XInputGetState(deviceId, out XInputState state) != 0) return null;
			XInputGamepad pad = state.Gamepad;
			return new JoystickState(new[] { ConvertSignedAxis(pad.sThumbLX), ConvertSignedAxis(pad.sThumbLY), ConvertSignedAxis(pad.sThumbRX), ConvertSignedAxis(pad.sThumbRY), pad.bLeftTrigger * 257, pad.bRightTrigger * 257, 0, 0 }, RemapXInputButtons(pad.wButtons));
		}
		catch (DllNotFoundException) { return null; }
	}

	private static uint RemapXInputButtons(ushort buttons)
	{
		int[] masks = { 4096, 8192, 16384, 32768, 2, 4, 8, 1, 256, 64, 512, 128 };
		uint result = 0;
		for (int i = 0; i < masks.Length; i++) if ((buttons & masks[i]) != 0) result |= 1u << i;
		return result;
	}

	private static int ConvertSignedAxis(short value) => Math.Clamp(value + 32768, 0, 65535);
	private static int ClampAxis(int value) => Math.Clamp(value, 0, 65535);

	public void Dispose()
	{
		try { activeDirectInputDevice?.Unacquire(); } catch { }
		activeDirectInputDevice?.Dispose();
		directInput?.Dispose();
	}
}
