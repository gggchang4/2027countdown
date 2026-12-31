<h1 align="center">2027 Countdown</h1>

<p align="center"><strong>What if the year had a <code>/usage</code> screen?</strong></p>

<p align="center">
  <a href="#download">Get the widgets</a> &nbsp;·&nbsp;
  <a href="docs/preview/midnight.gif">Watch midnight together</a> &nbsp;·&nbsp;
  <a href="https://raw.githubusercontent.com/gggchang4/2027countdown/main/docs/preview/countdown-2027.mp4">Full demo (MP4)</a> &nbsp;·&nbsp;
  <a href="editions/">Build from source</a>
</p>

<p align="center">
  <a href="docs/preview/desktop.png">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/preview/desktop.png">
      <img src="docs/preview/desktop.gif" width="100%" alt="Clawd opens the month and day bars while Dot turns to a calendar showing 284 completed days. Both desktop widgets show 22.01% of 2026 left.">
    </picture>
  </a>
  <br>
  <sub>Windows preview · October 12, 2026 · <a href="docs/preview/desktop.png">Full-size still</a></sub>
</p>

I made two little desktop widgets to welcome 2027. Clawd watches the year run down. Dot lights up a square for every day that’s gone by. Feel free to use either one, or run them side by side.

## Download

Both count down to **January 1, 2027 at midnight in your time zone**. They work offline and don’t need an account.

| Edition | macOS 12+ · Apple silicon & Intel | Windows 11 · x64 | Setup & controls |
| --- | --- | --- | --- |
| **Claude** · [1.3.0](https://github.com/gggchang4/2027countdown/releases/tag/claude-v1.3.0) | [Download for Mac](https://github.com/gggchang4/2027countdown/releases/download/claude-v1.3.0/Countdown2027-macOS-universal.zip) | [Download for Windows](https://github.com/gggchang4/2027countdown/releases/download/claude-v1.3.0/Countdown2027-Windows-x64.zip) | [Claude guide](editions/claude/) |
| **Codex** · [1.2.0](https://github.com/gggchang4/2027countdown/releases/tag/codex-v1.2.0) | [Download for Mac](https://github.com/gggchang4/2027countdown/releases/download/codex-v1.2.0/Countdown2027-Codex-macOS-universal.zip) | [Download for Windows](https://github.com/gggchang4/2027countdown/releases/download/codex-v1.2.0/Countdown2027-Codex-Windows-x64.zip) | [Codex guide](editions/codex/) |

- **Mac** — Unzip, move the app to **Applications** and open it. Look for a clock or calendar in the menu bar.
- **Windows** — Choose **Extract All**, open the EXE and press **Win+D** to see your desktop. The controls are also in the notification area.

The Mac apps are ad hoc signed and unnotarized. The Windows apps are unsigned. Each [release](https://github.com/gggchang4/2027countdown/releases) includes SHA-256 checksums. To update, quit the running copy before replacing it.

## Two ways to watch the year

<table>
  <tr>
    <th width="50%">Claude · Time left</th>
    <th width="50%">Codex · Days gone by</th>
  </tr>
  <tr>
    <td align="center"><a href="editions/claude/"><img src="editions/claude/preview/macos-light.png" alt="A light terminal with Clawd and one remaining-year bar on macOS"></a></td>
    <td align="center"><a href="editions/codex/"><img src="editions/codex/preview/macos-expanded.png" alt="Dot beside the dark calendar on macOS. Blue squares show completed days and an outline marks today."></a></td>
  </tr>
  <tr>
    <td valign="top">Click the bar or <code>/usage</code> to see what’s left of the month and day. Open <strong>Status</strong> to check the target time and UTC offset.</td>
    <td valign="top">Click the bubble to reveal all 365 days. Hover over a square to read the date. The next square turns blue at local midnight.</td>
  </tr>
</table>

### At midnight

When 2027 arrives in your time zone, Clawd and Dot jump in sync. The fireworks play once for 3.2 seconds. **Happy New Year!** stays on screen, even if you’ve turned animations off.

<p align="center">
  <a href="docs/preview/midnight.gif">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/preview/midnight.png">
      <img src="docs/preview/midnight.gif" width="100%" alt="The last three seconds of 2026. Clawd and Dot jump together as the last square lights up and both widgets say Happy New Year!">
    </picture>
  </a>
  <br>
  <sub>Simulated midnight · <a href="editions/claude/preview/midnight.gif">Clawd in the terminal</a> · <a href="editions/codex/preview/new-year.gif">Dot in Chinese</a></sub>
</p>

### Make it yours

Drag a widget into place, then right-click it. **Lock position** prevents accidental drags while keeping clicks and hover active. **Always on top** keeps it above other apps. You can use both settings together, and each widget remembers its own choices.

Switch between light and dark, change the scale or pause animations. The clock keeps ticking either way.

---

[Earlier releases](https://github.com/gggchang4/2027countdown/releases) · [Builds & tests](https://github.com/gggchang4/2027countdown/actions/workflows/desktop.yml) · [Report an issue](https://github.com/gggchang4/2027countdown/issues)

An independent fan project. Claude and Clawd belong to Anthropic. Codex and Dot belong to OpenAI.
