using System;

namespace UDroneGamePadDriver.Next;

internal sealed class AxisIdlePolicy
{
	private readonly int[] referenceAxes = new int[8];
	private bool hasReference;
	private long lastLargeMovementMs;

	public bool IsSleeping { get; private set; }

	public bool ShouldSend(int[] axes, long nowMs, bool enabled, int thresholdPercent, int idleDelayMs)
	{
		if (!enabled)
		{
			Reset();
			return true;
		}
		if (!hasReference)
		{
			CaptureReference(axes);
			lastLargeMovementMs = nowMs;
			hasReference = true;
			IsSleeping = false;
			return true;
		}

		int threshold = (int)Math.Round(Math.Clamp(thresholdPercent, 0, 10) / 100.0 * 65535.0);
		bool moved = false;
		for (int i = 0; i < Math.Min(referenceAxes.Length, axes.Length); i++)
		{
			if (Math.Abs(axes[i] - referenceAxes[i]) > threshold)
			{
				moved = true;
				break;
			}
		}
		if (moved)
		{
			CaptureReference(axes);
			lastLargeMovementMs = nowMs;
			IsSleeping = false;
			return true;
		}
		if (nowMs - lastLargeMovementMs >= Math.Clamp(idleDelayMs, 100, 60000))
			IsSleeping = true;
		return !IsSleeping;
	}

	public void Reset()
	{
		hasReference = false;
		IsSleeping = false;
	}

	private void CaptureReference(int[] axes)
	{
		for (int i = 0; i < referenceAxes.Length; i++)
			referenceAxes[i] = i < axes.Length ? axes[i] : 0;
	}
}
