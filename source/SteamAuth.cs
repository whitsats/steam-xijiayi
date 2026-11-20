using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

internal static class SteamAuth
{
    private static readonly string TokenFile = Path.Combine(Config.DataDir, "steam-refresh.dat");
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    public static bool HasRefreshToken() { return File.Exists(TokenFile); }

    private static Process StartHelper(string mode, string proxy, string token, string platform = "mobile", string account = "", string password = "")
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        var p = new Process();
        p.StartInfo = new ProcessStartInfo {
            FileName = Path.Combine(dir, "node.exe"),
            Arguments = "\"" + Path.Combine(dir, "auth-helper", "main.js") + "\"",
            WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        p.StartInfo.EnvironmentVariables["DEBUG"] = "";
        p.Start();
        WriteMessage(p, new Dictionary<string, object> { {"mode",mode}, {"proxy",proxy ?? ""}, {"token",token ?? ""}, {"platform",platform}, {"account",account}, {"password",password} });
        if (mode != "password") p.StandardInput.Close();
        return p;
    }

    private static void WriteMessage(Process process, Dictionary<string, object> value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(Json.Serialize(value) + "\n");
        try { process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length); process.StandardInput.BaseStream.Flush(); }
        finally { Array.Clear(bytes, 0, bytes.Length); }
    }

    private static Dictionary<string, object> Parse(string line)
    {
        return Json.DeserializeObject(line) as Dictionary<string, object> ?? new Dictionary<string, object>();
    }
    private static string Get(Dictionary<string, object> obj, string key)
    { object v; return obj.TryGetValue(key, out v) && v != null ? v.ToString() : ""; }

    public static async Task<string> RefreshCookie(string proxy)
    {
        byte[] clear = ProtectedData.Unprotect(File.ReadAllBytes(TokenFile), null, DataProtectionScope.CurrentUser);
        string token = Encoding.UTF8.GetString(clear);
        Array.Clear(clear, 0, clear.Length);
        string platform = "mobile";
        if (token.StartsWith("{")) { var saved = Parse(token); platform = Get(saved,"platform"); token = Get(saved,"token"); }
        using (Process p = StartHelper("refresh", proxy, token, platform))
        {
            token = null;
            Task<string> read = p.StandardOutput.ReadLineAsync();
            if (await Task.WhenAny(read, Task.Delay(45000)) != read) { try { p.Kill(); } catch {} throw new Exception("timeout"); }
            string line = await read;
            if (line == null) throw new Exception("authentication failed");
            var obj = Parse(line);
            if (Get(obj, "type") != "cookie" || Get(obj, "value").Length == 0) throw new Exception("authentication failed");
            return Get(obj, "value");
        }
    }

    private static void SaveToken(Dictionary<string, object> msg)
    {
        string token = Get(msg,"token"); if (token.Length == 0) throw new Exception();
        string serialized = Json.Serialize(new Dictionary<string,object> {{"token",token},{"platform",Get(msg,"platform")}});
        byte[] secret = Encoding.UTF8.GetBytes(serialized);
        byte[] encrypted = ProtectedData.Protect(secret, null, DataProtectionScope.CurrentUser);
        Array.Clear(secret, 0, secret.Length); Directory.CreateDirectory(Config.DataDir);
        string temp = TokenFile + ".tmp"; File.WriteAllBytes(temp, encrypted);
        if (File.Exists(TokenFile)) File.Replace(temp, TokenFile, null); else File.Move(temp, TokenFile);
    }

    public static void Login(Window owner, string proxy, Action<bool> completed)
    {
        var window = new Window { Title = "Steam 扫码登录", Width = 380, Height = 430,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            ResizeMode = ResizeMode.NoResize, Background = System.Windows.Media.Brushes.White };
        var panel = new StackPanel { Margin = new Thickness(20) };
        var label = new TextBlock { Text = "正在连接 Steam…", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,12) };
        var image = new Image { Width = 280, Height = 280 };
        panel.Children.Add(label); panel.Children.Add(image); window.Content = panel;
        Process process = null;
        bool success = false;
        window.Closed += (s,e) => { if (process != null) { try { if (!process.HasExited) process.Kill(); } catch {} process.Dispose(); } completed(success); };
        window.Loaded += async (s,e) => {
            try {
                process = StartHelper("login", proxy, "");
                string line;
                while ((line = await process.StandardOutput.ReadLineAsync()) != null) {
                    var msg = Parse(line);
                    switch (Get(msg, "type")) {
                        case "qr":
                            var bytes = Convert.FromBase64String(Get(msg,"image"));
                            var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.StreamSource = new MemoryStream(bytes); bitmap.EndInit(); image.Source = bitmap;
                            label.Text = "使用 Steam 手机 App 扫码并确认登录"; break;
                        case "scanned": label.Text = "已扫码，请在手机上确认登录"; break;
                        case "authenticated":
                            SaveToken(msg);
                            success = true; window.Close(); return;
                        case "error": label.Text = Get(msg,"message"); break;
                    }
                }
                if (!success && window.IsVisible && label.Text.Contains("正在连接")) label.Text = "连接失败，请检查网络和代理";
            } catch { if (window.IsVisible) label.Text = "登录失败，请检查网络和代理后重试"; }
        };
        window.ShowDialog();
    }

    public static void PasswordLogin(Window owner, string proxy, Action<bool> completed)
    {
        var w = new Window { Title="Steam 账号登录", Width=440, Height=360, Owner=owner,
            WindowStartupLocation=WindowStartupLocation.CenterOwner, ResizeMode=ResizeMode.NoResize };
        var panel = new StackPanel { Margin=new Thickness(20) };
        panel.Children.Add(new TextBlock { Text="Steam 账号名（不是个人昵称）" });
        var account = new TextBox { Margin=new Thickness(0,4,0,10), Height=28 }; panel.Children.Add(account);
        panel.Children.Add(new TextBlock { Text="密码（不会保存）" });
        var password = new PasswordBox { Margin=new Thickness(0,4,0,10), Height=28 }; panel.Children.Add(password);
        var status = new TextBlock {Text="首次登录可能需要 Steam 邮箱验证码。", TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,0,0,6)}; panel.Children.Add(status);
        var code = new PasswordBox { Height=28, IsEnabled=false }; panel.Children.Add(code);
        var guardButton = new Button {Content="提交验证码",Height=28,Margin=new Thickness(0,6,0,5),IsEnabled=false}; panel.Children.Add(guardButton);
        var login = new Button {Content="登录",Height=32}; panel.Children.Add(login); w.Content=panel;
        Process process=null; bool success=false;
        w.Closed += (s,e) => { password.Clear(); code.Clear(); if(process!=null) { try { if(!process.HasExited) process.Kill(); } catch {} process.Dispose(); } completed(success); };
        guardButton.Click += (s,e) => {
            try { string value=code.Password.Trim(); code.Clear(); if(value.Length==0) return;
                WriteMessage(process, new Dictionary<string,object>{{"mode","guard"},{"code",value}}); value=null; status.Text="正在验证…";
            } catch { status.Text="验证会话已结束，请重新登录"; }
        };
        login.Click += async (s,e) => {
            if(account.Text.Trim().Length==0 || password.Password.Length==0) { status.Text="请输入账号名和密码"; return; }
            login.IsEnabled=false; account.IsEnabled=false; status.Text="正在连接 Steam…";
            try {
                string value=password.Password; password.Clear();
                process=StartHelper("password",proxy,"","web",account.Text.Trim(),value); value=null;
                string line;
                while ((line=await process.StandardOutput.ReadLineAsync()) != null) {
                    var msg=Parse(line);
                    switch(Get(msg,"type")) {
                        case "guard": status.Text=Get(msg,"message"); code.IsEnabled=Get(msg,"code").Equals("true",StringComparison.OrdinalIgnoreCase); guardButton.IsEnabled=code.IsEnabled; break;
                        case "guard_error": status.Text=Get(msg,"message"); break;
                        case "guard_submitted": status.Text="验证已提交，等待 Steam 确认…"; break;
                        case "waiting": status.Text="等待 Steam 确认…"; break;
                        case "authenticated": SaveToken(msg); success=true; w.Close(); return;
                        case "error": status.Text=Get(msg,"message"); break;
                    }
                }
                if(!success && w.IsVisible) { login.IsEnabled=true; account.IsEnabled=true; }
            } catch { if(w.IsVisible) { status.Text="登录失败，请检查网络和代理后重试"; login.IsEnabled=true; account.IsEnabled=true; } }
        };
        w.ShowDialog();
    }
}
