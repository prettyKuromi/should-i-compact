# Should I Compact? · Privacy / 隐私说明

**Local access.** Should I Compact? reads the selected sidebar title via Windows UI Automation and matches it with session_index.jsonl under CODEX_HOME or %USERPROFILE%\.codex. It reads local sessions/*.jsonl recursively. Session files may contain prompts, code and tool output. The reader processes log lines locally and extracts usage, time and turn boundaries. It does not transmit logs, inject code into the client or send analytics.

**Scope.** The initial history sample examines up to 260 recent indexed files with a 256 MiB budget and a 10 MB per-file cap. Selected chats are read separately. In-memory titles and statistics are discarded on exit. Windows supplies foreground window information and the last input timestamp for refresh scheduling. The app does not record keystrokes.

**Your controls.** Exit from the tray to stop monitoring. Preferences live at %LOCALAPPDATA%\ShouldICompact\settings.json. Optional sign-in launch writes the quoted executable path to the ShouldICompact value in HKCU\Software\Microsoft\Windows\CurrentVersion\Run. Disable it in the tray menu before removing the program. Diagnostic modes write only to the output path you supply. Integration reports can contain timestamps, usage and error paths. Do not share raw logs or diagnostic reports publicly.

**本地访问。** 程序通过 Windows 辅助功能读取侧栏选中标题，与本机会话索引匹配。日志可能包含对话、代码和工具输出。程序在本地逐行处理，只提取用量、时间和轮次等统计信息，不上传日志、不发送遥测、不注入客户端。仅查询前台窗口及最近输入时间，不记录按键内容。

**存储与退出。** 统计和标题只留在内存，退出后释放。设置保存在 %LOCALAPPDATA%\ShouldICompact\settings.json。可选登录启动仅写入当前用户 Run 项中的 ShouldICompact 启动路径，卸载前请在托盘菜单关闭。集成诊断文件可能含时间、用量和错误路径，请勿公开。右键托盘退出可停止监测。
