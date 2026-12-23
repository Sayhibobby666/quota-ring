# QuotaRing

See your remaining weekly Codex allowance in a small Windows desktop ring. Click to see reset times and seven days of local token counts. The interface is in Chinese.

[**Download QuotaRing.exe**](https://github.com/Sayhibobby666/quota-ring/releases/latest/download/QuotaRing.exe) · [Releases and checksums](https://github.com/Sayhibobby666/quota-ring/releases) · [中文](README.md)

## Quick start

1. Use Windows 10 or 11 with .NET Framework 4.8. Open the Codex Windows desktop app and sign in. A web or CLI login alone may not provide the quota data.
2. Save the EXE in a folder you intend to keep and double-click it. You do not need Git, Python, administrator rights or an API key.
3. Look in the lower right. A ring means the app started. The percentage shows what **remains**. A dash means there is no current value. Click the ring to see the reason.

<img src="docs/ring.png" alt="Example weekly allowance of 72 percent" width="114">　<img src="docs/details.png" alt="Expanded view with example usage data" width="300">

Both images use synthetic data. The ring turns yellow below 20% and red below 10%.

The executable is unsigned. If Windows blocks it, stop and verify the publisher's repository and release SHA-256 values. Do not disable security features. You can also [build from source](BUILD.md).

## Prefer a desktop shortcut?

Use just one installation method. Exit any portable copy first. Paste this into Codex on your Windows PC.

```text
Please follow https://github.com/Sayhibobby666/quota-ring/blob/main/INSTALL.md to install QuotaRing for my Windows user. Verify the official release files, create the desktop shortcut, launch the app and check it. Leave launch at sign-in off.
```

The installer puts the program in `%LOCALAPPDATA%\Programs\QuotaRing`. Both a shortcut and a running widget should be present. Allow only the operations you understand.

## Controls

- Drag to move. Click to expand. Click a date for details. Click **今天** to return to today. Press Escape to collapse.
- Right-click for **立即刷新** (refresh), **始终置顶** (always on top), **开机自启** (start at sign-in, off by default), and **退出小窗** (exit).
- If the widget is missing, reopen the same executable to bring up details. If a value is missing, check your connection, sign in to the desktop app, use it once and refresh.
- Some accounts omit the five-hour allowance. In that case, the five-hour number shows local token usage only. Usage windows are never inferred from tokens. Expired or 15-minute-old snapshots are hidden.
- Allowances can reflect usage on other devices. Daily counts cover only the local Codex log folder, include cached input, and can mix accounts sharing that folder. After switching accounts, refresh and check the source and time.

## Privacy and removal

The widget scans local session and archive files for usage events. It uses the installed Codex client for authenticated quota requests. It does not ask for credentials, upload chats to the author or include analytics. See [security notes](SECURITY.md).

For the portable copy, turn off launch at sign-in, exit and remove the EXE. For a scripted install, ask Codex to follow the uninstall section in [INSTALL.md](INSTALL.md), or run the included `Uninstall.ps1` in PowerShell. The uninstaller preserves Codex and local chats. It leaves the placement preference at `%LOCALAPPDATA%\QuotaRing\window.txt`.

[Report a problem](https://github.com/Sayhibobby666/quota-ring/issues) without personal data. [MIT license](LICENSE). QuotaRing is an independent community project and is not affiliated with, sponsored or endorsed by OpenAI. Codex is a trademark of OpenAI.
