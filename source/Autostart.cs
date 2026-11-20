using System;
using System.Reflection;
using Microsoft.Win32;

internal static class Autostart
{
	private const string KeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string ValueName = "SteamXiJiaYi";

	public static bool Enabled()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
			return registryKey != null && registryKey.GetValue("SteamXiJiaYi") != null;
		}
		catch
		{
			return false;
		}
	}

	public static void Set(bool on)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			if (registryKey != null)
			{
				if (on)
				{
					string location = Assembly.GetExecutingAssembly().Location;
					registryKey.SetValue("SteamXiJiaYi", "\"" + location + "\"");
				}
				else
				{
					registryKey.DeleteValue("SteamXiJiaYi", throwOnMissingValue: false);
				}
			}
		}
		catch (Exception ex)
		{
			Config.LogError("设置开机自启失败: " + ex.Message);
		}
	}
}
