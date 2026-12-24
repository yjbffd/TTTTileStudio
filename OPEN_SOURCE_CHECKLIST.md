# 开源前清单（公开前删掉本文件）

## 已处理

- [x] 许可证选定 MIT，已加 `LICENSE`（版权人写的 yjbffd，想改名直接改这一行）
- [x] 安装包不进仓库，单独放在 Release 文件夹，上传到 GitHub Releases
- [x] 自签名证书改为运行时现生成，仓库里没有 cert.pfx / cert.cer
- [x] `assets/Tile.exe` 已补源码 `tools/TileLauncher.cs`，`tools/build_tile.bat` 路径已对齐新结构
- [x] `.gitignore` 挡住编译产物、证书文件和微软 SDK 打包工具
- [x] README 草稿 + CHANGELOG 草稿，Release 说明草稿在 Release 文件夹里

## 公开前再确认

- [ ] 证书复用逻辑：新证书密码是随机生成的但没有保存，下次运行读已有 cert.pfx 时用的还是初始密码，读不出来会重新生成一张。确认这是不是想要的行为，不想每次换证书就把密码存到本地数据目录
- [ ] SDK 工具：`assets/sdk/` 里的微软工具不进 git，本地文件还在；公开前确认 `assets/sdk/README.md` 的获取说明够别人照着补齐
- [ ] 确认 ExplorerPatcher 是不是必需依赖，README 里写清 Windows 版本要求
- [ ] 加截图或演示 GIF，放 `docs/images/` 并在 README 里引用，删掉 README 的“草稿”提示
- [ ] 仓库名和 README 里的 Releases 链接对齐（现在写的是 yjbffd/TTTTileStudio）
- [ ] 删掉本清单文件

## 上传顺序

1. GitHub 建 Private 仓库，不要勾 README / .gitignore / License
2. 本地用 GitHub Desktop 打开 TTTTileStudio 文件夹，Commit 后 Publish，保持 private
3. 检查仓库里没有 assets/sdk 下的工具文件和安装包
4. 仓库页 Releases → Draft a new release，Tag 填 v1.0.0，说明粘贴 Release 文件夹里的 RELEASE_NOTES.md，附件上传 TTTTileStudio-Setup.exe
5. 清单处理完，再 Settings → Danger Zone → Change visibility 改公开
