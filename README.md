<p align="center">
  <img src="docs/images/icon.png" width="128" alt="Wireless ADB Reconnect icon">
</p>

<h1 align="center">Wireless ADB Reconnect</h1>

<p align="center">
  <b>Auto-reconnect wireless debugging (ADB over Wi‑Fi) on macOS &amp; Windows.</b><br>
  A menu bar / tray app that finds <i>why</i> your wireless adb dropped, tries the fixes in order, and remembers what worked.
</p>

<p align="center">
  <a href="../../releases/latest">Download</a> ·
  <a href="README.ko.md">한국어</a> ·
  <a href="#how-it-works">How it works</a> ·
  <a href="#troubleshooting">Troubleshooting</a>
</p>

---

## Why

Android 11+ **wireless debugging** is great until it isn't:

- the connection drops and `adb devices` is empty again,
- the **port changes** every time wireless debugging restarts,
- the phone's **IP changes** when it hops between Wi‑Fi networks or bands,
- another tool's adb (Android Studio, scrcpy, vendor tools) kills your server with a **version mismatch**,
- on macOS, an adb server started by the wrong process gets `No route to host` because of **Local Network privacy**.

The usual fix is `adb kill-server`, start it again, look up the new IP:port, `adb connect …` — over and over.
**Wireless ADB Reconnect does that for you in one click (or automatically at login) and tells you the cause.**

## Features

- **One click to reconnect** — *Reconnect* in the menu bar panel (macOS) or a click on the tray icon (Windows), or just open the app again.
- **Status at a glance** — the menu bar / tray icon shows ⚪ gray waves when connected, 🔴 red waves when disconnected (gray stays readable on both light and dark menu bars and taskbars).
- **Menu bar panel (macOS)** — click the icon for a card-style panel: status and the phone's IP:port (one-click copy), the connected phone's name and Android version, *Screen mirroring* with its options, *Pair phone* and *Diagnostics*. Right-click (or Control-click) the icon for the full menu with shortcuts.
- **Diagnoses the cause** — who owns the adb server, Local Network permission (macOS), phone visible over mDNS, current IP:port, `offline` / `unauthorized` devices, adb version conflicts, Public network profile (Windows), pairing lost.
- **Tries fixes in order, learns** — stops at the first one that works and tries it first next time.
- **QR pairing** like Android Studio, plus pairing-code fallback. Retries automatically if the phone's IP changes mid-pairing.
- **Lost pairing, detected** — if the phone drops this computer from *Paired devices* (Android does this on its own after 7 days without a connection), the app says so within seconds and opens the QR window. Pairing again clears this computer's old records for that phone, and once connected the app turns off the phone's 7-day expiry (same as *Disable adb authorization timeout* in Developer options).
- **Screen mirroring** — *Start screen mirroring* (macOS ⌘M, Windows tray menu or `WirelessADBReconnect.exe --mirror`) shows and controls your phone on the computer via [scrcpy](https://github.com/Genymobile/scrcpy). It reuses the wireless connection and adb server the app keeps alive, so scrcpy never kills the server. If the phone is disconnected it reconnects first. Options: quality, audio, always on top, turn phone screen off, record.
- **Setup wizard** — installs Google's official **platform-tools (~15 MB)** if adb is missing (or Android Studio, if you prefer), installs the app, sets launch-at-login, and asks whether to also install scrcpy for screen mirroring (Windows: GitHub release zip ~11 MB; macOS: Homebrew). Steps already done are skipped.
- **In-app updates** — checks for a new version once a week; choose *Update* in the menu to download, replace and relaunch. The download is installed only if its checksum and signature (same developer; Apple notarization on macOS) match.
- **Native and tiny**
  - macOS 13+: Swift / SwiftUI, signed & notarized
  - Windows 10/11: single signed `.exe` (~0.7 MB) on built-in .NET Framework 4.8, **x64 and ARM64**

> The UI follows your OS language: **English, Korean, Japanese, Simplified Chinese, Traditional Chinese**. Any other language shows English.

## Screenshots

<img src="docs/images/mac-en-panel.png" width="360" alt="macOS menu bar panel">

| macOS | Windows |
|---|---|
| ![macOS setup — adb](docs/images/mac-en-setup-1.png) | ![Windows setup — adb](docs/images/windows-en-setup-1.png) |
| ![macOS setup — QR pairing](docs/images/mac-en-setup-4.png) | ![Windows setup — QR pairing](docs/images/windows-en-setup-3.png) |
| ![macOS setup — connected](docs/images/mac-en-setup-5.png) | ![Windows setup — connected](docs/images/windows-en-setup-4.png) |

## Install

Download from [**Releases**](../../releases/latest).

### macOS (13 Ventura or later)
1. Unzip `WirelessADBReconnect-x.y.z-mac.zip` and open **Wireless ADB Reconnect**.
2. Follow the wizard → **Install & continue** moves it to `/Applications` and relaunches.
3. On the **Local Network** step, click **Allow** when macOS asks (needed to reach your phone).
   - If you chose *Don't Allow* before, click **Turn on in System Settings**. A small guide opens next to Settings showing where the switch is, and the app reconnects as soon as you turn it on.
   - The app uses the network only from the Applications folder — running it from another location would add a second entry for the same app to the permission list. Updates keep the same entry, and after uninstalling and reinstalling there is still only one.

### Windows (10 / 11, x64 or ARM64)
1. Run `WirelessADBReconnect-x.y.z-windows.exe` (code-signed with an EV certificate, publisher **LaonCross Inc.**).
2. Follow the wizard → installs to `%LOCALAPPDATA%\Programs\Wireless ADB Reconnect`, Start menu, optional desktop shortcut and launch at login.
3. Uninstall from **Settings → Apps**.

### First time on a computer: pair your phone
On the phone: **Settings › Developer options › Wireless debugging › Pair device with QR code**, then scan the QR shown by the app. Same Wi‑Fi required.

## How it works

The app owns its adb server (`adb nodaemon server` as a child process), so the server always has the app's network permission. When you reconnect:

1. **Diagnose** — devices and their states, who owns port 5037, phone discovery over mDNS and a TCP reachability test, network profile.
2. **Try, in order, stop at the first success:**

   | # | Strategy | Fixes |
   |---|---|---|
   | 1 | `adb reconnect offline` | device stuck `offline` |
   | 2 | keep server, `adb connect <IP:port from mDNS>` | port / IP changed |
   | 3 | restart the app-owned server, wait for auto-connect, then connect | stale or foreign server, version mismatch |
   | 4 | restart with the other mDNS backend | adb's mDNS not finding the phone |

   *(macOS)* Without Local Network permission it doesn't try, and shows where to turn it on in System Settings.

3. **Remember** the strategy that worked and try it first next time.
4. **Tell you** — a notification with the result, or the most likely cause and what to do.

**Screen mirroring**: scrcpy is launched with `ADB=<the adb this app uses>` and `-s <wireless device>`. So it mirrors over Wi‑Fi even when USB is also plugged in, and scrcpy's own adb (a different version) cannot kill the server. If scrcpy is missing, turn on *Also install screen mirroring (scrcpy)* in the Settings wizard: Windows downloads the official release zip to `%LOCALAPPDATA%\Wireless ADB Reconnect\scrcpy`, macOS runs `brew install scrcpy`. On Windows, `WirelessADBReconnect.exe --mirror` starts (or stops) mirroring — handy for a desktop shortcut.

Logs: macOS `~/Library/Logs/wireless-adb-reconnect.log` (mirroring: `-mirror.log`) · Windows `%LOCALAPPDATA%\Wireless ADB Reconnect\adb-revive.log` (mirroring: `mirror.log`)

## Troubleshooting

| Symptom | Likely cause | What to do |
|---|---|---|
| `No route to host` on macOS, phone visible | adb server started by a process without **Local Network** permission | Let the app own the server (reconnect from the app); allow it in *System Settings › Privacy & Security › Local Network* |
| "Phone not visible" | wireless debugging off, screen off / power saving, different Wi‑Fi, mDNS blocked | Open *Wireless debugging* on the phone; same Wi‑Fi; on Windows set the network to **Private** |
| `failed to authenticate` / `CERTIFICATE_UNKNOWN`, *Pairing needed again* | the phone removed this computer (Android does it after 7 days without a connection) or it was never paired | The app opens the *Pair again* window → scan the QR |
| keeps dropping after the phone switches Wi‑Fi | phone IP changes (randomized MAC) | Use the phone's device MAC for that Wi‑Fi, or a DHCP reservation |
| `doesn't match this client` | another adb (Android Studio, scrcpy…) | The app uses the Android SDK's adb first to avoid this |
| Mirroring ends suddenly | wireless debugging dropped during mirroring | Start mirroring again: it reconnects first, then mirrors |
| "scrcpy is required" | scrcpy not installed | Settings › step 2 › *Also install screen mirroring (scrcpy)* (macOS needs Homebrew) |

More (in Korean): [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md)

## Build from source

**macOS** (Xcode command line tools)
```bash
./mac/build_app.sh                                  # → dist/Wireless ADB Reconnect.app
NOTARY_PROFILE=<notarytool profile> ./mac/build_app.sh   # sign with Developer ID + notarize
```

**Windows** (.NET SDK on Windows)
```powershell
dotnet build windows\WirelessAdbReconnect\WirelessAdbReconnect.csproj -c Release
```

```
mac/        Swift menu bar app (main.swift: diagnosis & strategies, Setup.swift: SwiftUI wizard & pairing, Mirror.swift: scrcpy mirroring, Panel.swift: menu bar panel, Permission.swift: Local Network permission check & guide, Pairing.swift: lost-pairing detection & pairing records)
windows/    C# tray app (Reviver.cs: diagnosis & strategies, WPF wizard & pairing, Mirror.cs: scrcpy mirroring, Pairing.cs: lost-pairing detection & pairing records)
assets/     icons (regenerate all with ./assets/make_icons.sh)
docs/       plan, troubleshooting, screenshots
```

## Privacy

Everything runs locally. The only network access besides your phone is downloading Google's platform-tools and scrcpy's release zip (GitHub), and only if you choose to install them.

## License

[MIT](LICENSE)

<sub>Keywords: wireless adb, adb wifi, adb over wifi, wireless debugging, auto reconnect, adb disconnect, adb connect port changed, android, macOS menu bar, Windows tray, scrcpy</sub>
