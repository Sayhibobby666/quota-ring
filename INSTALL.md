# 把 QuotaRing 放到 Windows 桌面

本指南适用于 Windows 10 / 11 和 .NET Framework 4.8。先安装并登录 Windows 桌面版 Codex。图标能显示不代表账号一定提供周额度。

**只想用？** [下载免安装版](https://github.com/Sayhibobby666/quota-ring/releases/latest/download/QuotaRing.exe)，保存到固定位置后双击即可。没有桌面快捷方式也能用。升级或改用脚本安装前，先右键关闭旧版的开机自启并退出旧版。

## 让 Codex 帮你装

在要安装的 Windows 电脑上，复制整句话给 Codex。

```text
请按 https://github.com/Sayhibobby666/quota-ring/blob/main/INSTALL.md 帮我安装 QuotaRing，核对下载文件后创建桌面快捷方式，启动并验证。不要开机自启。
```

安装只针对当前用户，预计会出现下载、写入安装目录、创建桌面快捷方式和启动程序的权限请求。**不需要管理员权限、API Key、登录口令或导出任何会话。** 如果网络或电脑策略不允许安装，停止并查看原因，不要关闭系统防护。

## 安装步骤（供 Codex 或手动安装时使用）

先确认用户要安装。只执行当前请求对应的安装或卸载步骤。使用普通 Windows 用户权限和持久的用户目录。若运行环境把本机应用目录重定向到了临时沙箱，使用平台允许的本机授权流程，未获授权时不要声称安装成功。

1. 从 [v1.0.0 发布页](https://github.com/Sayhibobby666/quota-ring/releases/tag/v1.0.0) 下载 [QuotaRing-Windows.zip](https://github.com/Sayhibobby666/quota-ring/releases/download/v1.0.0/QuotaRing-Windows.zip) 和 [SHA256SUMS.txt](https://github.com/Sayhibobby666/quota-ring/releases/download/v1.0.0/SHA256SUMS.txt)。两个文件放在同一个新目录中。仓库的绿色 Code 按钮和自动生成的 Source code 是开发源码。
2. [核对下载文件](#核对下载文件)。任何校验不一致都停止，不执行文件。解压到新的空文件夹，进入解压出的文件夹，查看 `START-HERE.txt`。内层校验表包含 EXE、脚本和说明。校验内层各文件后查看 `Install.ps1`、`Uninstall.ps1`，确认符合本页描述。
3. 在已解压文件夹的地址栏输入 `powershell`，按回车。也可以使用 PowerShell 7。在允许本地脚本运行的环境中执行下方命令。执行策略不允许时不要降低策略，可以改用便携版。

```powershell
.\Install.ps1
```

4. 等待程序启动，检查当前用户桌面的 `QuotaRing.lnk` 指向 `%LOCALAPPDATA%\Programs\QuotaRing\QuotaRing.exe`，并确认这个路径的进程仍在运行。打开快捷方式应展开同一个窗口。右下角能看到圆环即为启动成功。确认额度时只需告诉用户有没有读到有效数字，无需公开具体数据。
5. 没有额度时单击圆环看提示，核对网络和 Codex 登录状态，正常使用一次后点刷新。部分账号不提供周额度。将「程序已运行」和「读到周额度」分开报告。不要读取、复制或索要登录文件。

安装脚本会保留安装记录和卸载脚本。遇到同名程序、同名快捷方式或已被修改的安装文件，先核实归属，不要覆盖不相关的文件。重新安装同一版可以补回缺失的快捷方式。已用脚本安装的用户可以从新版本下载完整包，核对后再次运行安装脚本。

## 核对下载文件

从本仓库的同一个版本下载校验表和文件。在文件夹中打开 PowerShell，按实际下载的文件选择一条命令。

```powershell
Get-FileHash -LiteralPath .\QuotaRing.exe -Algorithm SHA256
Get-FileHash -LiteralPath .\QuotaRing-Windows.zip -Algorithm SHA256
```

把输出中 Hash 一列和校验表里对应文件名左边的 64 位字符逐个核对，大小写不影响结果。也可以请 Codex 比较。校验只能确认文件与清单一致，不能证明发布者身份。版本未做代码签名，请确认发布者为 `Sayhibobby666`，仓库为 `quota-ring`。如果出现安全警告或文件来源不明，先暂停。

## 卸载

**免安装版**　关闭右键菜单中的「开机自启」，选择「退出小窗」。移除下载的 EXE 和自己创建的快捷方式即可。

**安装版**　把下面这句话发给 Codex，或者在安装目录之外打开 PowerShell，执行后面的卸载命令。请先保存你自行添加的文件。

```text
请按 https://github.com/Sayhibobby666/quota-ring/blob/main/INSTALL.md 的卸载部分，核实当前用户的 QuotaRing 安装记录和卸载脚本，卸载这个小工具。保留其他程序、Codex 数据和窗口偏好。
```

```powershell
& "$env:LOCALAPPDATA\Programs\QuotaRing\Uninstall.ps1"
```

卸载脚本会核对安装记录，退出这个安装位置的程序，移除它的程序文件、同路径快捷方式和对应自启项。桌面同名图标若已指向别的程序会保留。验证安装路径下没有 `QuotaRing.exe`，且该路径没有进程运行。如果脚本被禁用，先关闭自启并退出，再核对安装记录，只移除已确认属于本项目的文件。

## 恢复位置

退出 QuotaRing。在资源管理器地址栏粘贴 `%LOCALAPPDATA%\QuotaRing`，将 `window.txt` 改名为未占用的备份文件名，再打开程序即可恢复默认位置和置顶状态。该文件只保存窗口位置与置顶偏好。卸载默认保留它。不要删除 `.codex` 文件夹。

[返回首页](README.md) · [隐私说明](SECURITY.md)
