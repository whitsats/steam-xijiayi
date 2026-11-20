using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

internal class AppConfig
{
	public string Cookie = "";

	public int IntervalHours = 6;

	public int SearchPages = 2;

	public string Proxy = "";

	private static readonly Regex RxCookie = new Regex("\"steamLoginSecure\"\\s*:\\s*\"([^\"]*)\"");

	private static readonly Regex RxInterval = new Regex("\"interval_hours\"\\s*:\\s*(\\d+)");

	private static readonly Regex RxPages = new Regex("\"search_pages\"\\s*:\\s*(\\d+)");

	private static readonly Regex RxProxy = new Regex("\"proxy\"\\s*:\\s*\"([^\"]*)\"");

	public static AppConfig Load()
	{
		AppConfig appConfig = new AppConfig();
		try
		{
			string input = File.ReadAllText(Config.ConfigFile, Encoding.UTF8);
			Match match = RxCookie.Match(input);
			if (match.Success)
			{
				appConfig.Cookie = UnescapeJson(match.Groups[1].Value);
			}
			match = RxInterval.Match(input);
			if (match.Success && int.TryParse(match.Groups[1].Value, out var result) && result >= 1 && result <= 72)
			{
				appConfig.IntervalHours = result;
			}
			match = RxPages.Match(input);
			if (match.Success && int.TryParse(match.Groups[1].Value, out var result2) && result2 >= 1 && result2 <= 5)
			{
				appConfig.SearchPages = result2;
			}
			match = RxProxy.Match(input);
			if (match.Success)
			{
				appConfig.Proxy = UnescapeJson(match.Groups[1].Value).Trim();
			}
		}
		catch
		{
		}
		return appConfig;
	}

	public void Save()
	{
		try
		{
			Directory.CreateDirectory(Config.DataDir);
			string contents = "{\"steamLoginSecure\":\"" + Esc(Cookie) + "\",\"interval_hours\":" + IntervalHours + ",\"search_pages\":" + SearchPages + ",\"proxy\":\"" + Esc(Proxy) + "\"}";
			File.WriteAllText(Config.ConfigFile, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
		catch (Exception ex)
		{
			Config.LogError("保存配置失败: " + ex.Message);
		}
	}

	private static string Esc(string s)
	{
		if (s != null)
		{
			return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
		}
		return "";
	}

	private static string UnescapeJson(string s)
	{
		return s.Replace("\\\"", "\"").Replace("\\\\", "\\");
	}
}
