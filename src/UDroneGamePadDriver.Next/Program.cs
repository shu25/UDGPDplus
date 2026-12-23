using System;
using System.IO;
using System.Windows.Forms;

namespace UDroneGamePadDriver.Next;

internal static class Program
{
	[STAThread]
	private static void Main()
	{
		ApplicationConfiguration.Initialize();
		Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
		Application.ThreadException += (_, e) => LogException(e.Exception);
		AppDomain.CurrentDomain.UnhandledException += (_, e) => LogException(e.ExceptionObject as Exception ?? new Exception(Convert.ToString(e.ExceptionObject)));
		Application.Run(new MainForm());
	}

	private static void LogException(Exception exception)
	{
		try
		{
			string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UDroneGamePadDriver.Next");
			Directory.CreateDirectory(directory);
			File.AppendAllText(Path.Combine(directory, "error.log"), $"[{DateTime.Now:O}] {exception}\r\n\r\n");
			MessageBox.Show($"エラーを記録しました。\n{exception.Message}", "UDGPD＋", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
		catch { }
	}
}
