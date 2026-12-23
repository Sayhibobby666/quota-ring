# 数据与安全

QuotaRing 是一个独立的 Windows 桌面工具。它没有自己的账号体系、遥测服务或自动更新服务。程序无需 API Key，不会要求你提交登录口令。

## 数据从哪里来

| 信息 | 如何处理 |
| --- | --- |
| 账号剩余额度 | 在标准安装位置找到 Codex 桌面包自带的客户端，通过本机标准输入输出调用 [account/rateLimits/read](https://developers.openai.com/codex/app-server/)。Codex 负责已有账号登录和服务端请求。QuotaRing 也会使用近期本地额度快照。 |
| 每日用量 | 流式扫描 `CODEX_HOME` 指向的目录，默认是当前用户的 `.codex`。扫描范围为 `sessions` 和 `archived_sessions` 下的 JSONL 日志。文件里可能含有对话内容。程序读取文件块，识别会话元数据与用量事件，只在内存保留所需的计数、去重标识、时间、文件位置与额度信息。 |
| 窗口偏好 | 拖动或切换置顶后保存至 `%LOCALAPPDATA%\QuotaRing\window.txt`。开启开机自启时才写入当前用户的 `Software\Microsoft\Windows\CurrentVersion\Run` 下的 `QuotaRing` 项。 |
| 安装信息 | 脚本版保留安装目录内的 `QuotaRing.install.json` 与卸载脚本，以及当前用户的桌面快捷方式。 |

程序不会向作者上传日志、账号信息、Token 统计或本地路径，也不直接读取登录凭据。运行 Codex 客户端时，客户端本身可能进行正常的网络通信及本地维护。系统窗口标题、提示和屏幕共享中可能显示用量数字。

## 统计边界

- 账号额度按服务端返回的 300 分钟和 10,080 分钟窗口识别。优先使用时间较新的有效快照。窗口到期或快照满 15 分钟后隐藏旧百分比。账号没有提供的窗口不做推算。
- 主动查询依赖系统盘标准 WindowsApps 目录中的正式 Codex 桌面包及其客户端。非标准安装、只有 CLI、离线或接口变更时，可能只有本地数据。
- 本机用量约每 15 秒检查一次。账号在启动、手动刷新和定期检查时查询。正常定期检查间隔约 10 分钟，遇到近期本地额度记录可能延后。可在详情页核对来源与时间。
- 按本机日期分组，每次推理通常只计一次新增用量。缓存输入已包含在输入内，推理输出已包含在输出内。对同一会话的重复累计值及相关子会话中重复的用量快照做去重。
- 使用同一数据目录的多个账号会合并 Token 数。近期本地额度记录可能属于上一个账号。换号后请手动刷新并核对。删除、截断、复制或迁移日志，时区改变以及日志格式变化都可能导致差异。仅供个人参考，不用于结算。

## 报告问题

公开 Issue 仅提供版本、Windows 版本、复现步骤及脱敏的错误描述。请勿上传 `auth.json`、本机日志、包含个人信息的截图或整个配置目录。安全问题请优先使用仓库 Security 页提供的私密报告功能。如果该入口不可用，请先向维护者询问私密联系方式，勿在公开 Issue 中披露敏感细节。

## English summary

QuotaRing scans local session and archive logs in memory. Those logs may contain chats. Only usage-related fields, file state and identifiers needed for counting are retained during runtime. Nothing is sent to the author. The installed Codex client makes the authenticated quota request. Usage can be visible in window titles or screen sharing. Shared log directories can combine accounts. Never share credentials, private logs or unredacted screenshots when reporting a problem.
