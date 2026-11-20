using System;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

internal static class Program
{
	[STAThread]
	private static void Main()
	{
		bool createdNew;
		string mutexName = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("STEAM_XIJIAYI_DATA_DIR")) ? "Local\\SteamXiJiaYiWhits" : "Local\\SteamXiJiaYiWhitsTest";
		using (new Mutex(initiallyOwned: true, mutexName, out createdNew))
		{
			if (!createdNew)
			{
				MessageBox.Show("喜加一助手已经在运行了（托盘里的礼物盒图标）。", "喜加一助手", MessageBoxButton.OK, MessageBoxImage.Asterisk);
				return;
			}
			try
			{
				SetCurrentProcessExplicitAppUserModelID("whits.SteamXiJiaYi");
			}
			catch
			{
			}
			try
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
			}
			catch
			{
			}
			Application application = new Application();
			application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
			Application application2 = application;
			MainWindow window = new MainWindow();
			application2.Run(window);
		}
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SetCurrentProcessExplicitAppUserModelID(string AppID);
}
