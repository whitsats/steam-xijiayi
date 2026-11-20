using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

internal static class Glass
{
	private struct MARGINS
	{
		public int cxLeftWidth;

		public int cxRightWidth;

		public int cyTopHeight;

		public int cyBottomHeight;
	}

	private struct ACCENT_POLICY
	{
		public int AccentState;

		public int AccentFlags;

		public uint GradientColor;

		public int AnimationId;
	}

	private struct WINDOWCOMPOSITIONATTRIBDATA
	{
		public int Attrib;

		public IntPtr Data;

		public int SizeOfData;
	}

	public static Brush DeepBackground()
	{
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush();
		linearGradientBrush.StartPoint = new Point(0.0, 0.0);
		linearGradientBrush.EndPoint = new Point(0.0, 1.0);
		linearGradientBrush.GradientStops.Add(new GradientStop(Config.FromHex("#0C1424"), 0.0));
		linearGradientBrush.GradientStops.Add(new GradientStop(Config.FromHex("#142138"), 1.0));
		return linearGradientBrush;
	}

	public static void Apply(Window w, Border veil)
	{
		try
		{
			IntPtr handle = new WindowInteropHelper(w).Handle;
			int value = 2;
			DwmSetWindowAttribute(handle, 33, ref value, 4);
			int value2 = 1;
			DwmSetWindowAttribute(handle, 20, ref value2, 4);
			MARGINS mARGINS = default(MARGINS);
			mARGINS.cxLeftWidth = -1;
			mARGINS.cxRightWidth = -1;
			mARGINS.cyTopHeight = -1;
			mARGINS.cyBottomHeight = -1;
			MARGINS margins = mARGINS;
			DwmExtendFrameIntoClientArea(handle, ref margins);
			int value3 = 3;
			if (DwmSetWindowAttribute(handle, 38, ref value3, 4) == 0)
			{
				return;
			}
		}
		catch (Exception ex)
		{
			Config.LogError("Glass win11: " + ex.Message);
		}
		try
		{
			IntPtr handle2 = new WindowInteropHelper(w).Handle;
			ACCENT_POLICY aCCENT_POLICY = default(ACCENT_POLICY);
			aCCENT_POLICY.AccentState = 4;
			aCCENT_POLICY.GradientColor = 3424916492u;
			ACCENT_POLICY structure = aCCENT_POLICY;
			IntPtr intPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ACCENT_POLICY)));
			try
			{
				Marshal.StructureToPtr(structure, intPtr, fDeleteOld: false);
				WINDOWCOMPOSITIONATTRIBDATA wINDOWCOMPOSITIONATTRIBDATA = default(WINDOWCOMPOSITIONATTRIBDATA);
				wINDOWCOMPOSITIONATTRIBDATA.Attrib = 19;
				wINDOWCOMPOSITIONATTRIBDATA.Data = intPtr;
				wINDOWCOMPOSITIONATTRIBDATA.SizeOfData = Marshal.SizeOf(typeof(ACCENT_POLICY));
				WINDOWCOMPOSITIONATTRIBDATA data = wINDOWCOMPOSITIONATTRIBDATA;
				if (SetWindowCompositionAttribute(handle2, ref data) != 0)
				{
					return;
				}
			}
			finally
			{
				Marshal.FreeHGlobal(intPtr);
			}
		}
		catch (Exception ex2)
		{
			Config.LogError("Glass win10: " + ex2.Message);
		}
		if (veil != null)
		{
			veil.Background = Brushes.Transparent;
		}
		w.Background = DeepBackground();
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

	[DllImport("dwmapi.dll")]
	private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

	[DllImport("user32.dll")]
	private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WINDOWCOMPOSITIONATTRIBDATA data);
}
