using System;
using System.IO;
using System.Text;
using System.Windows.Media;

internal static class Config
{
	public const string AppName = "喜加一助手";

	public const string AumId = "whits.SteamXiJiaYi";

	public static readonly string DataDir = Environment.GetEnvironmentVariable("STEAM_XIJIAYI_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".steam_xijiayi");

	public static readonly string ConfigFile = Path.Combine(DataDir, "config.json");

	public static readonly string ClaimedFile = Path.Combine(DataDir, "claimed.json");

	public static readonly string LogFile = Path.Combine(DataDir, "error.log");

	public static readonly Color AccentA = FromHex("#F43F5E");

	public static readonly Color AccentB = FromHex("#FB923C");

	public static Color FromHex(string hex)
	{
		return (Color)ColorConverter.ConvertFromString(hex);
	}

	public static void LogError(string msg)
	{
		try
		{
			File.AppendAllText(LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}\r\n", Encoding.UTF8);
		}
		catch
		{
		}
	}
}
