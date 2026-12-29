# ProjectVault

ProjectVault 是一款 Windows 本地项目空间管理工具。它能把分散在不同磁盘上的 Codex 项目和关联对话整理到一起，帮你看清空间用在哪里，再决定清理哪些文件。

**[下载 Windows x64 版](https://github.com/Bronya-duck/ProjectVault/releases/download/v1.0.0/ProjectVault-1.0.0-win-x64.zip)** · [全部版本](https://github.com/Bronya-duck/ProjectVault/releases) · [使用手册](docs/使用手册.md)

## 使用

完整解压后打开 `ProjectVault.exe`。程序自带 .NET 10，需要 WebView2 和本机 NTFS 磁盘。当前版本使用自签名证书，Windows 可能提示发布者未知。

1. 启动时只读扫描已登记的 Codex 项目，也可以手动选择文件夹。
2. 打开项目详情，查看可清理的文件、预计释放的空间，以及每类文件的保留理由。
3. 选择一个、多个或全部项目，核对清单后再执行清理。

| 清理等级 | 处理方式 |
| --- | --- |
| 标准清理 | 清理旧缓存，可在操作记录中恢复。 |
| 深度清理 | 备份缓存，直接删除符合条件的中间产物，保留部分参考帧和视频分段。 |
| 彻底删除 | 直接删除清单中的文件，跳过回收站，不生成恢复包。 |

**深度清理删除的中间产物和彻底删除的文件无法恢复。** 首次使用建议先备份工程，从单个项目的标准清理开始。

项目扫描和文件处理都在本机完成。程序不会上传项目或对话内容，也不会清理 Codex 对话记录。

[构建与测试](docs/构建与测试.md) · [版本说明](CHANGELOG.md) · [MIT 许可证](LICENSE)
