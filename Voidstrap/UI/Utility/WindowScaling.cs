using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Voidstrap.UI.Utility;

public static class WindowScaling
{
	private static double _scaleFactor;

	public static double ScaleFactor => _scaleFactor;

	static WindowScaling()
	{
		RecalculateScaleFactor();
		SystemEvents.DisplaySettingsChanged += delegate
		{
			RecalculateScaleFactor();
		};
	}

	public static void RecalculateScaleFactor()
	{
		int num = Screen.PrimaryScreen?.Bounds.Width ?? 1920;
		int width = SystemInformation.PrimaryMonitorSize.Width;
		_scaleFactor = ((width == 0) ? 1.0 : ((double)num / (double)width));
	}

	public static int GetScaledValue(int value)
	{
		return (int)Math.Round((double)value * _scaleFactor);
	}

	public static Size GetScaledSize(Size size)
	{
		return new Size(GetScaledValue(size.Width), GetScaledValue(size.Height));
	}

	public static Point GetScaledPoint(Point point)
	{
		return new Point(GetScaledValue(point.X), GetScaledValue(point.Y));
	}

	public static Padding GetScaledPadding(Padding padding)
	{
		return new Padding(GetScaledValue(padding.Left), GetScaledValue(padding.Top), GetScaledValue(padding.Right), GetScaledValue(padding.Bottom));
	}

	public static Rectangle GetScaledRectangle(Rectangle rect)
	{
		return new Rectangle(GetScaledValue(rect.X), GetScaledValue(rect.Y), GetScaledValue(rect.Width), GetScaledValue(rect.Height));
	}
}
