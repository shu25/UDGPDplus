using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace UDroneGamePadDriver.Next;

internal sealed class AxisMeterControl : Control
{
	private int rawValue = 32767;

	public int RawValue
	{
		get
		{
			return rawValue;
		}
		set
		{
			int nextValue = Math.Clamp(value, 0, 65535);
			if (Math.Abs(nextValue - rawValue) < 64) return;
			rawValue = nextValue;
			Invalidate();
		}
	}

	public AxisMeterControl()
	{
		DoubleBuffered = true;
		MinimumSize = new Size(120, 18);
		base.Height = 22;
		BackColor = Color.White;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
		Rectangle clientRectangle = base.ClientRectangle;
		clientRectangle.Inflate(-2, -4);
		if (clientRectangle.Width <= 4 || clientRectangle.Height <= 4)
		{
			return;
		}
		using Pen pen = new Pen(Color.Black, 1f);
		using Pen pen2 = new Pen(Color.FromArgb(150, 150, 150), 1f);
		e.Graphics.DrawRectangle(pen, clientRectangle);
		int num = clientRectangle.Left + clientRectangle.Width / 2;
		e.Graphics.DrawLine(pen2, num, clientRectangle.Top, num, clientRectangle.Bottom);
		int num2 = clientRectangle.Left + (int)Math.Round((double)rawValue / 65535.0 * (double)clientRectangle.Width);
		Rectangle rect = ((rawValue >= 32767) ? Rectangle.FromLTRB(num, clientRectangle.Top + 2, Math.Max(num + 1, num2), clientRectangle.Bottom - 1) : Rectangle.FromLTRB(Math.Min(num - 1, num2), clientRectangle.Top + 2, num, clientRectangle.Bottom - 1));
		e.Graphics.FillRectangle(Brushes.Black, rect);
		e.Graphics.FillEllipse(Brushes.Black, num2 - 4, clientRectangle.Top + clientRectangle.Height / 2 - 4, 8, 8);
	}
}
