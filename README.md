# 喜加一助手 SteamXiJiaYi

常驻 Windows 托盘的 Steam 和 Epic 限免助手。应用会按设置的间隔检查限免，并在托盘菜单中提供手动检查和打开商店的入口。

- Steam 可自动领取符合条件的限免游戏。DLC 仅在确认已拥有本体后尝试领取，领取后会核对账号许可。
- Epic 会检查当前限免和账号已拥有的游戏。待领取的游戏可通过托盘菜单进入 Epic 商店领取。
- 登录刷新凭证使用当前 Windows 用户加密后保存在本机。设置和领取记录保存在 `%USERPROFILE%\.steam_xijiayi`。

## 登录

在设置中选择“Steam 账号登录”，按提示输入 Steam 账号、密码及验证码。应用不会保存密码。

选择“Epic 授权登录”后，在 Epic 授权页登录，将返回的 `authorizationCode` 或整段 JSON 粘贴回应用。

## 构建

需要 64 位 Windows、.NET Framework 4.8、Node.js 24 和 Roslyn C# 编译器。可从 [Microsoft.Net.Compilers.Toolset 4.8.0](https://www.nuget.org/packages/Microsoft.Net.Compilers.Toolset/4.8.0) 解压得到 `tasks\net472\csc.exe`。

```powershell
.\build.ps1 -CompilerPath 'C:\path\to\tasks\net472\csc.exe'
```

脚本把 `SteamXiJiaYi.exe`、`node.exe` 和 `auth-helper` 生成到 `build`，在其中打开 `SteamXiJiaYi.exe` 即可运行。部署时一起复制这三项。
