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

internal static class EpicClient
{
    private static readonly string TokenFile = Path.Combine(Config.DataDir, "epic-refresh.dat");
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    private const string LoginUrl = "https://www.epicgames.com/id/login?redirectUrl=https%3A%2F%2Fwww.epicgames.com%2Fid%2Fapi%2Fredirect%3FclientId%3D34a02cf8f4414e29b15921876da36f9a%26responseType%3Dcode";
    public static bool HasToken() { return File.Exists(TokenFile); }
    public static void OpenStore() { Process.Start(new ProcessStartInfo("https://store.epicgames.com/zh-CN/free-games") { UseShellExecute = true }); }
    private static void Save(string value) {
        byte[] clear = Encoding.UTF8.GetBytes(value);
        byte[] protectedBytes = ProtectedData.Protect(clear, null, DataProtectionScope.CurrentUser);
        Array.Clear(clear,0,clear.Length); Directory.CreateDirectory(Config.DataDir);
        string temp = TokenFile + ".tmp"; File.WriteAllBytes(temp, protectedBytes);
        if (File.Exists(TokenFile)) File.Replace(temp, TokenFile, null); else File.Move(temp, TokenFile);
    }
    private static string Load() {
        byte[] bytes = ProtectedData.Unprotect(File.ReadAllBytes(TokenFile), null, DataProtectionScope.CurrentUser);
        string token = Encoding.UTF8.GetString(bytes); Array.Clear(bytes,0,bytes.Length); return token;
    }
    private static string Get(Dictionary<string, object> x, string key) { object v; return x.TryGetValue(key,out v) && v != null ? v.ToString() : ""; }
    private static async Task<bool> Run(string mode, string proxy, string code, IProgress<string> log) {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        using (var p = new Process()) {
            p.StartInfo = new ProcessStartInfo { FileName=Path.Combine(dir,"node.exe"), Arguments="\""+Path.Combine(dir,"auth-helper","epic.js")+"\"", WorkingDirectory=dir, UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8 };
            p.Start();
            p.StandardInput.WriteLine(Json.Serialize(new Dictionary<string,object> {{"mode",mode},{"proxy",proxy ?? ""},{"code",code ?? ""},{"token",mode=="check" ? Load() : ""}}));
            p.StandardInput.Close();
            bool done=false; DateTime deadline = DateTime.UtcNow.AddMinutes(3);
            while (DateTime.UtcNow < deadline) {
                var read = p.StandardOutput.ReadLineAsync();
                if (await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(45))) != read) break;
                string line = await read; if (line == null) break;
                var msg = Json.DeserializeObject(line) as Dictionary<string, object>; if (msg == null) continue;
                string type=Get(msg,"type");
                if (type=="session") Save(Get(msg,"value"));
                else if (type=="log") log.Report(Get(msg,"message"));
                else if (type=="error") log.Report("\u0002"+Get(msg,"message"));
                else if (type=="done") { done=true; break; }
            }
            if (!p.HasExited) { try { p.Kill(); } catch {} }
            return done;
        }
    }
    public static async Task Check(string proxy, IProgress<string> log) {
        if (!HasToken()) { log.Report("Epic 尚未登录，可在设置中授权检查限免"); return; }
        try { if (!await Run("check",proxy,"",log)) log.Report("\u0002Epic 检查未完成，请检查网络或重新授权"); }
        catch { log.Report("\u0002Epic 检查失败，请检查网络或重新授权"); }
    }
    public static void Login(Window owner, string proxy) {
        var w = new Window {Title="Epic 授权登录",Width=500,Height=270,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=owner,ResizeMode=ResizeMode.NoResize};
        var panel = new StackPanel {Margin=new Thickness(20)};
        panel.Children.Add(new TextBlock {Text="1. 打开 Epic 官方登录页并登录。\n2. 页面显示授权信息后，将 authorizationCode 的值（或整段 JSON）粘贴到下方。",TextWrapping=TextWrapping.Wrap});
        var open = new Button {Content="打开 Epic 官方授权页",Margin=new Thickness(0,10,0,8),Height=30};
        open.Click += (s,e) => Process.Start(new ProcessStartInfo(LoginUrl) {UseShellExecute=true}); panel.Children.Add(open);
        var code = new PasswordBox {Height=30}; panel.Children.Add(code);
        var status = new TextBlock {Margin=new Thickness(0,6,0,6)}; panel.Children.Add(status);
        var save = new Button {Content="完成授权",Height=30}; panel.Children.Add(save); w.Content=panel;
        save.Click += async (s,e) => {
            string value=code.Password; code.Clear(); save.IsEnabled=false; status.Text="正在连接 Epic…";
            try { bool ok=await Run("login",proxy,value,new Progress<string>(m=>status.Text=m)); value=null;
                if (ok) { MessageBox.Show(w,"Epic 授权已保存，之后会自动检查。","登录成功"); w.Close(); }
                else { status.Text="授权未完成，请重新获取授权码"; save.IsEnabled=true; }
            } catch { value=null; status.Text="授权失败，请检查网络或重新获取授权码"; save.IsEnabled=true; }
        };
        w.ShowDialog();
    }
}
