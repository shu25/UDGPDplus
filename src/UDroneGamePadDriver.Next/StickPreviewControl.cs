using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace UDroneGamePadDriver.Next;

internal sealed class StickPreviewControl : Control
{
	private double roll;

	private double pitch;

	private double yaw;

	private double throttle;

	public StickPreviewControl()
	{
		DoubleBuffered = true;
		BackColor = Color.White;
		ForeColor = Color.Black;
		MinimumSize = new Size(360, 180);
	}

	public void SetValues(double newRoll, double newPitch, double newYaw, double newThrottle)
	{
		double nextRoll = Math.Clamp(newRoll, -1.0, 1.0);
		double nextPitch = Math.Clamp(newPitch, -1.0, 1.0);
		double nextYaw = Math.Clamp(newYaw, -1.0, 1.0);
		double nextThrottle = Math.Clamp(newThrottle, -1.0, 1.0);
		if (Math.Abs(nextRoll - roll) < 0.002 && Math.Abs(nextPitch - pitch) < 0.002 &&
			Math.Abs(nextYaw - yaw) < 0.002 && Math.Abs(nextThrottle - throttle) < 0.002)
			return;
		roll = nextRoll;
		pitch = nextPitch;
		yaw = nextYaw;
		throttle = nextThrottle;
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
		int num = 24;
		int val = Math.Min((base.Width - num - 24) / 2, base.Height - 34);
		val = Math.Max(val, 110);
		int y = (base.Height - val - 22) / 2;
		int num2 = (base.Width - (val * 2 + num)) / 2;
		int x = num2 + val + num;
		DrawStick(e.Graphics, new Rectangle(num2, y, val, val), yaw, 0.0 - throttle, "Left", "Yaw", "Throttle");
		DrawStick(e.Graphics, new Rectangle(x, y, val, val), roll, 0.0 - pitch, "Right", "Roll", "Pitch");
	}

	private static void DrawStick(Graphics g, Rectangle rect, double x, double y, string title, string xName, string yName)
	{
		using Pen pen = new Pen(Color.Black, 2f);
		using Pen pen2 = new Pen(Color.FromArgb(160, 160, 160), 1f);
		using Font font = new Font("Segoe UI", 8.5f);
		using Font font2 = new Font("Segoe UI", 9f, FontStyle.Bold);
		g.DrawRectangle(pen, rect);
		g.DrawLine(pen2, rect.Left + rect.Width / 2, rect.Top, rect.Left + rect.Width / 2, rect.Bottom);
		g.DrawLine(pen2, rect.Left, rect.Top + rect.Height / 2, rect.Right, rect.Top + rect.Height / 2);
		float num = (float)(rect.Left + rect.Width / 2) + (float)(x * (double)(rect.Width / 2 - 10));
		float num2 = (float)(rect.Top + rect.Height / 2) + (float)(y * (double)(rect.Height / 2 - 10));
		g.FillEllipse(Brushes.Black, num - 7f, num2 - 7f, 14f, 14f);
		g.DrawString(title, font2, Brushes.Black, rect.Left, rect.Bottom + 4);
		g.DrawString($"{xName} {x:+0.00;-0.00;0.00} / {yName} {0.0 - y:+0.00;-0.00;0.00}", font, Brushes.Black, rect.Left + 48, rect.Bottom + 5);
	}
}
