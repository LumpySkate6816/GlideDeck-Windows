# GlideDeck Windows

A lightweight native **Win32 wireless mouse, keyboard, and macro receiver** for Windows 10/11 written in pure C# — **no Python, no .NET SDK, and no Visual Studio required**. Compiles in ~1 second using the built-in `.NET Framework` compiler.

> **Current Version:** `v1.0.0`
> **Android Companion:** [GlideDeck-Android](https://github.com/LumpySkate6816/GlideDeck-Android)

---

## Features

- **Zero-Dependency Native Build:** Double-click `build.bat` to compile `GlideDeckHost.exe` directly with Windows' built-in `csc.exe` (`.NET Framework 4.x`).
- **Dual-Channel Low-Latency Input:** Listens on WebSocket TCP (`:8765`) for reliable clicks, text, shortcuts, and macros alongside a 9-byte binary **UDP fast-path** (`:8766`) for pointer moves and scrolling.
- **Smooth Drag & High-Precision Movement:** Uses Win32 `SendInput` with virtual-desktop mapping and continuous cursor tracking so dragging windows, sliders, and tabs stays 1:1 without Enhance Pointer Precision swallowing slow moves.
- **Coalesced UDP Drain & High Priority:** Automatically coalesces any queued UDP packets, runs with high process priority and 1ms scheduler resolution, and avoids background throttling or cursor jumps—even when run as Administrator.
- **Auto-Open Phone Keyboard:** Detects Windows text field focus (via GUI thread caret/class checks, I-beam cursor, and UI Automation) so GlideDeck Android can automatically pop up the phone keyboard when you click an input field.
- **Controls & Diagnostics:** Built-in pointer speed slider, **Raw SendInput** mode toggle, **Fix Firewall** helper, live `Channel / moves/s / max gap` readout, and system tray hide-on-close.

---

## Quick Start

1. Download or extract `GlideDeck-Windows`.
2. Double-click **`build.bat`** — `GlideDeckHost.exe` builds and starts automatically.
3. If prompted by Windows Defender Firewall, allow access on **Private** networks (or click **Fix Firewall** inside the app).
4. Open **GlideDeck Android**, tap **Pair**, enter the `ws://<PC-IP>:8765` URL shown in the window, and tap **Connect** (no pairing code needed on local Wi-Fi).

---

## Requirements & Build Details

- **OS:** Windows 10 or Windows 11 (x64 or x86)
- **Compiler:** Built-in `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (no extra installs needed)
- **Source:** Single self-contained `Program.cs` (~1,680 lines) linking `System.Windows.Forms.dll`, `System.Drawing.dll`, and `System.Web.Extensions.dll`

---

## Running as Administrator

Windows blocks simulated input into elevated windows (such as Task Manager or Admin terminals) unless the receiver is also elevated. Right-click `GlideDeckHost.exe` -> **Run as administrator** when you need full system access; firewall rules for TCP `8765` and UDP `8766` are automatically applied on elevated startup.

---

## License

GlideDeck Windows is open-source software licensed under the **MIT License**. See [`LICENSE`](./LICENSE) for details.

## Repositories

- **Windows Host:** https://github.com/LumpySkate6816/GlideDeck-Windows
- **Android Client:** https://github.com/LumpySkate6816/GlideDeck-Android
