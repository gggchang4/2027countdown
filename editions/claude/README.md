# Claude Edition

A Windows desktop widget inspired by Claude Code. The bar shrinks as 2026 runs out. Clawd takes a closer look in the last ten seconds and jumps at midnight.

## Using the widget

- Click the progress bar or `/usage` to toggle the month and day rows.
- Open **Status** to check the target time, UTC offset and clock sync. Open **Config** for scale, colors, animation and click-through mode.
- Drag to move. Right-click the tray clock to unlock the widget or quit.

The target is January 1, 2027 at midnight in your Windows time zone. The widget checks the time with `time.windows.com` and `ntp.aliyun.com` over SNTP. It can run offline using the system clock. It never changes your clock or connects to a Claude account.

## Building

Run these from the repository root on Windows 11 x64 with .NET Framework 4.8. The build uses the included Windows C# compiler.

```powershell
.\build.ps1 -Edition claude -Test
.\dist\claude\2027.exe
```

Add `-Network` to include a live time sync check. Settings live in `%LOCALAPPDATA%\Countdown2027\claude.txt`.

The default build uses Cascadia Mono or Consolas. For personal builds, `-FontDirectory` accepts a folder containing your own `AnthropicMono.ttf` and `AnthropicMono600.ttf`. The fonts are not included in this repository. Personal builds go to `dist\claude-local\`.

This is an independent fan project. Claude and Clawd belong to Anthropic.
