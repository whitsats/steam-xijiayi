using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class SteamClient
{
	public class LoginResult
	{
		public bool Ok;

		public string Error = "";
	}

	private class SubHit
	{
		public string Id;

		public bool CanGet;
	}

	private const string Store = "https://store.steampowered.com";

	private const string UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";

	private static readonly CookieContainer Cookies = new CookieContainer();

	private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

	private static readonly object _netLock = new object();

	private static HttpClient _http;

	private static string _currentProxy;

	private static readonly Regex RxAppId = new Regex("data-ds-appid=\"([0-9,]+)\"");

	private static readonly Regex RxFreeForm = new Regex("freelicense/addfreelicense[\\s\\S]{0,600}?name=\"subid\"\\s+value=\"(\\d+)\"");

	public static void ConfigureProxy(string proxy)
	{
		string text = (proxy ?? "").Trim();
		lock (_netLock)
		{
			if (_http != null && _currentProxy == text)
			{
				return;
			}
			HttpClientHandler httpClientHandler = new HttpClientHandler();
			httpClientHandler.CookieContainer = Cookies;
			httpClientHandler.UseCookies = true;
			httpClientHandler.UseProxy = text.Length > 0;
			httpClientHandler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
			HttpClientHandler httpClientHandler2 = httpClientHandler;
			if (text.Length > 0)
			{
				httpClientHandler2.Proxy = new WebProxy(text);
			}
			HttpClient httpClient = new HttpClient(httpClientHandler2);
			httpClient.Timeout = TimeSpan.FromSeconds(60.0);
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9,en;q=0.8");
			HttpClient http = _http;
			_http = httpClient;
			_currentProxy = text;
			if (http != null)
			{
				try
				{
					http.Dispose();
					return;
				}
				catch
				{
					return;
				}
			}
		}
	}

	private static async Task<string> GetText(string url)
	{
		using HttpResponseMessage resp = await _http.GetAsync(url);
		resp.EnsureSuccessStatusCode();
		byte[] bytes = await resp.Content.ReadAsByteArrayAsync();
		return Encoding.UTF8.GetString(bytes);
	}

	public static void SetLoginCookie(string value)
	{
		Cookie cookie = new Cookie("steamLoginSecure", value, "/");
		cookie.Domain = ".steampowered.com";
		Cookie cookie2 = cookie;
		Cookies.Add(cookie2);
	}

	public static async Task EnsureSession()
	{
		int num = default(int);
		_ = num;
		_ = 0;
		try
		{
			await GetText("https://store.steampowered.com/?cc=cn");
		}
		catch
		{
		}
		if (SessionId() == null)
		{
			Cookie cookie = new Cookie("sessionid", RandomHex(), "/");
			cookie.Domain = ".steampowered.com";
			Cookie cookie2 = cookie;
			Cookies.Add(cookie2);
		}
	}

	public static string SessionId()
	{
		CookieCollection cookies = Cookies.GetCookies(new Uri("https://store.steampowered.com/"));
		for (int i = 0; i < cookies.Count; i++)
		{
			if (cookies[i].Name == "sessionid")
			{
				return cookies[i].Value;
			}
		}
		return null;
	}

	private static string RandomHex()
	{
		Random random = new Random();
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < 32; i++)
		{
			stringBuilder.Append("0123456789abcdef"[random.Next(16)]);
		}
		return stringBuilder.ToString();
	}

	public static async Task<LoginResult> LoginCheck()
	{
		int num = default(int);
		_ = num;
		_ = 0;
		try
		{
			using HttpResponseMessage resp = await _http.GetAsync("https://store.steampowered.com/account/");
			Uri uri = ((resp.RequestMessage != null) ? resp.RequestMessage.RequestUri : null);
			string text = ((uri == null) ? "" : uri.ToString().ToLowerInvariant());
			if (resp.IsSuccessStatusCode && !text.Contains("/login"))
			{
				LoginResult loginResult = new LoginResult();
				loginResult.Ok = true;
				return loginResult;
			}
			LoginResult loginResult2 = new LoginResult();
			loginResult2.Ok = false;
			loginResult2.Error = "auth";
			return loginResult2;
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			while (ex2.InnerException != null)
			{
				ex2 = ex2.InnerException;
			}
			LoginResult loginResult3 = new LoginResult();
			loginResult3.Ok = false;
			loginResult3.Error = "network:" + ex2.Message;
			return loginResult3;
		}
	}

	public static async Task<List<string>> SearchCandidates(int pages)
	{
		List<string> ids = new List<string>();
		HashSet<string> seen = new HashSet<string>();
		for (int page = 1; page <= Math.Max(1, pages); page++)
		{
			string html = await GetText("https://store.steampowered.com/search/?maxprice=free&specials=1&os=win&cc=cn&l=schinese&page=" + page);
			int added = 0;
			foreach (Match item in RxAppId.Matches(html))
			{
				string[] array = item.Groups[1].Value.Split(',');
				foreach (string text in array)
				{
					if (text.Length == 0)
					{
						continue;
					}
					bool flag = true;
					string text2 = text;
					foreach (char c in text2)
					{
						if (c < '0' || c > '9')
						{
							flag = false;
							break;
						}
					}
					if (flag && seen.Add(text))
					{
						ids.Add(text);
						added++;
					}
				}
			}
			if (added == 0)
			{
				break;
			}
			await Task.Delay(800);
		}
		return ids;
	}

	public static async Task<Dictionary<string, object>> GetAppDetails(string appid)
	{
		int num = default(int);
		_ = num;
		_ = 0;
		try
		{
			string json = await GetText("https://store.steampowered.com/api/appdetails?appids=" + appid + "&cc=cn&l=schinese");
			Dictionary<string, object> root = Json.DeserializeObject(json) as Dictionary<string, object>;
			Dictionary<string, object> entry = GetDict(root, appid);
			if (entry == null)
			{
				return null;
			}
			if (!entry.TryGetValue("success", out var ok) || !(ok is bool) || !(bool)ok)
			{
				return null;
			}
			return GetDict(entry, "data");
		}
		catch
		{
			return null;
		}
	}

	public static string DetailsName(Dictionary<string, object> details)
	{
		string str = GetStr(details, "name");
		if (str.Length <= 0)
		{
			return "未知游戏";
		}
		return str;
	}

	public static bool IsClaimable(Dictionary<string, object> details)
	{
		Dictionary<string, object> dict = GetDict(details, "price_overview");
		if (dict != null)
		{
			return GetLong(dict, "discount_percent", -1L) == 100;
		}
		return false;
	}

	public static long DetailsPriceFen(Dictionary<string, object> details)
	{
		Dictionary<string, object> dict = GetDict(details, "price_overview");
		if (dict == null)
		{
			return 0L;
		}
		long @long = GetLong(dict, "initial", -1L);
		if (@long < 0)
		{
			return GetLong(dict, "final", 0L);
		}
		return @long;
	}

	public static string PriceStr(long fen)
	{
		return "¥" + ((double)fen / 100.0).ToString("0.##", CultureInfo.InvariantCulture);
	}

	public static List<string> FreeSubs(Dictionary<string, object> details)
	{
		List<SubHit> list = new List<SubHit>();
		object[] array = AsArray(Get(details, "package_groups"));
		foreach (object obj in array)
		{
			if (!(obj is Dictionary<string, object> d))
			{
				continue;
			}
			object[] array2 = AsArray(Get(d, "subs"));
			foreach (object obj2 in array2)
			{
				if (obj2 is Dictionary<string, object> d2)
				{
					long @long = GetLong(d2, "price_in_cents_with_discount", -1L);
					string text = GetStr(d2, "is_free_license").ToLowerInvariant();
					long long2 = GetLong(d2, "packageid", -1L);
					if (@long == 0 && text == "true" && long2 > 0)
					{
						list.Add(new SubHit
						{
							Id = long2.ToString(CultureInfo.InvariantCulture),
							CanGet = (GetStr(d2, "can_get_free_license") == "1")
						});
					}
				}
			}
		}
		list.Sort((SubHit a, SubHit b) => (b.CanGet ? 1 : 0) - (a.CanGet ? 1 : 0));
		List<string> list2 = new List<string>();
		foreach (SubHit item in list)
		{
			if (!list2.Contains(item.Id))
			{
				list2.Add(item.Id);
			}
		}
		return list2;
	}

	public static async Task<List<string>> SubsFromStorePage(string appid)
	{
		List<string> outp = new List<string>();
		try
		{
			string html = await GetText("https://store.steampowered.com/app/" + appid + "/?cc=cn&l=schinese");
			foreach (Match item in RxFreeForm.Matches(html))
			{
				if (!outp.Contains(item.Groups[1].Value))
				{
					outp.Add(item.Groups[1].Value);
				}
			}
		}
		catch
		{
		}
		return outp;
	}

	public static async Task<bool> IsOwned(string appid)
	{
		return HasApp(await OwnedIds(), appid);
	}

	private static async Task<HashSet<string>> OwnedIds()
	{
		string json = await GetText("https://store.steampowered.com/dynamicstore/userdata/?_=" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
		Dictionary<string, object> data = Json.DeserializeObject(json) as Dictionary<string, object>;
		if (data == null || !data.ContainsKey("rgOwnedApps") || !data.ContainsKey("rgOwnedPackages"))
			throw new InvalidOperationException("Steam 未返回完整的账户许可数据，请重新登录后再试");
		HashSet<string> ids = new HashSet<string>();
		foreach (object id in AsArray(data["rgOwnedApps"])) ids.Add("app:" + Convert.ToString(id, CultureInfo.InvariantCulture));
		foreach (object id in AsArray(data["rgOwnedPackages"])) ids.Add("sub:" + Convert.ToString(id, CultureInfo.InvariantCulture));
		return ids;
	}

	private static bool HasApp(HashSet<string> owned, string appid) { return owned.Contains("app:" + appid); }
	private static bool HasPackage(HashSet<string> owned, string subid) { return owned.Contains("sub:" + subid); }

	public static async Task<bool> Claim(string subid, string appid, string sid)
	{
		int num = default(int);
		_ = num;
		_ = 0;
		try
		{
			Dictionary<string, string> form = new Dictionary<string, string>
			{
				["snr"] = "1_5_9__403",
				["originating_snr"] = "",
				["action"] = "add_to_cart",
				["sessionid"] = sid,
				["subid"] = subid
			};
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, "https://store.steampowered.com/freelicense/addfreelicense/");
			req.Content = new FormUrlEncodedContent(form);
			req.Headers.Referrer = new Uri("https://store.steampowered.com/app/" + appid + "/");
			using HttpResponseMessage resp = await _http.SendAsync(req);
			Uri uri = ((resp.RequestMessage != null) ? resp.RequestMessage.RequestUri : null);
			string text = ((uri == null) ? "" : uri.ToString().ToLowerInvariant());
			return resp.IsSuccessStatusCode && !text.Contains("/login");
		}
		catch
		{
			return false;
		}
	}

	public static async Task<CheckResult> RunCheckAsync(AppConfig cfg, ClaimStore store, IProgress<string> log)
	{
		CheckResult res = new CheckResult
		{
			NewTitles = new List<string>()
		};
		try
		{
			if (SteamAuth.HasRefreshToken())
			{
				try { cfg.Cookie = await SteamAuth.RefreshCookie(cfg.Proxy); }
				catch (Exception) {
					log.Report("\u0002Steam 登录自动刷新失败，请检查网络或重新登录");
					if (string.IsNullOrEmpty(cfg.Cookie)) { res.Error = "auth"; return res; }
				}
			}
			if (string.IsNullOrEmpty(cfg.Cookie))
			{
				log.Report("\u0002Steam 尚未登录，请在设置中使用账号登录");
				res.Error = "nocookie";
				return res;
			}
			ConfigureProxy(cfg.Proxy);
			SetLoginCookie(cfg.Cookie);
			await EnsureSession();
			LoginResult lr = await LoginCheck();
			if (!lr.Ok)
			{
				if (lr.Error.StartsWith("network"))
				{
					log.Report("\u0003网络访问商店失败：" + lr.Error.Substring(8) + "（系统开了代理但代理软件没跑时就会这样；可在设置里把代理填上，或忽略）");
					res.Error = "network";
				}
				else
				{
					log.Report("\u0003Steam 登录无效或已过期，请在设置里重新登录");
					res.Error = "auth";
				}
				return res;
			}
			res.LoginOk = true;
			log.Report("已登录，正在抓取商店免费促销列表…");
			List<string> ids = await SearchCandidates(cfg.SearchPages);
			res.Candidates = ids.Count;
			if (ids.Count == 0)
			{
				log.Report("商店当前没有抓到候选（活动间隙或页面改版）");
				return res;
			}
			log.Report($"发现 {ids.Count} 个候选，逐一确认资格…");
			string sid = SessionId();
			foreach (string appid in ids)
			{
				Dictionary<string, object> details = await GetAppDetails(appid);
				await Task.Delay(900);
				if (details == null || !IsClaimable(details))
				{
					continue;
				}
				string name = DetailsName(details);
				long priceFen = DetailsPriceFen(details);
				string price = PriceStr(priceFen);
				res.Claimable++;
				log.Report($"\ud83c\udf81 限时免费：{name}（原价 {price}）");
				HashSet<string> owned = await OwnedIds();
				if (GetStr(details, "type").Equals("dlc", StringComparison.OrdinalIgnoreCase))
				{
					string parent = GetStr(GetDict(details, "fullgame"), "appid");
					if (parent.Length == 0) { log.Report("\u0002DLC 本体无法确认，跳过领取"); res.Failed++; continue; }
					if (!HasApp(owned, parent)) { log.Report("\u0002DLC 未检测到已拥有的本体，跳过领取"); continue; }
				}
				List<string> subs = FreeSubs(details);
				if (subs.Count == 0)
				{
					subs = await SubsFromStorePage(appid);
				}
				if (subs.Count == 0)
				{
					log.Report("\u0002没找到 0 元许可，跳过");
					continue;
				}
				if (HasApp(owned, appid) || subs.Exists(sub => HasPackage(owned, sub)))
				{
					log.Report($"{name} 已在库里，跳过");
					continue;
				}
				bool done = false;
				foreach (string sub in subs)
				{
					if (await Claim(sub, appid, sid))
					{
						await Task.Delay(2000);
						owned = await OwnedIds();
						if (HasApp(owned, appid) || HasPackage(owned, sub))
						{
							store.Add(appid, new ClaimRecord
							{
								Title = name,
								Sub = sub,
								PriceFen = (int)Math.Min(2147483647L, priceFen),
								Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
							});
							log.Report($"\u0001【领取成功】{name}（原价 {price}）");
							res.NewTitles.Add($"{name}（原价 {price}）");
							done = true;
							break;
						}
						log.Report($"sub {sub} 请求成功但未确认入库，试下一个…");
					}
					else
					{
						log.Report($"sub {sub} 领取失败，试下一个…");
					}
					await Task.Delay(2000);
				}
				if (!done)
				{
					res.Failed++;
				}
			}
			if (res.NewTitles.Count > 0)
			{
				log.Report($"\u0001本次检查完成：新领 {res.NewTitles.Count} 个（{res.Claimable} 个可领）");
			}
			else
			{
				log.Report($"本次检查完成：检查 {res.Claimable} 个候选，新增 0 个，未确认 {res.Failed} 个");
			}
		}
		catch (Exception ex)
		{
			res.Error = ((res.Error == "") ? ex.Message : res.Error);
			log.Report("\u0003检查出错：" + ex.Message);
			Config.LogError("RunCheck: " + ex);
		}
		return res;
	}

	private static object Get(Dictionary<string, object> d, string key)
	{
		if (d == null)
		{
			return null;
		}
		if (!d.TryGetValue(key, out var value))
		{
			return null;
		}
		return value;
	}

	private static Dictionary<string, object> GetDict(Dictionary<string, object> d, string key)
	{
		return Get(d, key) as Dictionary<string, object>;
	}

	private static string GetStr(Dictionary<string, object> d, string key)
	{
		object obj = Get(d, key);
		if (obj != null)
		{
			return obj.ToString();
		}
		return "";
	}

	private static long GetLong(Dictionary<string, object> d, string key, long def)
	{
		object obj = Get(d, key);
		if (obj == null)
		{
			return def;
		}
		if (!long.TryParse(obj.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
		{
			return def;
		}
		return result;
	}

	private static object[] AsArray(object v)
	{
		if (v is object[])
		{
			return (object[])v;
		}
		if (!(v is IEnumerable enumerable) || v is Dictionary<string, object> || v is string)
		{
			return new object[0];
		}
		List<object> list = new List<object>();
		foreach (object item in enumerable)
		{
			list.Add(item);
		}
		return list.ToArray();
	}
}
