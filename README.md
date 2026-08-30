# 喜加一助手 SteamXiJiaYi

自动领取 Steam 商店限时免费游戏（100% 折扣 / 免费周末）的 Windows 桌面工具。
原生 C#/WPF 实现，用系统自带的 csc.exe 即可编译，**无需安装任何 SDK**
（运行时依赖 .NET Framework 4.8，Win10/11 内置）。

![icon](app.ico)

## 功能

- 托盘常驻（礼物盒图标），启动后自动检查一次，之后按设定间隔（默认 6 小时）自动领取
- 领取成功弹系统 Toast 通知（AUMID 归属"喜加一助手"，开始菜单自动创建带 AppUserModelID 的快捷方式）
- 主窗口：登录状态 / 累计领取 / 上次与下次检查时间 / 实时日志，无边框深色卡片 + Win11 毛玻璃
  （不支持时自动降级 Win10 混合属性 Acrylic，再降级实底渐变）
- 设置窗口：steamLoginSecure 凭证、检查间隔（1/2/6/12/24 小时）、开机自启、网络代理（默认直连）
- 单实例运行；领取记录持久化 `%USERPROFILE%\.steam_xijiayi\claimed.json`

## 领取原理（2026-08 实测可用端点）

1. 搜索页 `search/?maxprice=free&specials=1` 抓候选 appid
2. `api/appdetails` 确认 `price_overview.discount_percent == 100`（纯 F2P 无 price_overview，天然排除）
3. `package_groups` 里找 0 元且 `is_free_license == true` 的 subid
4. `POST /freelicense/addfreelicense/` 领取（老 `/checkout/addfreelicense/{sub}` 已废弃，
   会跳 checkout 子域要求重新登录）
5. `api/appuserdetails` 的 `is_owned` 字段验证入库（仅在已拥有时返回）

## 构建

双击 `build.bat`（或命令行执行），产物 `SteamXiJiaYi.exe` 约 100KB。

> 注意：build.bat 必须保持纯 ASCII，中文注释会在 GBK 控制台下弄乱续行符。
> 修改图标：编辑 `gen_icon.py`（Python + Pillow，图形来自 Lucide "gift"，ISC 协议）后运行，再 build.bat。

## 目录结构

```
SteamXiJiaYi.cs   C# 源码（纯代码 UI，无 XAML；C# 5 语法，适配 in-box 编译器）
build.bat         一键编译脚本
gen_icon.py       图标生成脚本
app.ico           应用图标（16~256 多尺寸）
```

## 部署

与护眼小助手同一约定：`D:\SoftWares\SteamXiJiaYi\` 存放 exe + README.txt，应用从这里常驻运行。
改码流程：改本目录源码 → 托盘退出应用 → build.bat → 新 exe 覆盖过去 → 重启应用 → git 提交。

## 已知坑（改码前必读）

- csc 编译、无 app.config 的 exe 不带目标框架标记，**TLS 1.2 默认不开**（报"未能创建 SSL/TLS
  安全通道"）；Main 里已 `ServicePointManager.SecurityProtocol |= Tls12`
- HttpClient 默认跟随 WinINET 系统代理（代理软件没跑时全部请求失败）；本应用默认 `UseProxy=false`
  直连，需要代理在设置里填
- `CookieContainer` 没有 Remove：同名/同域/同路径 Add 即覆盖
- `appdetails` 的 `filters` 参数会被服务端静默丢弃，必须拉完整 JSON
- C# 5 语法限制：无 `$""` 插值、无 `?.`、无 `out var`
