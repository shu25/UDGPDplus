#nullable enable
using System;
using System.Diagnostics;
using System.IO;

namespace UDroneGamePadDriver.Next;

// Optional companion process (UdgpdLoopbackHelper.exe) that creates a
// Windows MIDI Services "basic loopback" endpoint named UDGPD. That gives
// a driver-free virtual MIDI port on Windows 11 25H2+ where the MIDI
// service and the basic-loopback transport are present: UDGPD+ sends to
// the endpoint's WinMM output side, VRChat receives on its input side.
//
// The helper is a separate executable because it depends on the preview
// Windows.Devices.Midi2 SDK package; the main app must keep working on
// systems without it. If the helper is missing or fails, MidiOutput
// falls back to the teVirtualMIDI port and then to manual selection.
// See docs/DRIVER.md.
internal sealed class LoopbackHelper : IDisposable
{
	public const string HelperFileName = "UdgpdLoopbackHelper.exe";

	private Process? process;

	public bool IsRunning => process is { HasExited: false };

	// Starts the helper if it sits next to this executable.
	// Returns true when a helper process is running afterwards.
	public bool TryEnsureStarted(string portName)
	{
		if (IsRunning)
		{
			return true;
		}

		string path = Path.Combine(AppContext.BaseDirectory, HelperFileName);
		if (!File.Exists(path))
		{
			return false;
		}

		try
		{
			process = Process.Start(new ProcessStartInfo
			{
				FileName = path,
				Arguments = "--name \"" + portName + "\"",
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardInput = true,
			});
		}
		catch
		{
			process = null;
			return false;
		}

		return IsRunning;
	}

	public void Stop()
	{
		if (process == null)
		{
			return;
		}

		try
		{
			// Closing stdin is the helper's graceful shutdown signal: it
			// removes the loopback endpoint before exiting.
			process.StandardInput.Close();
			if (!process.WaitForExit(2000))
			{
				process.Kill();
			}
		}
		catch
		{
			// Already gone; nothing to clean up.
		}

		process.Dispose();
		process = null;
	}

	public void Dispose()
	{
		Stop();
	}
}
