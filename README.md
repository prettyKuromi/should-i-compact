# Should I Compact?

**Yesterday’s chat is 180,000 tokens long. You have one more question.**

Keep the thread, run `/compact`, or start fresh? This Windows tray utility estimates how much of your next Codex prompt might be uncached, then shows a recommendation beside the chat.

[简体中文](README.zh-CN.md) · [Download v0.1.0](https://github.com/prettyKuromi/should-i-compact/releases/tag/v0.1.0) · [Privacy](PRIVACY.md) · [MIT](LICENSE)

![Three screenshots of the overlay recommending continuing, compacting and starting a fresh chat](preview.png)

*Rendered by the app with sample data. These screenshots show the Simplified Chinese option.*

## Same thread, different decision

With 180k input tokens and an estimated 98% cache hit rate, about **3,600 tokens** may need fresh processing. At 6% reuse, that rises to **169,200**. A fresh chat in this example starts around **12,500** uncached tokens.

That comparison leaves out the cost of explaining yesterday’s decisions again. Keep a thread if those decisions matter. If the task is unrelated, the smaller starting point may be worth it. When the window is almost full, consider compacting before continuing the same work.

## Run the Windows preview

1. Extract the portable ZIP to a permanent folder and launch **ShouldICompact.exe**. The executable is unsigned. You can also build it from source.
2. Open a local chat and keep its sidebar entry visible. The overlay appears near the lower-right corner of the client.
3. Read **Last** (实测) (the first model request of the latest turn) and **Next** (预测) (an estimate for the next one). Hover over the tray icon for token estimates.

**Language** (source version) defaults to English. Right-click the tray icon and choose **Language → 简体中文** or **语言 → English**. The change takes effect immediately and is saved for future launches. Restoring defaults switches back to English. The v0.1.0 download is Chinese-only.

Left-click the tray icon to toggle visibility. Right-click to pin the overlay, unlock dragging, choose a layout or change size and opacity. **Start at sign-in** (登录 Windows 时启动) enables launch at sign-in for your Windows user. It is off by default. Turn it off before moving or uninstalling the app.

![Standard and compact overlays in light and dark themes](layouts.png)

## How to decide

- **Continue** if the next question relies on earlier work and there is room in the context window.
- **Compact** if the context is nearly full and the task still depends on earlier decisions.
- **Start a new chat** for independent work when reuse is unlikely and uncached input looks expensive. Rebuilding context has a cost too.

A fresh-chat recommendation requires estimated reuse of 20% or less, at least 50k uncached tokens and at least twice the local median for a new chat. Context warnings start at 80% and become urgent at 90%. These are heuristics.

The forecast averages previous first-request cache fractions in the same idle-time range. Ranges split at 5, 15, 30, 60, 120, 240 and 1,440 minutes. A forecast requires at least three observations. The fresh-chat reference is the median uncached input of at least ten eligible first requests. Local samples can mix models and projects. This tool cannot see the server cache, bill, quota or your next prompt. It never submits a prompt or starts a chat.

## Compatibility

Target environment is Windows 11 x64 with .NET Framework 4.8 and the packaged desktop client. The title match uses Windows UI Automation and the local session index. Duplicate titles, a collapsed sidebar, missing logs or client changes can yield an em dash. The client UI and log formats can change. Other Windows versions and remote-only chats are unverified.

## Build and check

Run in Windows PowerShell from the project root. The build uses the system Framework compiler and no NuGet packages.

```powershell
.\build.ps1
$report = Join-Path $env:TEMP 'should-i-compact-check.txt'
$p = Start-Process .\ShouldICompact.exe -ArgumentList "--self-test `"$report`"" -Wait -PassThru
Get-Content $report -Encoding UTF8
if ($p.ExitCode) { throw 'Checks failed' }
```

The offline checks use synthetic inputs. For a local integration check, replace `--self-test` with `--test` while a uniquely titled chat is selected. Keep that report private.

Should I Compact? is independent and is not affiliated with or endorsed by OpenAI. Use it only with local data you are authorized to process and in accordance with applicable service and workplace rules.
