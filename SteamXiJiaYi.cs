// 喜加一助手 — Steam 限时免费游戏自动领取
// 托盘常驻，按设定间隔自动检查商店 100% 折扣活动并领取，领到弹 Toast 通知。
// 无边框深色卡片 UI，与护眼小助手同一设计语言。
// 用系统自带 csc.exe 编译，详见 build.bat，无需安装任何 SDK。
//
// 领取流程（2026-08 实测可用端点）：
//   1. 搜索页 maxprice=free&specials=1 抓候选 appid
//   2. api/appdetails 确认 discount_percent==100（100% 折扣）
//   3. package_groups 里找 0 元 is_free_license 的 subid
//   4. POST /freelicense/addfreelicense/ 领取（老 /checkout/addfreelicense 已废弃，
//      会跳 checkout 子域要求重新登录）
//   5. api/appuserdetails 的 is_owned 字段验证入库（仅在已拥有时返回）

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using WForms = System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        bool createdNew;
        using (var mutex = new System.Threading.Mutex(true, "Local\\SteamXiJiaYiWhits", out createdNew))
        {
            if (!createdNew)
            {
                System.Windows.MessageBox.Show("喜加一助手已经在运行了（托盘里的礼物盒图标）。",
                    "喜加一助手", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try
            {
                // 进程级 AUMID：让托盘气泡 Toast 在通知中心归属为"喜加一助手"
                SetCurrentProcessExplicitAppUserModelID(Config.AumId);
            }
            catch { }
            try
            {
                // csc 编译的 exe 无目标框架标记时，TLS 1.2 默认不开，商店握手会失败
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            }
            catch { }
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var win = new MainWindow();
            app.Run(win);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string AppID);
}

// ─────────────────────────────────────────────────────────────────────────────
// 常量与数据
// ─────────────────────────────────────────────────────────────────────────────
static class Config
{
    public const string AppName = "喜加一助手";
    public const string AumId = "whits.SteamXiJiaYi";

    public static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".steam_xijiayi");
    public static readonly string ConfigFile = Path.Combine(DataDir, "config.json");
    public static readonly string ClaimedFile = Path.Combine(DataDir, "claimed.json");
    public static readonly string LogFile = Path.Combine(DataDir, "error.log");

    // 配色：玫瑰→橙 主色（礼物），成功绿 / 警告黄 / 错误红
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
            File.AppendAllText(LogFile,
                string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}\r\n", DateTime.Now, msg), Encoding.UTF8);
        }
        catch { }
    }
}

class AppConfig
{
    public string Cookie = "";
    public int IntervalHours = 6;
    public int SearchPages = 2;
    public string Proxy = "";

    static readonly Regex RxCookie = new Regex("\"steamLoginSecure\"\\s*:\\s*\"([^\"]*)\"");
    static readonly Regex RxInterval = new Regex("\"interval_hours\"\\s*:\\s*(\\d+)");
    static readonly Regex RxPages = new Regex("\"search_pages\"\\s*:\\s*(\\d+)");
    static readonly Regex RxProxy = new Regex("\"proxy\"\\s*:\\s*\"([^\"]*)\"");

    public static AppConfig Load()
    {
        var c = new AppConfig();
        try
        {
            string json = File.ReadAllText(Config.ConfigFile, Encoding.UTF8);
            Match m = RxCookie.Match(json);
            if (m.Success) c.Cookie = UnescapeJson(m.Groups[1].Value);
            m = RxInterval.Match(json);
            if (m.Success)
            {
                int v;
                if (int.TryParse(m.Groups[1].Value, out v) && v >= 1 && v <= 72) c.IntervalHours = v;
            }
            m = RxPages.Match(json);
            if (m.Success)
            {
                int v;
                if (int.TryParse(m.Groups[1].Value, out v) && v >= 1 && v <= 5) c.SearchPages = v;
            }
            m = RxProxy.Match(json);
            if (m.Success) c.Proxy = UnescapeJson(m.Groups[1].Value).Trim();
        }
        catch { }
        return c;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Config.DataDir);
            string json = "{\"steamLoginSecure\":\"" + Esc(Cookie) +
                          "\",\"interval_hours\":" + IntervalHours +
                          ",\"search_pages\":" + SearchPages +
                          ",\"proxy\":\"" + Esc(Proxy) + "\"}";
            File.WriteAllText(Config.ConfigFile, json, new UTF8Encoding(false));
        }
        catch (Exception e) { Config.LogError("保存配置失败: " + e.Message); }
    }

    static string Esc(string s)
    {
        return s == null ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    static string UnescapeJson(string s)
    {
        return s.Replace("\\\"", "\"").Replace("\\\\", "\\");
    }
}

class ClaimRecord
{
    public string Title { get; set; }
    public string Sub { get; set; }
    public int PriceFen { get; set; }
    public string Time { get; set; }
}

class ClaimStore
{
    readonly object _lock = new object();
    Dictionary<string, ClaimRecord> _items = new Dictionary<string, ClaimRecord>();
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    public void Load()
    {
        try
        {
            if (!File.Exists(Config.ClaimedFile)) return;
            string json = File.ReadAllText(Config.ClaimedFile, Encoding.UTF8);
            var d = Json.Deserialize<Dictionary<string, ClaimRecord>>(json);
            if (d != null) _items = d;
        }
        catch (Exception e) { Config.LogError("读取领取记录失败: " + e.Message); }
    }

    public void Save()
    {
        try
        {
            Dictionary<string, ClaimRecord> snapshot;
            lock (_lock) { snapshot = new Dictionary<string, ClaimRecord>(_items); }
            Directory.CreateDirectory(Config.DataDir);
            File.WriteAllText(Config.ClaimedFile, Json.Serialize(snapshot), new UTF8Encoding(false));
        }
        catch (Exception e) { Config.LogError("保存领取记录失败: " + e.Message); }
    }

    public bool Has(string appid) { lock (_lock) { return _items.ContainsKey(appid); } }

    public int Count { get { lock (_lock) { return _items.Count; } } }

    public void Add(string appid, ClaimRecord rec)
    {
        lock (_lock) { _items[appid] = rec; }
        Save();
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// Steam 商店客户端
// ─────────────────────────────────────────────────────────────────────────────
class CheckResult
{
    public bool LoginOk;
    public string Error = "";
    public int Candidates;
    public int Claimable;
    public int Failed;
    public List<string> NewTitles;
}

static class SteamClient
{
    const string Store = "https://store.steampowered.com";
    const string UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
                      "(KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";

    static readonly CookieContainer Cookies = new CookieContainer();
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static readonly object _netLock = new object();
    static HttpClient _http;
    static string _currentProxy;

    static readonly Regex RxAppId = new Regex("data-ds-appid=\"([0-9,]+)\"");
    static readonly Regex RxFreeForm =
        new Regex("freelicense/addfreelicense[\\s\\S]{0,600}?name=\"subid\"\\s+value=\"(\\d+)\"");

    // 按配置（重）建 HttpClient。默认直连：系统代理(WinINET)开着但代理软件没跑时，
    // 默认走代理会导致所有请求失败（2026-08-30 实测踩坑）
    public static void ConfigureProxy(string proxy)
    {
        string p = (proxy ?? "").Trim();
        lock (_netLock)
        {
            if (_http != null && _currentProxy == p) return;
            var handler = new HttpClientHandler
            {
                CookieContainer = Cookies,
                UseCookies = true,
                UseProxy = p.Length > 0,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            };
            if (p.Length > 0) handler.Proxy = new WebProxy(p);
            var client = new HttpClient(handler);
            client.Timeout = TimeSpan.FromSeconds(60);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UA);
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9,en;q=0.8");
            var old = _http;
            _http = client;
            _currentProxy = p;
            if (old != null) { try { old.Dispose(); } catch { } }
        }
    }

    static async Task<string> GetText(string url)
    {
        using (var resp = await _http.GetAsync(url))
        {
            resp.EnsureSuccessStatusCode();
            byte[] bytes = await resp.Content.ReadAsByteArrayAsync();
            return Encoding.UTF8.GetString(bytes);
        }
    }

    // ── 登录与会话 ──────────────────────────────────────────────────────────
    public static void SetLoginCookie(string value)
    {
        // CookieContainer 没有 Remove；同名/同域/同路径的 Add 会直接覆盖旧值
        var c = new Cookie("steamLoginSecure", value, "/") { Domain = ".steampowered.com" };
        Cookies.Add(c);
    }

    public static async Task EnsureSession()
    {
        try { await GetText(Store + "/?cc=cn"); } catch { }
        if (SessionId() == null)
        {
            // 服务器没下发时自造一个（领取表单要求 sessionid 与 cookie 一致即可）
            var c = new Cookie("sessionid", RandomHex(), "/") { Domain = ".steampowered.com" };
            Cookies.Add(c);
        }
    }

    public static string SessionId()
    {
        var col = Cookies.GetCookies(new Uri(Store + "/"));
        for (int i = 0; i < col.Count; i++)
        {
            if (col[i].Name == "sessionid") return col[i].Value;
        }
        return null;
    }

    static string RandomHex()
    {
        var r = new Random();
        var sb = new StringBuilder();
        const string hex = "0123456789abcdef";
        for (int i = 0; i < 32; i++) sb.Append(hex[r.Next(16)]);
        return sb.ToString();
    }

    public class LoginResult { public bool Ok; public string Error = ""; }

    public static async Task<LoginResult> LoginCheck()
    {
        try
        {
            using (var resp = await _http.GetAsync(Store + "/account/"))
            {
                Uri uri = resp.RequestMessage != null ? resp.RequestMessage.RequestUri : null;
                string u = uri == null ? "" : uri.ToString().ToLowerInvariant();
                if (resp.IsSuccessStatusCode && !u.Contains("/login"))
                    return new LoginResult { Ok = true };
                return new LoginResult { Ok = false, Error = "auth" };
            }
        }
        catch (Exception e)
        {
            Exception inner = e;
            while (inner.InnerException != null) inner = inner.InnerException;
            return new LoginResult { Ok = false, Error = "network:" + inner.Message };
        }
    }

    // ── 候选抓取 ────────────────────────────────────────────────────────────
    public static async Task<List<string>> SearchCandidates(int pages)
    {
        var ids = new List<string>();
        var seen = new HashSet<string>();
        for (int page = 1; page <= Math.Max(1, pages); page++)
        {
            string html = await GetText(Store +
                "/search/?maxprice=free&specials=1&os=win&cc=cn&l=schinese&page=" + page);
            int added = 0;
            foreach (Match m in RxAppId.Matches(html))
            {
                foreach (string part in m.Groups[1].Value.Split(','))
                {
                    if (part.Length == 0) continue;
                    bool digits = true;
                    foreach (char ch in part) if (ch < '0' || ch > '9') { digits = false; break; }
                    if (!digits) continue;
                    if (seen.Add(part)) { ids.Add(part); added++; }
                }
            }
            if (added == 0) break;
            await Task.Delay(800);
        }
        return ids;
    }

    // ── 详情与资格 ──────────────────────────────────────────────────────────
    public static async Task<Dictionary<string, object>> GetAppDetails(string appid)
    {
        try
        {
            // 注意：appdetails 的 filters 参数会被服务端静默丢弃，必须拉完整数据
            string json = await GetText(Store + "/api/appdetails?appids=" + appid + "&cc=cn&l=schinese");
            var root = Json.DeserializeObject(json) as Dictionary<string, object>;
            var entry = GetDict(root, appid);
            if (entry == null) return null;
            object ok;
            if (!entry.TryGetValue("success", out ok) || !(ok is bool) || !(bool)ok) return null;
            return GetDict(entry, "data");
        }
        catch { return null; }
    }

    public static string DetailsName(Dictionary<string, object> details)
    {
        string n = GetStr(details, "name");
        return n.Length > 0 ? n : "未知游戏";
    }

    public static bool IsClaimable(Dictionary<string, object> details)
    {
        // 只认"原价商品现在免费"：price_overview 折扣 100%（纯 F2P 没有 price_overview）
        var po = GetDict(details, "price_overview");
        return po != null && GetLong(po, "discount_percent", -1) == 100;
    }

    public static long DetailsPriceFen(Dictionary<string, object> details)
    {
        var po = GetDict(details, "price_overview");
        if (po == null) return 0;
        long v = GetLong(po, "initial", -1);
        return v >= 0 ? v : GetLong(po, "final", 0);
    }

    public static string PriceStr(long fen)
    {
        return "¥" + (fen / 100.0).ToString("0.##", CultureInfo.InvariantCulture);
    }

    class SubHit { public string Id; public bool CanGet; }

    public static List<string> FreeSubs(Dictionary<string, object> details)
    {
        var hits = new List<SubHit>();
        foreach (object g in AsArray(Get(details, "package_groups")))
        {
            var gd = g as Dictionary<string, object>;
            if (gd == null) continue;
            foreach (object s in AsArray(Get(gd, "subs")))
            {
                var sd = s as Dictionary<string, object>;
                if (sd == null) continue;
                long price = GetLong(sd, "price_in_cents_with_discount", -1);
                string freeLic = GetStr(sd, "is_free_license").ToLowerInvariant();
                long pid = GetLong(sd, "packageid", -1);
                if (price == 0 && freeLic == "true" && pid > 0)
                {
                    hits.Add(new SubHit
                    {
                        Id = pid.ToString(CultureInfo.InvariantCulture),
                        CanGet = GetStr(sd, "can_get_free_license") == "1",
                    });
                }
            }
        }
        hits.Sort(delegate(SubHit a, SubHit b) { return (b.CanGet ? 1 : 0) - (a.CanGet ? 1 : 0); });
        var outp = new List<string>();
        foreach (SubHit h in hits)
        {
            if (!outp.Contains(h.Id)) outp.Add(h.Id);
        }
        return outp;
    }

    public static async Task<List<string>> SubsFromStorePage(string appid)
    {
        var outp = new List<string>();
        try
        {
            string html = await GetText(Store + "/app/" + appid + "/?cc=cn&l=schinese");
            foreach (Match m in RxFreeForm.Matches(html))
            {
                if (!outp.Contains(m.Groups[1].Value)) outp.Add(m.Groups[1].Value);
            }
        }
        catch { }
        return outp;
    }

    // ── 所有权与领取 ────────────────────────────────────────────────────────
    public static async Task<bool> IsOwned(string appid)
    {
        try
        {
            string json = await GetText(Store + "/api/appuserdetails?appids=" + appid + "&cc=cn&l=schinese");
            var root = Json.DeserializeObject(json) as Dictionary<string, object>;
            var data = GetDict(GetDict(root, appid), "data");
            if (data == null) return false;
            object owned;
            // 仅在已拥有时才返回 is_owned 字段，缺失视为未拥有
            if (!data.TryGetValue("is_owned", out owned)) return false;
            return owned is bool ? (bool)owned : owned.ToString().ToLowerInvariant() == "true";
        }
        catch { return false; }
    }

    public static async Task<bool> Claim(string subid, string appid, string sid)
    {
        try
        {
            var form = new Dictionary<string, string>();
            form["snr"] = "1_5_9__403";
            form["originating_snr"] = "";
            form["action"] = "add_to_cart";
            form["sessionid"] = sid;
            form["subid"] = subid;
            using (var req = new HttpRequestMessage(HttpMethod.Post, Store + "/freelicense/addfreelicense/"))
            {
                req.Content = new FormUrlEncodedContent(form);
                req.Headers.Referrer = new Uri(Store + "/app/" + appid + "/");
                using (var resp = await _http.SendAsync(req))
                {
                    // 凭证失效时商店会重定向到登录页且状态码仍是 200，必须排除
                    Uri uri = resp.RequestMessage != null ? resp.RequestMessage.RequestUri : null;
                    string u = uri == null ? "" : uri.ToString().ToLowerInvariant();
                    return resp.IsSuccessStatusCode && !u.Contains("/login");
                }
            }
        }
        catch { return false; }
    }

    // ── 一次完整检查 ────────────────────────────────────────────────────────
    public static async Task<CheckResult> RunCheckAsync(AppConfig cfg, ClaimStore store, IProgress<string> log)
    {
        var res = new CheckResult();
        res.NewTitles = new List<string>();
        try
        {
            if (string.IsNullOrEmpty(cfg.Cookie))
            {
                log.Report("\x02未配置 Steam 凭证，请在设置里粘贴 steamLoginSecure");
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
                    log.Report("\x03网络访问商店失败：" + lr.Error.Substring(8) +
                               "（系统开了代理但代理软件没跑时就会这样；可在设置里把代理填上，或忽略）");
                    res.Error = "network";
                }
                else
                {
                    log.Report("\x03凭证无效或已过期，请在设置里重新复制 steamLoginSecure");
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
            log.Report(string.Format("发现 {0} 个候选，逐一确认资格…", ids.Count));
            string sid = SessionId();

            foreach (string appid in ids)
            {
                if (store.Has(appid)) continue;   // 本应用之前已领过，安静跳过
                var details = await GetAppDetails(appid);
                await Task.Delay(900);
                if (details == null) continue;
                if (!IsClaimable(details)) continue;

                string name = DetailsName(details);
                long priceFen = DetailsPriceFen(details);
                string price = PriceStr(priceFen);
                res.Claimable++;
                log.Report(string.Format("🎁 限时免费：{0}（原价 {1}）", name, price));

                List<string> subs = FreeSubs(details);
                if (subs.Count == 0) subs = await SubsFromStorePage(appid);
                if (subs.Count == 0)
                {
                    log.Report("\x02没找到 0 元许可，跳过");
                    continue;
                }
                if (await IsOwned(appid))
                {
                    log.Report(string.Format("{0} 已在库里，跳过", name));
                    continue;
                }

                bool done = false;
                foreach (string sub in subs)
                {
                    if (await Claim(sub, appid, sid))
                    {
                        await Task.Delay(2000);
                        if (await IsOwned(appid))
                        {
                            store.Add(appid, new ClaimRecord
                            {
                                Title = name,
                                Sub = sub,
                                PriceFen = (int)Math.Min(int.MaxValue, priceFen),
                                Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                            });
                            log.Report(string.Format("\x01【领取成功】{0}（原价 {1}）", name, price));
                            res.NewTitles.Add(string.Format("{0}（原价 {1}）", name, price));
                            done = true;
                            break;
                        }
                        log.Report(string.Format("sub {0} 请求成功但未确认入库，试下一个…", sub));
                    }
                    else
                    {
                        log.Report(string.Format("sub {0} 领取失败，试下一个…", sub));
                    }
                    await Task.Delay(2000);
                }
                if (!done) res.Failed++;
            }

            if (res.NewTitles.Count > 0)
                log.Report(string.Format("\x01本次检查完成：新领 {0} 个（{1} 个可领）",
                    res.NewTitles.Count, res.Claimable));
            else
                log.Report(string.Format("本次检查完成：{0} 个可领的都已拥有，没有新的", res.Claimable));
        }
        catch (Exception e)
        {
            res.Error = res.Error == "" ? e.Message : res.Error;
            log.Report("\x03检查出错：" + e.Message);
            Config.LogError("RunCheck: " + e);
        }
        return res;
    }

    // ── JSON 取值辅助 ───────────────────────────────────────────────────────
    static object Get(Dictionary<string, object> d, string key)
    {
        if (d == null) return null;
        object v;
        return d.TryGetValue(key, out v) ? v : null;
    }

    static Dictionary<string, object> GetDict(Dictionary<string, object> d, string key)
    {
        return Get(d, key) as Dictionary<string, object>;
    }

    static string GetStr(Dictionary<string, object> d, string key)
    {
        object v = Get(d, key);
        return v == null ? "" : v.ToString();
    }

    static long GetLong(Dictionary<string, object> d, string key, long def)
    {
        object v = Get(d, key);
        if (v == null) return def;
        long r;
        return long.TryParse(v.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out r) ? r : def;
    }

    static object[] AsArray(object v)
    {
        if (v is object[]) return (object[])v;
        var list = v as System.Collections.IEnumerable;
        if (list == null || v is Dictionary<string, object> || v is string) return new object[0];
        var outp = new List<object>();
        foreach (object x in list) outp.Add(x);
        return outp.ToArray();
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// UI 工厂
// ─────────────────────────────────────────────────────────────────────────────
static class Ui
{
    public static Brush ColorBrush(string hex) { return new SolidColorBrush(Config.FromHex(hex)); }

    public static Brush GhostBrush(string hex)
    {
        var b = Config.FromHex(hex);
        b.A = 0x66;
        return new SolidColorBrush(b);
    }

    public static Brush Grad(string a, string b)
    {
        return new LinearGradientBrush(Config.FromHex(a), Config.FromHex(b), 90);
    }

    public static TextBlock MakeLabel(string text, double size, Color color, bool bold)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = new SolidColorBrush(color),
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
    }

    public static Button MakeButton(string text, Brush bg, Brush hover, Brush pressed, Brush fg,
        double width, double height, double radius, double fontSize)
    {
        var btn = new Button
        {
            Content = text, Width = width, Height = height, Cursor = Cursors.Hand,
            FontSize = fontSize, FontWeight = FontWeights.Bold, Foreground = fg, Background = bg,
            BorderThickness = new Thickness(0),
            FocusVisualStyle = null,
        };
        var tpl = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border), "bd");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Border.BackgroundProperty));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetValue(TextBlock.ForegroundProperty, new TemplateBindingExtension(Control.ForegroundProperty));
        border.AppendChild(content);
        tpl.VisualTree = border;
        var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        over.Setters.Add(new Setter(Border.BackgroundProperty, hover, "bd"));
        var down = new Trigger { Property = Button.IsPressedProperty, Value = true };
        down.Setters.Add(new Setter(Border.BackgroundProperty, pressed, "bd"));
        var dis = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        dis.Setters.Add(new Setter(Border.BackgroundProperty, GhostBrush("#334155"), "bd"));
        dis.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromArgb(0x55, 0xE2, 0xE8, 0xF0))));
        tpl.Triggers.Add(over); tpl.Triggers.Add(down); tpl.Triggers.Add(dis);
        btn.Template = tpl;
        return btn;
    }

    public static Button MakeCaptionButton(string glyph)
    {
        return MakeButton(glyph,
            new SolidColorBrush(Colors.Transparent),
            new SolidColorBrush(Color.FromArgb(0x33, 255, 255, 255)),
            new SolidColorBrush(Color.FromArgb(0x22, 255, 255, 255)),
            ColorBrush("#94A3B8"), 32, 26, 6, 10);
    }

    // Lucide 风格礼物盒（ISC 协议开源图形）：白描边 + 玫瑰橙渐变圆角方块
    public static FrameworkElement GiftGlyph(double size)
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(GlyphPath("M4,8 L20,8 A1,1 0 0 1 21,9 L21,11 A1,1 0 0 1 20,12 L4,12 A1,1 0 0 1 3,11 L3,9 A1,1 0 0 1 4,8 Z"));
        canvas.Children.Add(GlyphPath("M12,8 L12,21"));
        canvas.Children.Add(GlyphPath("M19,12 L19,19 A2,2 0 0 1 17,21 L7,21 A2,2 0 0 1 5,19 L5,12"));
        canvas.Children.Add(GlyphPath("M7.5,8 A2.5,2.5 0 0 1 7.5,3 A4.8,8 0 0 1 12,8 A4.8,8 0 0 1 16.5,3 A2.5,2.5 0 0 1 16.5,8"));
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size * 0.33),
            Background = new LinearGradientBrush(Config.AccentA, Config.AccentB, 45),
            Child = new Viewbox { Child = canvas, Margin = new Thickness(1) },
        };
    }

    static System.Windows.Shapes.Path GlyphPath(string data)
    {
        return new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(data),
            Stroke = Brushes.White,
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// 毛玻璃三级兜底（主窗口/设置窗口共用）：
// Win11 原生 Acrylic 背板 → Win10 组合属性 Acrylic → 实底渐变
// ─────────────────────────────────────────────────────────────────────────────
static class Glass
{
    public static Brush DeepBackground()
    {
        var grad = new LinearGradientBrush();
        grad.StartPoint = new Point(0, 0);
        grad.EndPoint = new Point(0, 1);
        grad.GradientStops.Add(new GradientStop(Config.FromHex("#0C1424"), 0));
        grad.GradientStops.Add(new GradientStop(Config.FromHex("#142138"), 1));
        return grad;
    }

    public static void Apply(Window w, Border veil)
    {
        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(w).Handle;
            int round = 2;    // DWMWCP_ROUND
            DwmSetWindowAttribute(hwnd, 33, ref round, 4);
            int dark = 1;     // 深色基调 Acrylic
            DwmSetWindowAttribute(hwnd, 20, ref dark, 4);

            // 先把 DWM 玻璃区域铺满整窗，再声明背板类型（GlassFrameThickness=-1）
            var full = new MARGINS
            {
                cxLeftWidth = -1, cxRightWidth = -1,
                cyTopHeight = -1, cyBottomHeight = -1,
            };
            DwmExtendFrameIntoClientArea(hwnd, ref full);

            int backdrop = 3; // DWMSBT_TRANSIENTWINDOW
            if (DwmSetWindowAttribute(hwnd, 38, ref backdrop, 4) == 0) return;
        }
        catch (Exception e) { Config.LogError("Glass win11: " + e.Message); }

        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(w).Handle;
            var policy = new ACCENT_POLICY
            {
                AccentState = 4,                            // ACCENT_ENABLE_ACRYLICBLURBEHIND
                GradientColor = 0xCC24140C,                 // ABGR：#0C1424，透明度 80%
            };
            IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ACCENT_POLICY)));
            try
            {
                Marshal.StructureToPtr(policy, ptr, false);
                var data = new WINDOWCOMPOSITIONATTRIBDATA
                {
                    Attrib = 19,                            // WCA_ACCENT_POLICY
                    Data = ptr,
                    SizeOfData = Marshal.SizeOf(typeof(ACCENT_POLICY)),
                };
                if (SetWindowCompositionAttribute(hwnd, ref data) != 0) return;
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }
        catch (Exception e) { Config.LogError("Glass win10: " + e.Message); }

        // 全部失败：恢复实底渐变 + 去掉纱
        if (veil != null) veil.Background = Brushes.Transparent;
        w.Background = DeepBackground();
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    struct MARGINS
    {
        public int cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

    [StructLayout(LayoutKind.Sequential)]
    struct ACCENT_POLICY
    {
        public int AccentState;
        public int AccentFlags;
        public uint GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WINDOWCOMPOSITIONATTRIBDATA
    {
        public int Attrib;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WINDOWCOMPOSITIONATTRIBDATA data);
}

// ─────────────────────────────────────────────────────────────────────────────
// 主窗口
// ─────────────────────────────────────────────────────────────────────────────
class MainWindow : Window
{
    readonly AppConfig _cfg = AppConfig.Load();
    readonly ClaimStore _store = new ClaimStore();

    bool _checking;
    bool _quit;
    bool _hideTipShown;
    DateTime? _lastCheck;
    DateTime? _nextCheck;
    int _loginState;   // 0 未知 / 1 已登录 / 2 凭证失效 / 3 未配置

    // UI
    TextBlock _loginChip, _intervalLabel;
    Button _btnCheck, _btnSettings;
    TextBlock _stClaimed, _stLast, _stNext;
    StackPanel _logPanel;
    ScrollViewer _logScroll;
    Border _veil;

    WForms.NotifyIcon _tray;
    System.Windows.Controls.MenuItem _miCheck, _miAutoStart;
    ContextMenu _trayMenu;
    Window _menuHost;

    System.Drawing.Icon _appIcon;

    public MainWindow()
    {
        Title = Config.AppName;
        Width = 460; Height = 640;
        MinWidth = MaxWidth = Width;
        MinHeight = MaxHeight = Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        Background = Brushes.Transparent;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        Foreground = Ui.ColorBrush("#F1F5F9");
        Icon = GetAppIconSource();
        _store.Load();

        var chrome = new System.Windows.Shell.WindowChrome();
        chrome.CaptionHeight = 44;
        chrome.ResizeBorderThickness = new Thickness(4);
        chrome.GlassFrameThickness = new Thickness(-1);
        chrome.CornerRadius = new CornerRadius(0);
        chrome.UseAeroCaptionButtons = false;
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, chrome);

        BuildLayout();
        InitTray();

        SourceInitialized += delegate { OnSourceInit(); };
        Closing += OnClosing;
        Loaded += delegate { StartBackground(); };
    }

    // ── 布局 ────────────────────────────────────────────────────────────────
    void BuildLayout()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });                    // 标题栏
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                       // 状态 chip
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                       // 统计
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                       // 检查按钮
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });  // 日志
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                       // 底部

        var titleBar = BuildTitleBar();
        Grid.SetRow(titleBar, 0);
        root.Children.Add(titleBar);

        _loginChip = Ui.MakeLabel("● 正在初始化…", 10.5, Color.FromRgb(0x94, 0xA3, 0xB8), false);
        _loginChip.Margin = new Thickness(0, 2, 0, 6);
        Grid.SetRow(_loginChip, 1);
        root.Children.Add(_loginChip);

        var stats = BuildStatsBar();
        Grid.SetRow(stats, 2);
        root.Children.Add(stats);

        _btnCheck = Ui.MakeButton("立即检查",
            Ui.Grad("#F43F5E", "#E11D48"), Ui.Grad("#FB7185", "#F43F5E"), Ui.Grad("#E11D48", "#BE123C"),
            Ui.ColorBrush("#FFFFFF"), double.NaN, 46, 14, 13.5);
        _btnCheck.Margin = new Thickness(24, 8, 24, 12);
        _btnCheck.Click += delegate { ForceCheck(); };
        Grid.SetRow(_btnCheck, 3);
        root.Children.Add(_btnCheck);

        var logCard = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x0D, 255, 255, 255)),
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(24, 0, 24, 12),
            Padding = new Thickness(14, 10, 14, 10),
        };
        _logScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        _logPanel = new StackPanel();
        _logScroll.Content = _logPanel;
        logCard.Child = _logScroll;
        Grid.SetRow(logCard, 4);
        root.Children.Add(logCard);

        var bottom = new Grid { Margin = new Thickness(24, 0, 24, 18) };
        _btnSettings = Ui.MakeButton("设置",
            Ui.GhostBrush("#334155"), Ui.GhostBrush("#475569"), Ui.GhostBrush("#1E293B"),
            Ui.ColorBrush("#E2E8F0"), 110, 38, 12, 12.5);
        _btnSettings.HorizontalAlignment = HorizontalAlignment.Left;
        _btnSettings.Click += delegate { OpenSettings(); };
        bottom.Children.Add(_btnSettings);
        _intervalLabel = Ui.MakeLabel("", 10.5, Color.FromRgb(0x94, 0xA3, 0xB8), false);
        _intervalLabel.VerticalAlignment = VerticalAlignment.Center;
        bottom.Children.Add(_intervalLabel);
        Grid.SetRow(bottom, 5);
        root.Children.Add(bottom);

        // 深色半透明纱：透出模糊背景的同时保证文字对比度
        _veil = new Border { Background = MakeVeil() };
        _veil.Child = root;
        Content = _veil;

        AddLog("喜加一助手已启动，等待首次检查…");
        UpdateStats();
        UpdateStatusLabels();
    }

    UIElement BuildTitleBar()
    {
        var grid = new Grid();
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 0, 0),
        };
        var glyph = Ui.GiftGlyph(22);
        glyph.Margin = new Thickness(0, 0, 8, 0);
        left.Children.Add(glyph);
        left.Children.Add(Ui.MakeLabel(Config.AppName, 12, Color.FromRgb(0xCB, 0xD5, 0xE1), true));
        grid.Children.Add(left);

        var btns = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        var bMin = Ui.MakeCaptionButton("─");
        bMin.Click += delegate { HideToTray(); };
        var bClose = Ui.MakeCaptionButton("✕");
        bClose.Click += delegate { HideToTray(); };
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(bMin, true);
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(bClose, true);
        btns.Children.Add(bMin);
        btns.Children.Add(bClose);
        grid.Children.Add(btns);
        return grid;
    }

    UIElement BuildStatsBar()
    {
        var card = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x0D, 255, 255, 255)),
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(24, 0, 24, 4),
            Padding = new Thickness(8, 12, 8, 13),
        };
        var grid = new Grid();
        for (int i = 0; i < 5; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        _stClaimed = MakeStatValue(grid, 0, "累计领取");
        _stLast = MakeStatValue(grid, 2, "上次检查");
        _stNext = MakeStatValue(grid, 4, "下次检查");
        AddVLine(grid, 1);
        AddVLine(grid, 3);
        card.Child = grid;
        return card;
    }

    TextBlock MakeStatValue(Grid grid, int col, string caption)
    {
        var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var val = new TextBlock
        {
            Text = "—", FontSize = 15, FontWeight = FontWeights.Bold,
            Foreground = Ui.ColorBrush("#F8FAFC"),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var cap = Ui.MakeLabel(caption, 10, Color.FromRgb(0x94, 0xA3, 0xB8), false);
        cap.HorizontalAlignment = HorizontalAlignment.Center;
        cap.Margin = new Thickness(0, 2, 0, 0);
        panel.Children.Add(val);
        panel.Children.Add(cap);
        Grid.SetColumn(panel, col);
        grid.Children.Add(panel);
        return val;
    }

    void AddVLine(Grid grid, int col)
    {
        var line = new System.Windows.Shapes.Rectangle
        {
            Width = 1, Height = 30, Fill = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(line, col);
        grid.Children.Add(line);
    }

    Brush MakeVeil()
    {
        var grad = new LinearGradientBrush();
        grad.StartPoint = new Point(0, 0);
        grad.EndPoint = new Point(0, 1);
        grad.GradientStops.Add(new GradientStop(Color.FromArgb(0x99, 0x0A, 0x10, 0x1C), 0));
        grad.GradientStops.Add(new GradientStop(Color.FromArgb(0x8C, 0x16, 0x22, 0x3A), 1));
        return grad;
    }

    // ── 日志 ────────────────────────────────────────────────────────────────
    // 消息前缀 \x01 成功 / \x02 警告 / \x03 错误，其余默认灰
    void AddLog(string raw)
    {
        if (_logPanel == null) return;
        Brush color = Ui.ColorBrush("#94A3B8");
        string text = raw ?? "";
        if (text.Length > 0 && text[0] <= '\x03')
        {
            char m = text[0];
            text = text.Substring(1);
            if (m == '\x01') color = Ui.ColorBrush("#34D399");
            else if (m == '\x02') color = Ui.ColorBrush("#FBBF24");
            else color = Ui.ColorBrush("#F87171");
        }
        var tb = new TextBlock
        {
            Text = string.Format("{0:HH:mm:ss}  {1}", DateTime.Now, text),
            FontSize = 10.5,
            Foreground = color,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 2),
        };
        _logPanel.Children.Add(tb);
        while (_logPanel.Children.Count > 150) _logPanel.Children.Remove(_logPanel.Children[0]);
        _logScroll.ScrollToEnd();
    }

    // ── 检查调度 ────────────────────────────────────────────────────────────
    async void StartBackground()
    {
        await Task.Delay(1200);
        while (!_quit)
        {
            await RunCheckSafe(false);
            if (_quit) return;
            _nextCheck = DateTime.Now.AddHours(_cfg.IntervalHours);
            UpdateStatusLabels();
            UpdateStats();
            UpdateTrayText();
            while (!_quit && DateTime.Now < _nextCheck)
                await Task.Delay(1000);
        }
    }

    async void ForceCheck()
    {
        if (_checking) return;
        _nextCheck = DateTime.Now.AddHours(_cfg.IntervalHours);
        try
        {
            await RunCheckSafe(true);
        }
        catch (Exception e) { Config.LogError("ForceCheck: " + e); }
    }

    async Task RunCheckSafe(bool manual)
    {
        if (_checking) return;
        _checking = true;
        SetCheckingUI(true);
        try
        {
            var res = await SteamClient.RunCheckAsync(_cfg, _store, new Progress<string>(AddLog));
            _lastCheck = DateTime.Now;
            if (res.LoginOk) _loginState = 1;
            else if (res.Error == "auth") _loginState = 2;
            else if (res.Error == "nocookie") _loginState = 3;
            else if (res.Error == "network") _loginState = 4;

            if (res.NewTitles.Count > 0)
            {
                _store.Save();
                if (res.NewTitles.Count == 1)
                    Toast("🎁 喜加一！", "已领取 " + res.NewTitles[0] + "，已加入 Steam 库");
                else
                    Toast("🎁 喜加一 ×" + res.NewTitles.Count,
                        "已领取：" + string.Join("、", res.NewTitles.ToArray()));
            }
            else if (!manual && res.Error == "auth")
            {
                Toast("Steam 凭证已过期", "打开喜加一助手 → 设置，重新复制 steamLoginSecure");
            }
            if (res.Failed > 0)
                AddLog(string.Format("\x02有 {0} 个游戏未能自动领取，可去商店页手动点一下", res.Failed));
        }
        catch (Exception e)
        {
            Config.LogError("RunCheckSafe: " + e);
        }
        finally
        {
            _checking = false;
            SetCheckingUI(false);
            UpdateStatusLabels();
            UpdateStats();
            UpdateTrayText();
        }
    }

    void SetCheckingUI(bool checking)
    {
        _btnCheck.IsEnabled = !checking;
        _btnCheck.Content = checking ? "检查中…" : "立即检查";
        _btnSettings.IsEnabled = !checking;
    }

    // ── UI 状态同步 ────────────────────────────────────────────────────────
    void UpdateStatusLabels()
    {
        string interval = string.Format("每 {0} 小时自动检查", _cfg.IntervalHours);
        _intervalLabel.Text = interval + " · 领到会弹通知";
        Color c;
        string text;
        if (_loginState == 1) { c = Config.FromHex("#34D399"); text = "● 已登录 · " + interval; }
        else if (_loginState == 2) { c = Config.FromHex("#F87171"); text = "● 凭证失效，请在设置里更新"; }
        else if (_loginState == 3) { c = Config.FromHex("#FBBF24"); text = "● 未配置凭证，请在设置里粘贴"; }
        else if (_loginState == 4) { c = Config.FromHex("#FBBF24"); text = "● 网络异常：代理没在跑？可在设置里配置代理"; }
        else { c = Color.FromRgb(0x94, 0xA3, 0xB8); text = "● " + interval; }
        _loginChip.Text = text;
        _loginChip.Foreground = new SolidColorBrush(c);
    }

    void UpdateStats()
    {
        _stClaimed.Text = string.Format("{0} 个", _store.Count);
        _stLast.Text = _lastCheck.HasValue ? _lastCheck.Value.ToString("HH:mm") : "—";
        _stNext.Text = _checking ? "检查中…" : (_nextCheck.HasValue ? _nextCheck.Value.ToString("HH:mm") : "—");
    }

    void UpdateTrayText()
    {
        try
        {
            string next = _checking ? "检查中"
                : (_nextCheck.HasValue ? "下次 " + _nextCheck.Value.ToString("HH:mm") : "待命");
            _tray.Text = Config.AppName + " · " + next;
        }
        catch { }
    }

    // ── 设置 ────────────────────────────────────────────────────────────────
    void OpenSettings()
    {
        var dlg = new SettingsWindow(_cfg) { Owner = this };
        dlg.ShowDialog();
        if (dlg.Saved)
        {
            _nextCheck = DateTime.Now.AddHours(_cfg.IntervalHours);
            UpdateStatusLabels();
            UpdateStats();
            UpdateTrayText();
            AddLog(string.Format("\x02设置已保存：{0}",
                _cfg.Cookie.Length > 0
                    ? string.Format("每 {0} 小时自动检查", _cfg.IntervalHours)
                    : "凭证未配置，自动检查会跳过"));
        }
    }

    // ── 托盘 ────────────────────────────────────────────────────────────────
    void InitTray()
    {
        _tray = new WForms.NotifyIcon();
        _tray.Icon = GetAppIcon();
        _tray.Text = Config.AppName;
        _tray.Visible = true;

        // 1x1 透明辅助窗口：托盘菜单需要"活动窗口"才能维持显示并跟随外部点击关闭
        _menuHost = new Window
        {
            Width = 1, Height = 1,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -32000, Top = -32000,
            Focusable = false,
        };
        _menuHost.Show();
        _trayMenu = BuildTrayMenu();
        _trayMenu.Closed += delegate { _menuHost.Hide(); };

        _tray.MouseClick += delegate(object s, WForms.MouseEventArgs e)
        {
            if (e.Button == WForms.MouseButtons.Left) ShowFromTray();
            else if (e.Button == WForms.MouseButtons.Right) OpenTrayMenu();
        };
        _tray.BalloonTipClicked += delegate { ShowFromTray(); };
    }

    void OpenTrayMenu()
    {
        _miAutoStart.Header = Autostart.Enabled() ? "开机自启：开" : "开机自启：关";
        _menuHost.Show();
        _menuHost.Activate();
        _trayMenu.PlacementTarget = _menuHost;
        _trayMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        _trayMenu.IsOpen = true;
    }

    ContextMenu BuildTrayMenu()
    {
        var menu = new ContextMenu
        {
            Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            FontFamily = new FontFamily("Microsoft YaHei UI"),
            FontSize = 12,
            Foreground = Ui.ColorBrush("#E2E8F0"),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
        };
        var menuTpl = new ControlTemplate(typeof(ContextMenu));
        var mbd = new FrameworkElementFactory(typeof(Border), "mbd");
        mbd.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(0xF5, 0x11, 0x1A, 0x2E)));
        mbd.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(0x26, 255, 255, 255)));
        mbd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        mbd.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        mbd.SetValue(Border.PaddingProperty, new Thickness(6));
        mbd.SetValue(Border.EffectProperty, new DropShadowEffect
        {
            BlurRadius = 24, ShadowDepth = 4, Opacity = 0.45, Color = Colors.Black,
        });
        mbd.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        menuTpl.VisualTree = mbd;
        menu.Template = menuTpl;

        _miCheck = MakeMenuItem("立即检查", delegate { Dispatcher.BeginInvoke(new Action(ForceCheck)); });
        menu.Items.Add(_miCheck);
        menu.Items.Add(MakeMenuItem("显示主界面", delegate { ShowFromTray(); }));
        _miAutoStart = MakeMenuItem("开机自启", delegate
        {
            bool on = !Autostart.Enabled();
            Autostart.Set(on);
            _miAutoStart.Header = on ? "开机自启：开" : "开机自启：关";
        });
        menu.Items.Add(_miAutoStart);
        menu.Items.Add(MakeSeparator());
        menu.Items.Add(MakeMenuItem("退出", delegate { ReallyQuit(); }, true));
        return menu;
    }

    System.Windows.Controls.MenuItem MakeMenuItem(string text, Action onClick, bool danger = false)
    {
        var mi = new System.Windows.Controls.MenuItem { Header = text };
        var tpl = new ControlTemplate(typeof(MenuItem));
        var ib = new FrameworkElementFactory(typeof(Border), "ib");
        ib.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        ib.SetValue(Border.PaddingProperty, new Thickness(12, 7, 26, 7));
        ib.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        // MenuItem 是 HeaderedContentControl：文字在 Header，默认绑 Content 会得到空条目
        cp.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        ib.AppendChild(cp);
        tpl.VisualTree = ib;
        var hi = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
        hi.Setters.Add(new Setter(Border.BackgroundProperty, danger
            ? new SolidColorBrush(Color.FromArgb(0x2E, 0xEF, 0x44, 0x44))
            : new SolidColorBrush(Color.FromArgb(0x1A, 255, 255, 255)), "ib"));
        tpl.Triggers.Add(hi);
        if (danger)
        {
            var hfg = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            hfg.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Config.FromHex("#FCA5A5"))));
            tpl.Triggers.Add(hfg);
        }
        var dis = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        dis.Setters.Add(new Setter(Control.OpacityProperty, 0.35));
        tpl.Triggers.Add(dis);
        mi.Template = tpl;
        mi.Background = Brushes.Transparent;
        mi.Click += delegate { onClick(); };
        return mi;
    }

    Separator MakeSeparator()
    {
        return new Separator
        {
            Margin = new Thickness(8, 5, 8, 5),
            Background = new SolidColorBrush(Color.FromArgb(0x1E, 255, 255, 255)),
        };
    }

    void Toast(string title, string body)
    {
        try
        {
            _tray.BalloonTipTitle = title;
            _tray.BalloonTipText = body;
            _tray.BalloonTipIcon = WForms.ToolTipIcon.None;
            _tray.ShowBalloonTip(8000);
        }
        catch (Exception e) { Config.LogError("托盘通知失败: " + e.Message); }
    }

    void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    void HideToTray()
    {
        Hide();
        if (!_hideTipShown)
        {
            _hideTipShown = true;
            Toast("喜加一助手在后台运行", string.Format("每 {0} 小时自动检查限时免费游戏，领到会通知你。", _cfg.IntervalHours));
        }
    }

    void ReallyQuit()
    {
        _quit = true;
        _store.Save();
        if (_tray != null) _tray.Visible = false;
        Close();
        Application.Current.Shutdown();
    }

    void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_quit)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }
        if (_tray != null) _tray.Dispose();
    }

    // ── 图标 ────────────────────────────────────────────────────────────────
    ImageSource GetAppIconSource()
    {
        var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
            GetAppIcon().Handle, Int32Rect.Empty,
            System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        src.Freeze();
        return src;
    }

    // Lucide 风格礼物盒，按目标像素尺寸直接矢量重绘（4x 超采样缩回）
    System.Drawing.Icon RenderIcon(int size)
    {
        int S = size * 4;
        using (var big = new System.Drawing.Bitmap(S, S))
        {
            using (var g = System.Drawing.Graphics.FromImage(big))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float k = S / 24f;
                var boxRect = new System.Drawing.RectangleF(1f * k, 1f * k, 22f * k, 22f * k);
                using (var path = RoundedRect(boxRect, 7.875f * k))
                using (var grad = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new System.Drawing.RectangleF(0, 0, S, S),
                    System.Drawing.Color.FromArgb(0xF4, 0x3F, 0x5E),
                    System.Drawing.Color.FromArgb(0xFB, 0x92, 0x3C), 45f))
                {
                    g.FillPath(grad, path);
                }
                using (var pen = new System.Drawing.Pen(System.Drawing.Color.White, 2f * k))
                {
                    pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;

                    using (var band = RoundedRect(new System.Drawing.RectangleF(3f * k, 8f * k, 18f * k, 4f * k), 1f * k))
                        g.DrawPath(pen, band);
                    g.DrawLine(pen, 12f * k, 8f * k, 12f * k, 21f * k);
                    using (var body = new System.Drawing.Drawing2D.GraphicsPath())
                    {
                        body.StartFigure();
                        body.AddLine(19f * k, 12f * k, 19f * k, 19f * k);
                        body.AddArc(15f * k, 17f * k, 4f * k, 4f * k, 0, 90);
                        body.AddLine(17f * k, 21f * k, 7f * k, 21f * k);
                        body.AddArc(5f * k, 17f * k, 4f * k, 4f * k, 90, 90);
                        body.AddLine(5f * k, 19f * k, 5f * k, 12f * k);
                        g.DrawPath(pen, body);
                    }
                    g.DrawEllipse(pen, 5f * k, 3f * k, 5f * k, 5f * k);
                    g.DrawEllipse(pen, 14f * k, 3f * k, 5f * k, 5f * k);
                    g.DrawLines(pen, QuadPts(7.5f, 3f, 8.6f, 6.9f, 12f, 8f, k, 14));
                    g.DrawLines(pen, QuadPts(16.5f, 3f, 15.4f, 6.9f, 12f, 8f, k, 14));
                }
            }
            using (var small = new System.Drawing.Bitmap(size, size))
            {
                using (var g2 = System.Drawing.Graphics.FromImage(small))
                {
                    g2.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g2.DrawImage(big, 0, 0, size, size);
                }
                return System.Drawing.Icon.FromHandle(small.GetHicon());
            }
        }
    }

    static System.Drawing.PointF[] QuadPts(float x0, float y0, float cx, float cy, float x1, float y1, float k, int n)
    {
        var pts = new System.Drawing.PointF[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, mt = 1 - t;
            pts[i] = new System.Drawing.PointF(
                (mt * mt * x0 + 2 * mt * t * cx + t * t * x1) * k,
                (mt * mt * y0 + 2 * mt * t * cy + t * t * y1) * k);
        }
        return pts;
    }

    static System.Drawing.Drawing2D.GraphicsPath RoundedRect(System.Drawing.RectangleF r, float rad)
    {
        var p = new System.Drawing.Drawing2D.GraphicsPath();
        float d = rad * 2f;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    System.Drawing.Icon GetAppIcon()
    {
        if (_appIcon != null) return _appIcon;
        int size = WForms.SystemInformation.SmallIconSize.Width;
        if (size < 16) size = 16;
        _appIcon = RenderIcon(size);
        return _appIcon;
    }

    // ── Win11 原生圆角 + 毛玻璃 + 通知归属（AUMID） ──────────────────────────
    void OnSourceInit()
    {
        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;

            // 毛玻璃 + 原生圆角 + AUMID 归属
            Glass.Apply(this, _veil);
            SetProp(hwnd, "System.AppUserModel.ID", Marshal.StringToHGlobalUni(Config.AumId));
            AumIdShortcut.Ensure();
        }
        catch (Exception e) { Config.LogError("初始化失败: " + e.Message); }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetProp(IntPtr hWnd, string lpString, IntPtr hData);
}

// ─────────────────────────────────────────────────────────────────────────────
// 设置窗口
// ─────────────────────────────────────────────────────────────────────────────
class SettingsWindow : Window
{
    static readonly int[] Intervals = { 1, 2, 6, 12, 24 };

    readonly AppConfig _cfg;
    readonly TextBox _cookieBox;
    readonly TextBox _proxyBox;
    readonly CheckBox _autoStart;
    readonly List<Button> _chips = new List<Button>();
    Border _veil;
    int _intervalIdx = 2;

    public bool Saved;

    public SettingsWindow(AppConfig cfg)
    {
        _cfg = cfg;
        for (int i = 0; i < Intervals.Length; i++)
        {
            if (Intervals[i] == cfg.IntervalHours) _intervalIdx = i;
        }

        Title = "设置";
        Width = 470; Height = 496;
        MinWidth = MaxWidth = Width;
        MinHeight = MaxHeight = Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        Background = Brushes.Transparent;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        Foreground = Ui.ColorBrush("#F1F5F9");
        try { Icon = Application.Current.MainWindow.Icon; } catch { }

        var chrome = new System.Windows.Shell.WindowChrome();
        chrome.CaptionHeight = 44;
        chrome.ResizeBorderThickness = new Thickness(4);
        chrome.GlassFrameThickness = new Thickness(-1);
        chrome.CornerRadius = new CornerRadius(0);
        chrome.UseAeroCaptionButtons = false;
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, chrome);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // 标题栏：礼物图标 + 标题 + 关闭
        var title = new Grid();
        var tl = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 0, 0),
        };
        var glyph = Ui.GiftGlyph(20);
        glyph.Margin = new Thickness(0, 0, 8, 0);
        tl.Children.Add(glyph);
        tl.Children.Add(Ui.MakeLabel("设置", 12, Color.FromRgb(0xCB, 0xD5, 0xE1), true));
        title.Children.Add(tl);
        var bClose = Ui.MakeCaptionButton("✕");
        bClose.Click += delegate { Close(); };
        bClose.HorizontalAlignment = HorizontalAlignment.Right;
        bClose.VerticalAlignment = VerticalAlignment.Center;
        bClose.Margin = new Thickness(0, 0, 8, 0);
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(bClose, true);
        title.Children.Add(bClose);
        Grid.SetRow(title, 0);
        root.Children.Add(title);

        var content = new StackPanel { Margin = new Thickness(18, 6, 18, 16) };

        // ── 卡1：Steam 凭证 ──
        var card1 = MakeCard();
        var cp1 = (StackPanel)card1.Child;
        cp1.Children.Add(CardTitle("Steam 登录凭证",
            "浏览器登录 store.steampowered.com → F12 → 应用 → Cookie，复制 steamLoginSecure 的值。约 24 小时有效，失效后应用会弹提醒。"));
        _cookieBox = DarkBox(58, true);
        _cookieBox.Text = cfg.Cookie;
        _cookieBox.Margin = new Thickness(0, 10, 0, 0);
        cp1.Children.Add(_cookieBox);
        content.Children.Add(card1);

        // ── 卡2：自动检查 ──
        var card2 = MakeCard();
        card2.Margin = new Thickness(0, 10, 0, 0);
        var cp2 = (StackPanel)card2.Child;
        cp2.Children.Add(Row(CardCaption("检查间隔"), BuildChips()));
        _autoStart = MakeToggle();
        var autoRow = Row(CardCaption("开机自启"), _autoStart);
        autoRow.Margin = new Thickness(0, 14, 0, 0);
        cp2.Children.Add(autoRow);
        content.Children.Add(card2);

        // ── 卡3：网络 ──
        var card3 = MakeCard();
        card3.Margin = new Thickness(0, 10, 0, 0);
        var cp3 = (StackPanel)card3.Child;
        cp3.Children.Add(CardTitle("网络代理（可选）",
            "留空 = 直连；直连不通时填代理软件的地址，如 http://127.0.0.1:7890"));
        _proxyBox = DarkBox(32, false);
        _proxyBox.Text = cfg.Proxy;
        _proxyBox.Margin = new Thickness(0, 10, 0, 0);
        cp3.Children.Add(_proxyBox);
        content.Children.Add(card3);

        // ── 按钮行 ──
        var btnRow = new Grid { Margin = new Thickness(0, 14, 0, 0) };
        btnRow.ColumnDefinitions.Add(new ColumnDefinition());
        btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        btnRow.ColumnDefinitions.Add(new ColumnDefinition());
        var bSave = Ui.MakeButton("保存",
            Ui.Grad("#F43F5E", "#E11D48"), Ui.Grad("#FB7185", "#F43F5E"), Ui.Grad("#E11D48", "#BE123C"),
            Ui.ColorBrush("#FFFFFF"), double.NaN, 42, 13, 13);
        bSave.Click += delegate { SaveAndClose(); };
        Grid.SetColumn(bSave, 0);
        btnRow.Children.Add(bSave);
        var bCancel = Ui.MakeButton("取消",
            Ui.GhostBrush("#334155"), Ui.GhostBrush("#475569"), Ui.GhostBrush("#1E293B"),
            Ui.ColorBrush("#E2E8F0"), double.NaN, 42, 13, 13);
        bCancel.Click += delegate { Close(); };
        Grid.SetColumn(bCancel, 2);
        btnRow.Children.Add(bCancel);
        content.Children.Add(btnRow);

        // 深色纱 + 毛玻璃
        Grid.SetRow(content, 1);
        root.Children.Add(content);
        _veil = new Border { Background = MakeVeil() };
        _veil.Child = root;
        Content = _veil;

        SourceInitialized += delegate { Glass.Apply(this, _veil); };
    }

    void SaveAndClose()
    {
        _cfg.Cookie = _cookieBox.Text.Trim();
        _cfg.Proxy = _proxyBox.Text.Trim();
        _cfg.IntervalHours = Intervals[_intervalIdx];
        _cfg.Save();
        try { Autostart.Set(_autoStart.IsChecked == true); }
        catch { }
        Saved = true;
        Close();
    }

    // ── 控件工厂 ────────────────────────────────────────────────────────────
    Border MakeCard()
    {
        var card = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x0D, 255, 255, 255)),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 12, 14, 14),
        };
        card.Child = new StackPanel();
        return card;
    }

    UIElement CardTitle(string title, string desc)
    {
        var p = new StackPanel();
        var t = Ui.MakeLabel(title, 11.5, Color.FromRgb(0xE2, 0xE8, 0xF0), true);
        t.HorizontalAlignment = HorizontalAlignment.Left;
        p.Children.Add(t);
        var d = Ui.MakeLabel(desc, 9.5, Color.FromRgb(0x8A, 0x98, 0xAD), false);
        d.HorizontalAlignment = HorizontalAlignment.Left;
        d.TextAlignment = TextAlignment.Left;
        d.TextWrapping = TextWrapping.Wrap;
        d.Margin = new Thickness(0, 4, 0, 0);
        p.Children.Add(d);
        return p;
    }

    TextBlock CardCaption(string text)
    {
        var t = Ui.MakeLabel(text, 11.5, Color.FromRgb(0xCB, 0xD5, 0xE1), true);
        t.VerticalAlignment = VerticalAlignment.Center;
        return t;
    }

    Grid Row(FrameworkElement left, FrameworkElement right)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(left, 0);
        g.Children.Add(left);
        right.HorizontalAlignment = HorizontalAlignment.Right;
        right.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(right, 1);
        g.Children.Add(right);
        return g;
    }

    FrameworkElement BuildChips()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < Intervals.Length; i++)
        {
            int idx = i;
            var chip = Ui.MakeButton("",
                Ui.GhostBrush("#334155"), Ui.GhostBrush("#475569"), Ui.GhostBrush("#1E293B"),
                Ui.ColorBrush("#CBD5E1"), double.NaN, 30, 15, 11);
            chip.Content = new TextBlock
            {
                Text = Intervals[i] + " 小时",
                Margin = new Thickness(12, 0, 12, 0),
            };
            chip.Click += delegate { _intervalIdx = idx; RefreshChips(); };
            _chips.Add(chip);
            panel.Children.Add(chip);
        }
        RefreshChips();
        return panel;
    }

    void RefreshChips()
    {
        for (int i = 0; i < _chips.Count; i++)
        {
            bool sel = i == _intervalIdx;
            _chips[i].Background = sel ? Ui.Grad("#F43F5E", "#E11D48") : Ui.GhostBrush("#334155");
            _chips[i].Foreground = sel ? Ui.ColorBrush("#FFFFFF") : Ui.ColorBrush("#94A3B8");
        }
    }

    // 胶囊开关：track 圆角胶囊 + 圆形滑块，选中滑块右移、轨道变玫瑰渐变
    CheckBox MakeToggle()
    {
        var cb = new CheckBox
        {
            IsChecked = Autostart.Enabled(),
            Cursor = Cursors.Hand,
            FocusVisualStyle = null,
        };
        var tpl = new ControlTemplate(typeof(CheckBox));
        var grid = new FrameworkElementFactory(typeof(Grid));
        grid.SetValue(FrameworkElement.WidthProperty, 46.0);
        grid.SetValue(FrameworkElement.HeightProperty, 26.0);
        var track = new FrameworkElementFactory(typeof(Border), "track");
        track.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
        track.SetValue(Border.BackgroundProperty, Ui.GhostBrush("#475569"));
        var knob = new FrameworkElementFactory(typeof(Border), "knob");
        knob.SetValue(FrameworkElement.WidthProperty, 20.0);
        knob.SetValue(FrameworkElement.HeightProperty, 20.0);
        knob.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        knob.SetValue(Border.BackgroundProperty, new SolidColorBrush(Config.FromHex("#CBD5E1")));
        knob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        knob.SetValue(FrameworkElement.MarginProperty, new Thickness(3, 3, 3, 3));
        grid.AppendChild(track);
        grid.AppendChild(knob);
        tpl.VisualTree = grid;
        var on = new Trigger { Property = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, Value = true };
        on.Setters.Add(new Setter(Border.BackgroundProperty, Ui.Grad("#F43F5E", "#E11D48"), "track"));
        on.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(23, 3, 3, 3), "knob"));
        on.Setters.Add(new Setter(Border.BackgroundProperty, Brushes.White, "knob"));
        tpl.Triggers.Add(on);
        cb.Template = tpl;
        return cb;
    }

    // 深色圆角输入框：聚焦时玫瑰色描边；cookie 框隐藏丑滚动条（滚轮仍可滚）
    TextBox DarkBox(double height, bool wrap)
    {
        var tb = new TextBox
        {
            Height = height,
            Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x16, 0x2A)),
            Foreground = Ui.ColorBrush("#E2E8F0"),
            BorderBrush = Ui.GhostBrush("#475569"),
            BorderThickness = new Thickness(1),
            CaretBrush = Brushes.White,
            Padding = new Thickness(10, 6, 10, 6),
            FontSize = 10.5,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            AcceptsReturn = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        var tpl = new ControlTemplate(typeof(TextBox));
        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(TextBox.BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(TextBox.BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(TextBox.BorderThicknessProperty));
        var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        bd.AppendChild(host);
        tpl.VisualTree = bd;
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty,
            new SolidColorBrush(Color.FromArgb(0xB0, 0xF4, 0x3F, 0x5E)), "bd"));
        tpl.Triggers.Add(focus);
        tb.Template = tpl;
        return tb;
    }

    Brush MakeVeil()
    {
        var grad = new LinearGradientBrush();
        grad.StartPoint = new Point(0, 0);
        grad.EndPoint = new Point(0, 1);
        grad.GradientStops.Add(new GradientStop(Color.FromArgb(0x99, 0x0A, 0x10, 0x1C), 0));
        grad.GradientStops.Add(new GradientStop(Color.FromArgb(0x8C, 0x16, 0x22, 0x3A), 1));
        return grad;
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// 开机自启（HKCU Run 键）
// ─────────────────────────────────────────────────────────────────────────────
static class Autostart
{
    const string KeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    const string ValueName = "SteamXiJiaYi";

    public static bool Enabled()
    {
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                return k != null && k.GetValue(ValueName) != null;
            }
        }
        catch { return false; }
    }

    public static void Set(bool on)
    {
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(KeyPath, true))
            {
                if (k == null) return;
                if (on)
                {
                    string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                    k.SetValue(ValueName, "\"" + exe + "\"");
                }
                else k.DeleteValue(ValueName, false);
            }
        }
        catch (Exception e) { Config.LogError("设置开机自启失败: " + e.Message); }
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// AUMID：在开始菜单创建带 System.AppUserModel.ID 的快捷方式，
// 让 Toast 通知正确显示应用名"喜加一助手"并可被系统设置管理
// ─────────────────────────────────────────────────────────────────────────────
static class AumIdShortcut
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLinkCOM { }

    [ComVisible(true), ComImport, Guid("000214F9-0000-0000-C000-000000000046"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([Out] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList([Out] out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComVisible(true), ComImport, Guid("0000010B-0000-0000-C000-000000000046"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }

    [ComVisible(true), ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out uint cProps);
        void GetAt(uint iProp, out PROPERTYKEY pkey);
        void GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        void SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);
        void Commit();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Explicit)]
    struct PROPVARIANT
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr pwszVal;
    }

    public static void Ensure()
    {
        try
        {
            string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (string.IsNullOrEmpty(exePath)) return;
            string dir = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.StartMenu), "Programs");
            string lnk = Path.Combine(dir, "喜加一助手.lnk");

            var link = (IShellLinkW)new ShellLinkCOM();
            link.SetPath(exePath);
            link.SetWorkingDirectory(Path.GetDirectoryName(exePath));
            link.SetDescription("喜加一助手 - Steam 限时免费自动领取");
            link.SetIconLocation(exePath, 0);   // 显式用 exe 内嵌图标，避免缓存断链后空白

            var store = (IPropertyStore)link;
            var key = new PROPERTYKEY
            {
                fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), // System.AppUserModel.ID
                pid = 5,
            };
            var pv = new PROPVARIANT();
            pv.vt = 31; // VT_LPWSTR
            pv.pwszVal = Marshal.StringToCoTaskMemUni(Config.AumId);
            store.SetValue(ref key, ref pv);
            store.Commit();
            CoTaskMemFree(pv.pwszVal);

            var file = (IPersistFile)link;
            file.Save(lnk, true);
        }
        catch (Exception e) { Config.LogError("AUMID快捷方式创建失败: " + e.Message); }
    }

    [DllImport("ole32.dll")]
    static extern void CoTaskMemFree(IntPtr pv);
}
