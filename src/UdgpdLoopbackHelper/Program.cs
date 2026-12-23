// UdgpdLoopbackHelper: creates a Windows MIDI Services "basic loopback"
// endpoint (default name UDGPD) and keeps it alive until stdin closes or
// Ctrl+C. UDGPD+ launches this helper when it sits next to the main exe;
// UDGPD+ then sends to the endpoint through WinMM and VRChat receives on
// the same endpoint's input side (--midi=UDGPD). No kernel driver needed.
//
// Requirements: Windows 11 25H2 or later with Windows MIDI Services and
// the basic-loopback transport present. On older systems this helper
// exits with a non-zero code and UDGPD+ falls back to other routes.
//
// Build: the Windows.Devices.Midi2 package is not on nuget.org. Download
// Windows.Devices.Midi2.0.99.107-preview.15.nupkg from the official
// microsoft/MIDI GitHub release (Preview 15) into ./packages next to the
// .csproj (see nuget.config), then `dotnet build -c Release`.
// This code is written from the official API reference
// (microsoft.github.io/MIDI) and has not been compiled against the
// package yet; treat the first build as a verification step.

using System;
using Windows.Devices.Midi2.Initialization;
using Windows.Devices.Midi2.Transports.BasicLoopback;

internal static class Program
{
	private static int Main(string[] args)
	{
		string name = "UDGPD";
		for (int i = 0; i + 1 < args.Length; i++)
		{
			if (args[i] == "--name")
			{
				name = args[i + 1];
			}
		}

		try
		{
			if (!MidiApi.EnsureServiceAvailable())
			{
				Console.Error.WriteLine("Windows MIDI Services is not available.");
				return 2;
			}

			if (!MidiBasicLoopbackManager.IsTransportAvailable)
			{
				Console.Error.WriteLine("Basic loopback transport is not available.");
				return 3;
			}

			var definition = new MidiBasicLoopbackEndpointDefinition
			{
				Name = name,
				Description = "UDGPD+ virtual MIDI port",
				UniqueId = "udgpdplus-" + name.ToLowerInvariant(),
			};

			var config = new MidiBasicLoopbackCreationConfig(definition);
			MidiBasicLoopbackCreationResponse response =
				MidiBasicLoopbackManager.CreateTransientLoopback(config);
			Console.WriteLine("Created basic loopback '" + name + "': " + response);

			// Stay alive until the parent closes stdin (graceful) or the
			// process is killed. The endpoint is transient: it also
			// disappears when the MIDI service restarts.
			Console.ReadLine();

			var removal = new MidiBasicLoopbackRemovalConfig(config.AssociationId);
			MidiBasicLoopbackManager.RemoveTransientLoopback(removal);
			return 0;
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine("Loopback helper failed: " + ex.Message);
			return 1;
		}
	}
}
