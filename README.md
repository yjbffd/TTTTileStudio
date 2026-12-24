# TTTTile Studio

Windows 开始菜单磁贴美化工具，配合 [ExplorerPatcher](https://github.com/valinet/ExplorerPatcher) 使用。

> 草稿：截图待补充，功能介绍请按实际确认。

## 功能

- 磁贴管理：小（71×71）、中（150×150）、宽（310×150）、大（310×310）四种尺寸
- 静态图片磁贴与切图：把一张图切分到多块磁贴上拼接显示
- 动态磁贴与幻灯片：按文件夹轮播图片，支持分组与播放编排
- 自定义启动目标：程序、Steam 游戏、网址，可设置管理员运行
- 磁贴内容 XML 编辑
- 深色 / 浅色 / 跟随系统主题，托盘图标

## 安装

从 [Releases](https://github.com/yjbffd/TTTTileStudio/releases) 下载
`TTTTileStudio-Setup.exe` 安装，可自行选择安装目录。

需要 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)。

## 从源码构建

需要 .NET 8 SDK 和 Windows 10 1809（17763）或更高版本。

```bat
build.bat          :: Debug 构建
build.bat publish  :: Release 发布
```

构建前请先准备 `assets/sdk/` 下的 Windows SDK 打包工具
（不随仓库分发，见 [assets/sdk/README.md](assets/sdk/README.md)）。
自签名证书由程序在用户电脑上运行时现生成，不需要预先准备。

磁贴启动器 `assets/Tile.exe` 的源码在 `tools/TileLauncher.cs`，
运行 `tools/build_tile.bat` 可重新编译。

## 目录结构

```text
src/            WinUI 3 源码（C# / XAML）
tools/          磁贴启动器源码与编译脚本
assets/         图标、占位图及本地打包工具
default_data/   默认配置
build.bat       构建脚本
```

## 许可证

[MIT](LICENSE)
