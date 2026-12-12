# WallpaperEngine-download-Fix

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

> Fixes the bug where Steam keeps downloading Workshop content that was subscribed by
> **other accounts** sharing the same Steam library. Single-file Windows tool, offline, no telemetry.

**中文说明 → [README.md](README.md)**

![Screenshot](preview.png)

---

## The problem

Your Steam downloads page is stuck on a huge "Workshop content" item (10+ GB) that restarts
over and over. It never finishes, it fills your drive, and you cannot find those items under
*Subscribed* in the Workshop.

**Root cause:** `appworkshop_<appid>.acf` lives in the **library folder**, not in `userdata`,
so it is shared by every account that ever used that library. It accumulates subscription
entries from all of them — each tagged with a `subscribedby` account ID. On startup Steam
queues every pending entry in that file without checking who it belongs to.

So other people's subscriptions become your download task. And if the disk is nearly full,
it turns into a loop:

```
disk full → write fails → download aborted → validation marks half-written files as corrupt
→ re-download → write fails again
```

## Download

Grab it from **[Releases](https://github.com/SwetyCC/WallpaperEngine-download-Fix/releases)**:

| Asset | Contents |
| --- | --- |
| `WallpaperEngine-download-Fix.exe` | The app, single file, double-click to run (built by CI) |
| `SHA256.txt` | Checksum for the exe above |

Windows 7 SP1+ (.NET Framework 4.x). Portable, no installer. **Administrator rights are required** (the UAC prompt on launch): the app writes `appworkshop_*.acf` inside the Steam library and deletes folders under `content`.

**Source:** use `Source code (zip)` at the bottom of any release page, or `git clone` this repo.

**Changelog:** [CHANGELOG.md](CHANGELOG.md).

## Usage

1. Run the exe. On first launch you must read and accept the disclaimer.
2. The **Overview** page scans every Steam library; the status card at the top goes green
   ("everything is fine") or red ("N foreign subscriptions found").
3. If something is wrong, click **一键修复 (Fix)** in the top-right corner and confirm.
4. To inspect individual items, switch to **Wallpapers** in the sidebar.

Four pages, one sidebar:

| Page | Purpose |
| --- | --- |
| Overview | Status, ownership bar, stats, library table, one-click fix |
| Wallpapers | Thumbnails, owner account, size, bulk actions |
| Log | What this run did |
| Settings | Scan scope, account ID, light/dark appearance |

Shortcuts: `F5` rescans, `Ctrl+1/2/3/4` switch pages.

Light and dark appearances are both included; every colour pair was checked against
WCAG AA (4.5:1) and the choice is remembered.

The **"仅 Wallpaper Engine"** switch lives under Settings and limits the scan to `appid 431960`.

## What it does

- Scans `steamapps\workshop\appworkshop_*.acf` in every Steam library
- Identifies entries that are *not installed* **and** whose `subscribedby` is not you
- One-click fix: remove those entries, zero `NeedsUpdate` / `NeedsDownload`,
  delete the `downloads\<appid>` staging folder
- Backs up the acf as `<name>.<timestamp>.bak` before touching it
- Reads `logs\content_log.txt` to detect the "same N files corrupt every few minutes" loop

## What it does not do

- Does not change or cancel any **server-side** subscription
- Does not download, upload or redistribute Workshop content
- Does not touch installed content under `content\<appid>`
- Does not bypass DRM, patch games, or inject into processes
- No network access, no telemetry

## Build from source

```powershell
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /codepage:65001 /optimize+ `
      /out:WallpaperEngine-download-Fix.exe WallpaperEngine-download-Fix.cs
```

`/codepage:65001` is required, otherwise the Chinese UI strings are parsed as ANSI and turn
into mojibake.

## Diagnostics

Build a console variant by switching `/target:winexe` to `/target:exe`, then:

```powershell
doctor-console.exe /selftest -
doctor-console.exe /uitest -
doctor-console.exe /dirprobe
```

## Limitations

- Workshop content only, not game installs
- If that other account logs in again on this machine, its subscriptions come back
- Loop detection only looks back 2 hours
- The exe is unsigned, so SmartScreen may warn about an unknown publisher

## Disclaimer

Read [DISCLAIMER.md](DISCLAIMER.md) (Chinese). In short: unofficial, not affiliated with Valve /
Steam / Wallpaper Engine; it only edits local cache files and never server-side subscriptions;
provided "as is" without warranty; you use it at your own risk.

## License

[MIT](LICENSE)

## Credits

Built with the help of an AI coding assistant (DeepSeek Harness).
