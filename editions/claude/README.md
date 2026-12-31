# Claude Edition

A small desktop countdown inspired by Claude Code. The bar shows the time **left** in the year. It shrinks toward zero as New Year’s Day approaches.

**New in 1.4.0** — The countdown now rolls over every year. At local midnight on January 1, 2027, Clawd [jumps in sync with Dot](../../docs/preview/midnight.gif). The terminal shows **Happy New Year!** for 3.2 seconds, then counts down to **2028**. With animations off, you still see the greeting.

## First launch

Start with the [Claude Edition downloads](https://github.com/gggchang4/2027countdown/releases/tag/claude-v1.4.0). Pick the ZIP for your computer under **Assets**. The two **Source code** files are for developers.

### macOS

1. [Download the universal ZIP](https://github.com/gggchang4/2027countdown/releases/download/claude-v1.4.0/Countdown2027-macOS-universal.zip). The same app runs on Apple silicon and Intel Macs with macOS 12 or later.
2. Double-click the ZIP in Finder. Move **2027 Countdown.app** to **Applications** and open it.
3. Look for the clock in the menu bar. Use it to adjust the widget or quit. The widget lives on the desktop and has no Dock icon.

This build has an ad hoc signature, without Apple Developer ID signing or notarization. If macOS cannot verify the developer, check the download and follow [Apple’s opening instructions](https://support.apple.com/en-us/102445) only if you trust the build. **Open Anyway** may appear in **System Settings → Privacy & Security** after your first attempt. Stop if macOS reports malware or a damaged app.

### Windows

1. [Download the Windows x64 ZIP](https://github.com/gggchang4/2027countdown/releases/download/claude-v1.4.0/Countdown2027-Windows-x64.zip). Use Windows 11 x64 with the Explorer desktop and .NET Framework 4.8 or later.
2. Right-click the ZIP, choose **Extract All**, then double-click **2027.exe** in the extracted folder. Keep the file wherever you like.
3. Press **Win+D** to see the desktop. Right-click the clock in the notification area for settings and **Exit**. If needed, expand the hidden icons.

The executable is unsigned. If Windows shows an unknown-publisher warning, check the download before deciding whether to run it. You can also [build from source](#build-from-source).

<details>
<summary>Verify a download</summary>

Compare the SHA-256 for the ZIP with the corresponding line in [SHA256SUMS.txt](https://github.com/gggchang4/2027countdown/releases/download/claude-v1.4.0/SHA256SUMS.txt). If the values differ, discard the file.

In Terminal on macOS, run

```sh
shasum -a 256 ~/Downloads/Countdown2027-macOS-universal.zip
```

In PowerShell on Windows, run

```powershell
Get-FileHash "$HOME\Downloads\Countdown2027-Windows-x64.zip" -Algorithm SHA256
```

</details>

## Using the widget

### 1. Find your countdown

The widget starts near the top-right corner of your desktop. Other apps can cover it. Drag the title strip to move it. The examples use a fixed date in October to show the bar clearly.

| macOS | Windows |
| --- | --- |
| ![Mac desktop countdown](preview/macos.png) | ![Windows desktop countdown](preview/windows.png) |

### 2. Explore your remaining time

Click the bar or the **/usage** prompt. The next two rows show the remaining percentages of this month and today. Click again to collapse them. A label of `<0.01%` means there is still time before midnight.

Every January 1, the bars start fresh for the year, month and day. The year bar covers all 366 days in leap years. If the widget was closed at midnight, it shows the current countdown when you open it.

<img src="preview/expanded.png" width="544" alt="Windows widget showing the year, month and day rows">

### 3. Check the clock

Select **Status** to see the target time and UTC offset. Choose **Usage** to return. The offset is the one that applies at New Year, including any daylight saving change.

<img src="preview/status.png" width="544" alt="Status tab with local New Year target and clock source">

macOS uses the system clock. Windows also checks `time.windows.com` and `ntp.aliyun.com` over SNTP and falls back to the system clock offline. Neither app changes your system clock. If the countdown looks wrong, check the date, time zone and automatic time settings on your computer.

### 4. Make it yours

Open **Config** or right-click the widget to choose 80%, 100% or 125% scale, light or dark mode, transparency and animation. Turning off animations keeps the clock running.

- **Lock position** prevents dragging. You can still use the tabs, expand the bars and right-click for settings.
- **Always on top** keeps the widget above ordinary app windows. Turn it off to return to the desktop. This setting is independent of the position lock.
- **Reset position** brings the widget back to the primary display.
- To update, quit the running copy before replacing it. To remove it, quit and delete the app or executable. Neither version enables automatic startup.

[Mac expanded view](preview/macos-expanded.png) · [Mac status](preview/macos-status.png) · [Light appearance](preview/macos-light.png) · [Mac at midnight](preview/macos-midnight.png) · [Midnight animation](preview/midnight.gif)

## Build from source

From the repository root, on a Mac with the Xcode command line tools, run

```sh
bash build-macos.sh --test --run
```

The universal app and ZIP are written to `dist/claude-macos/`. The tests render preview images in the same directory under `preview/`.

On Windows, use PowerShell and the .NET Framework compiler.

```powershell
.\build.ps1 -Edition claude -Package -Surface
.\dist\claude\2027.exe
```

Add `-Network` for the live clock check. Run `.\editions\claude\scripts\preview.ps1` to regenerate the Windows screenshots. The public build uses Cascadia Mono or Consolas. A personal build can use `-FontDirectory` with your own `AnthropicMono.ttf` and `AnthropicMono600.ttf` files instead of `-Package`.

Preferences stay on your computer in macOS UserDefaults or `%LOCALAPPDATA%\Countdown2027\claude.txt` on Windows.

This is an independent fan project. Claude and Clawd belong to Anthropic.

[2027 Countdown](../../) · [Codex Edition](../codex/) · [Previous release (1.3.0)](https://github.com/gggchang4/2027countdown/releases/tag/claude-v1.3.0) · [1.2.0](https://github.com/gggchang4/2027countdown/releases/tag/claude-v1.2.0)
