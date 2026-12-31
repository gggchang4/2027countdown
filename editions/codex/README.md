# Codex Edition

Dot keeps a little countdown on your desktop. Open the bubble to watch the year fill up, one day at a time.

<img src="preview/bubble.gif" width="474" alt="The opening animation settles into a white Dot beside a countdown. Clicking the bubble reveals a calendar of elapsed days.">

**New in 1.3.0** — Dot starts a fresh calendar every January 1. Watch Dot [celebrate 2027 with Clawd](../../docs/preview/midnight.gif) and start counting down to **2028**.

## First launch

Choose your platform below. The ZIPs in the [release](https://github.com/gggchang4/2027countdown/releases/tag/codex-v1.3.0) contain ready-to-run apps. You don't need Codex, a login, a browser or developer tools.

### macOS

1. [Download the Mac universal ZIP](https://github.com/gggchang4/2027countdown/releases/download/codex-v1.3.0/Countdown2027-Codex-macOS-universal.zip) for macOS 12 or later on Apple silicon or Intel.
2. Double-click the ZIP in Finder. Move **2027 Countdown Codex.app** to **Applications** and open it.
3. Show your desktop. The widget appears near the top right. Use the **calendar** in the menu bar for controls and **Quit**. There's no Dock icon.

The app has an ad hoc signature and hasn't been notarized by Apple. If macOS can't verify the developer, verify the download and consult [Apple's first-launch guide](https://support.apple.com/en-us/102445). Only open software you trust.

### Windows

1. [Download the Windows x64 ZIP](https://github.com/gggchang4/2027countdown/releases/download/codex-v1.3.0/Countdown2027-Codex-Windows-x64.zip) for Windows 11 with Explorer and .NET Framework 4.8 or later.
2. Right-click the ZIP, select **Extract All**, then double-click **2027-Codex.exe**. The EXE is portable.
3. Press **Win+D**. Look near the top right of the desktop. Right-click **Dot** in the notification area for controls and **Exit**. Check the hidden icons if needed.

The EXE is unsigned. Windows may show an unknown-publisher warning. Verify your download before opening it.

<details>
<summary>Check the downloaded ZIP</summary>

Compare the result with the matching entry in [SHA256SUMS.txt](https://github.com/gggchang4/2027countdown/releases/download/codex-v1.3.0/SHA256SUMS.txt). If they differ, discard the ZIP.

**Mac Terminal**

```sh
shasum -a 256 ~/Downloads/Countdown2027-Codex-macOS-universal.zip
```

**Windows PowerShell**

```powershell
Get-FileHash "$HOME\Downloads\Countdown2027-Codex-Windows-x64.zip" -Algorithm SHA256
```

</details>

## Using the widget

**Drag Dot or the bubble** to move it. The time and percentage count down to local midnight on January 1. The pictures below use October 12, 2026 to show a partly filled year.

| macOS | Windows |
| --- | --- |
| ![Mac bubble](preview/macos.png) | ![Windows bubble](preview/windows.png) |
| ![Mac calendar](preview/macos-expanded.png) | ![Windows calendar](preview/windows-expanded.png) |

**Click the bubble** to open or close the year. Hover over a square to read its date. Each column runs from Monday through Sunday. Blue marks completed days, the outline marks today, and gray marks the days ahead. At local midnight another square turns blue. The percentage still shows the fraction of the year **remaining**.

**Right-click the widget** for settings. You can also use the menu bar or notification area.

| Control | What it does |
| --- | --- |
| **Scale** | Choose 80%, 100% or 125%. |
| **Dark mode** and **中文 / English** | Switch appearance and language. |
| **Animations** and **Replay intro** | Pause motion while the clock keeps running, or replay the opening and resume motion. |
| **Lock position** | Prevent dragging while keeping bubble clicks, calendar hover and the right-click menu available. |
| **Always on top** | Keep Dot above ordinary app windows, even with the position locked. Turn it off to return to the desktop. |
| **Reset position** | Return to the primary display. |

| Light mode on Mac | Light mode on Windows |
| --- | --- |
| ![Chinese calendar on Mac](preview/macos-light.png) | ![Chinese calendar on Windows](preview/windows-light.png) |

### At midnight

`<0.01%` means there’s still time left. At New Year, the last square turns blue and Dot jumps under the fireworks. The bubble shows **Happy New Year!** or **新年快乐！** for 3.2 seconds, even with animations off.

The next countdown then begins with January 1 outlined and zero days completed. Leap years get 366 squares. If the widget was closed at midnight, it opens with the correct year and day count.

<img src="preview/new-year.gif" width="474" alt="Dot celebrates with fireworks as the last calendar square lights up and the New Year greeting appears">

[Mac at midnight](preview/macos-midnight.png) · [Windows at midnight](preview/windows-midnight.png)

### Time and preferences

The clock recalculates the remaining duration from the current time. The calendar counts **local dates**, including the shorter and longer days at daylight saving changes. macOS uses the system clock. Windows also checks `time.windows.com` and `ntp.aliyun.com` over SNTP. Use **Sync now** to retry. It runs offline and never changes your system clock.

Preferences stay in macOS UserDefaults or `%LOCALAPPDATA%\Countdown2027\codex.txt` on Windows. Both editions can be installed together. To update or remove one, quit it first, then replace or delete its app or executable.

## Build from source

From the [repository root](../../), use Xcode's command line tools on a Mac or PowerShell on Windows.

```sh
bash build-macos.sh --edition codex --test --run
```

```powershell
.\build.ps1 -Edition codex -Package -Surface
.\dist\codex\2027-Codex.exe
```

Builds go to `dist/codex-macos/` and `dist/codex/`. Pass `--self-test <output-directory>` to either executable to render the native PNG previews. Use UTC for the same sample times as the screenshots.

### Artwork

This is an independent fan project. Codex and Dot belong to OpenAI. The opening uses the [Dots introduction](https://openai.com/index/introducing-dots/). The white companion uses the [Blossie model](https://chatgpt.com/dots/) with custom idle, turn and jump animations. Both apps draw the same pre-rendered transparent frames at 25 fps.

[2027 Countdown](../../) · [Claude Edition](../claude/) · [Previous release (1.2.0)](https://github.com/gggchang4/2027countdown/releases/tag/codex-v1.2.0) · [1.1.0](https://github.com/gggchang4/2027countdown/releases/tag/codex-v1.1.0)
