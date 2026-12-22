# 海斗宝宝助手 · HexBB

Windows x64。首次安装请在 [最新发布](https://github.com/JikoSchnee/HexBB/releases/latest) 下载以 Setup.exe 结尾的安装包。启动时检查正式版，点击左下角版本号可检查更新、查看进度并安装，安装会关闭并重启助手。请先结束游戏。

公开版使用游戏内实时数据，登录客户端的个人资料、历史战绩及依赖登录资料的功能不可用。开黑房间会向队友共享游戏 ID 和直连网络地址，请仅与信任的人组队。

## 发布维护

在干净的 Windows x64 环境中安装 Python 3.11、NuGet CLI、.NET 10 SDK 和 .NET Framework 4.8。首次构建运行 Packaging/publish.ps1。更新 Client/version.txt，提交后推送相应的 vX.Y.Z 标签，或在 Actions 中手动执行 HexBB Windows。只发布递增版本，保留历史资产、固定应用 ID HexBB 和 win 更新通道。发布失败先修复构建再重试，已发布版本的修复使用更高版本号。发布前用之前的安装包检查下载、重启和设置保留。用户数据目录保留原有 HEXGangUp 名称。

更新器使用 Releases 的固定 latest/download 地址，不要改回匿名 GitHub API 查询，否则共享 IP 的匿名请求配额用尽后会导致检查更新失败。

## 版本和更新文件

Velopack 最小包版本为 0.0.1。因此仅在 0.0.x 系列中，安装包内部补丁号加一。例如 v0.0.0 对应内部 0.0.1，v0.0.1 对应内部 0.0.2。从 v0.1.0 开始两者相同。只维护 Client/version.txt，勿手动修改更新清单。Windows 的应用列表可能显示内部版本。

请在每次正式发布中保留 releases.win.json 和完整的 nupkg，客户端依靠它们下载更新。首次安装只需下载 HexBB-win-Setup.exe。安装包当前没有代码签名。保护仓库写权限和 GitHub 账号，并在正式分发前配置 Windows 代码签名。

## 许可协议

HexBB 原创内容采用 [MIT + NO CLAUDE（MITNC-1.0）](LICENSE)。该协议限制 Anthropic 及协议指定的关联方使用。第三方组件和素材保留各自的许可。
