# 本地打包工具（不进 git）

程序运行时需要把磁贴打成 MSIX 包并签名，因此构建时要把下面这些
Windows SDK 工具放在本目录，它们会被嵌入程序：

- makeappx.exe
- makepri.exe
- signtool.exe
- appxpackaging.dll
- appxsip.dll
- opcservices.dll
- Microsoft.Windows.Build.Appx.AppxPackaging.dll.manifest
- Microsoft.Windows.Build.Appx.AppxSip.dll.manifest
- Microsoft.Windows.Build.Appx.OpcServices.dll.manifest

可从 Windows SDK 安装目录或 NuGet 包
`Microsoft.Windows.SDK.BuildTools` 中取得。

自签名证书由程序在用户电脑上运行时现生成，不需要预先准备。
