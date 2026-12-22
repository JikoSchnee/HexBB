# 海斗宝宝助手 · HexBB

Windows x64。首次安装请在 [最新发布](https://github.com/JikoSchnee/HexBB/releases/latest) 下载以 Setup.exe 结尾的安装包。启动时检查正式版，点击左下角版本号可检查更新、查看进度并安装，安装会关闭并重启助手。请先结束游戏。

公开版使用游戏内实时数据，登录客户端的个人资料、历史战绩及依赖登录资料的功能不可用。开黑房间会向队友共享游戏 ID 和直连网络地址，请仅与信任的人组队。

## 发布维护

在干净的 Windows x64 环境中安装 Python 3.11、NuGet CLI、.NET 10 SDK 和 .NET Framework 4.8。首次构建运行 Packaging/publish.ps1。更新 Client/version.txt，提交后推送相应的 vX.Y.Z 标签，或在 Actions 中手动执行 HexBB Windows。只发布递增版本，保留历史资产、固定应用 ID HexBB 和 win 更新通道。发布失败先修复构建再重试，已发布版本的修复使用更高版本号。发布前用之前的安装包检查下载、重启和设置保留。用户数据目录保留原有 HEXGangUp 名称。

