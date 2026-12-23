# 编译与测试 / Build and test

想直接运行请[下载 Windows 版](https://github.com/Sayhibobby666/quota-ring/releases/latest/download/QuotaRing.exe)。以下步骤面向需要检查源码或自行编译的人。

Use Windows 10/11, .NET Framework 4.8 with the in-box C# compiler and WPF assemblies, and Windows PowerShell 5.1 or PowerShell 7. No third-party NuGet packages, account credentials or Codex login are required for the build or offline tests. Run from the repository root with your normal user account.

下载并解压源代码。在包含 `build.ps1` 的文件夹中打开 PowerShell。先阅读脚本，确认系统允许执行。默认仅构建，测试、示例图与打包可选。

```powershell
.\build.ps1
.\build.ps1 -Test -Screenshots -Package
```

| 位置 | 内容 |
| --- | --- |
| `build\QuotaRing.exe` | 便携程序。双击运行或传入 `--expanded` 展开详情，`--quit` 退出同路径实例。 |
| `dist\QuotaRing.exe` | 随发行版提供的独立 EXE |
| `dist\QuotaRing-Windows.zip` | 完整离线包，解压后可运行安装脚本 |
| `dist\SHA256SUMS.txt` | 上述 EXE 和 ZIP 的 SHA-256 值。ZIP 内的同名文件校验包内文件。 |
| `docs\` | 由模拟数据生成的预览图片 |

`-Test` 会在 `build` 目录创建模拟日志，覆盖跨天、缓存、增量追加、重复数据、归档、额度窗口及不同显示缩放。运行这些测试不会查询真实账号、改动用户的安装目录或启动真实小窗。输出出现 PASS 且最后显示 Build complete 表示所选步骤完成。

`src/Meter.cs` 处理用量和额度，`src/LiveQuota.cs` 负责读取账号额度，`src/Face.cs` 绘制窗口，`src/App.cs` 负责交互和设置。`tools/Artwork.cs` 生成原创图标。`tools/Showcase.cs` 只使用模拟数据。

## Release checks

Build in a fresh directory from the release tag. Run the offline tests and inspect both screenshots. Test the portable download, the extracted installer, a second install and removal on a clean Windows profile. Check SHA-256 values against the actual published files. Local builds can differ in timestamps and binary metadata. Do not upload build folders, user logs, configuration files or credentials.

[安装 / Install](INSTALL.md) · [安全 / Security](SECURITY.md) · [License](LICENSE)
