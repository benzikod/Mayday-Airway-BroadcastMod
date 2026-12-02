# Broadcast

给《Mayday Airways》Steam 正式版添加文字广播。在多人房间关闭菜单，按 **Enter** 打开输入框，再按 **Enter** 发送或按 **Esc** 取消。消息通过游戏原生公告横幅显示。

## 安装

下载 [Releases](https://github.com/benzikod/Mayday-Airway-BroadcastMod/releases/latest) 中的 `MaydayBroadcast-*-SharedLoader-x64.zip`，退出游戏后将 ZIP 内容解压到 `MaydayAirways.exe` 所在目录，再从 Steam 启动。支持 Windows x64 正式版，不支持 Demo。房主和想发消息的客机需要安装；只看消息的客机不需要安装。可与 [MorePlayer](https://github.com/benzikod/Mayday-Airway-MorePlayerMod/releases/latest) 一起使用，无需 BepInEx。

## 从源码构建

需要 Windows、.NET SDK 和 .NET Framework 4.8 开发包，以及 Steam 正式版游戏。下列命令在仓库根目录的 PowerShell 中执行，`$game` 改成自己的游戏安装路径。项目直接引用游戏 `MaydayAirways_Data\Managed` 下的程序集，这些程序集不在仓库中。

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Mayday Airways'
dotnet build .\MaydayBroadcast\MaydayBroadcast.csproj -c Release "-p:GameDir=$game"
```

插件产物位于 `MaydayBroadcast\bin\Release\net48\MaydayBroadcast.dll`。已安装共享加载器时，退出游戏后将其放入游戏目录的 `MaydayMods\`。要制作独立安装 ZIP，先从 [Unity Doorstop 4.5.0](https://github.com/NeighTools/UnityDoorstop/releases/tag/v4.5.0) 的 Windows Release 获取 `x64` 目录，然后执行：

```powershell
$doorstop = 'C:\path\to\doorstop\x64'
dotnet build .\MaydayModLoader\MaydayModLoader.csproj -c Release
.\MaydayModLoader\Pack-Mods.ps1 -OutputZip .\MaydayBroadcast-SharedLoader-x64.zip `
    -PluginDll .\MaydayBroadcast\bin\Release\net48\MaydayBroadcast.dll -DoorstopDir $doorstop
```

`MaydayModLoader/` 存放共享加载器与打包脚本。Doorstop 二进制不在源码仓库中；随安装 ZIP 分发的 Doorstop 许可和对应源码见 Release。
