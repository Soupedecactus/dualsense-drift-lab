<div align="center">

<img src="assets/logo.svg" width="112" height="112" alt="DualSense Drift Lab logo">

# DualSense Drift Lab

**Measure your DualSense stick drift at 250 Hz, find out *why* it drifts, and fix it with data instead of guesswork.**

[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](#-quick-start)
[![C#](https://img.shields.io/badge/C%23-.NET%20Framework%204.8-512BD4?logo=dotnet&logoColor=white)](DualSense-Drift-Lab/src)
[![Python](https://img.shields.io/badge/Python-3%20stdlib%20only-3776AB?logo=python&logoColor=white)](DualSense-Drift-Lab/src/analyze.py)
[![Dependencies](https://img.shields.io/badge/dependencies-0-success)](#-quick-start)
[![License: MIT](https://img.shields.io/badge/license-MIT-yellow.svg)](LICENSE)

[The story](#-the-story) · [Results](#-results) · [Features](#-features) · [Quick start](#-quick-start) · [Safety](#%EF%B8%8F-safety-first) · [Docs](#-documentation) · [🇫🇷 Français](README.fr.md)

<img src="assets/drift-before-after.svg" width="820" alt="Left stick distance from centre: 21.6 % before, 0.6 % after re-centring">

</div>

---

## 📖 The story

Characters kept walking **to the right on their own** in every PC game: The Last of Us Part I and II, GTA V, Rocket League. The usual fix is a bigger deadzone. This project measured the problem first.

1. **Raw USB reports, 97,500 samples at rest.** The left stick's X axis sat at **155** instead of the nominal **127.5**, which is about 22 % of full tilt, with almost no noise. That points to a stable offset, not random wear noise.
2. **The offset lives inside the controller.** After a full power-off it came back identical. Reading the controller's internal stick calibration showed a left‑X centre of **1522**, while the middle of its own range is **2033**. A previous calibration tool had stored a bad centre.
3. **A RAM-only re-centring test came first.** Nothing was saved to the controller at that stage. The left stick dropped from **21.7 % to 0.55 %** at rest.
4. **Then the result was validated with guided tests.** You flick both sticks in 8 directions, release them quickly and slowly, and press **R1** once your thumbs are off, so your own fingers are never counted as drift.
5. **Only then was the fix saved to the controller**, with one guarded save cycle and a full backup of the original values. After a full power-off, all 12 values read back identical: **the fix stuck**.

> **Takeaway:** some "stick drift" is not worn hardware. It can be a **bad calibration stored in the controller**. Measure before you buy a new controller or crank up deadzones.

## 📊 Results

<div align="center">
<img src="assets/stick-map.svg" width="820" alt="Where the left stick settles: before, around LX 155; after, centred">
</div>

| Left stick, deviation from centre | Before | After | Change |
|---|---:|---:|---:|
| Controller resting on the desk | 21.6 % | **0.6 %** | −97 % |
| 30 s rest after a 3‑minute workout | 19.8 % | **2.8 %** | −86 % |
| 16 thumb‑off returns (RMS, R1‑confirmed) | 20.3 % | **2.0 %** | −90 % |
| At rest after the permanent save **and a full power‑off** | 21.6 % | **1.7 %** | −92 % |

All figures come from real USB HID captures at ~250 Hz (`tools/make_figures.py` rebuilds the charts from the captures).

**What it did *not* fix, reported honestly:**
- The resting point still depends a little on the direction you release from (±3 counts). That is mechanical and no calibration can remove it.
- Brief spikes remain, for example one jump of 12 counts in 8 ms, consistent with a worn contact.
- The right stick was already fine (1.9 %). Its R1-confirmed returns read 2.2 % after versus 1.6 % before, which is within the noise of the 8-bit output.

## ✨ Features

| | |
|---|---|
| 🎯 **Real signal, no layers** | Reads the physical USB HID interface directly (`054C:0CE6`, MI_03). Steam Input, DS4Windows and the game are not in the path. |
| 📈 **250 Hz recorder** | Rest captures of 30 s, 60 s and 5 min, reconnect detection, CSV + JSON metadata, sequence-gap checks. |
| 🕹️ **Guided test course** | A 50-step on-screen course with 8 directions, quick and slow returns, circles, sweeps, holds and micro-moves, driven by the controller itself. |
| 🖐️ **R1 "thumbs off" tagging** | You mark the exact moment you let go, so analysis separates real drift from your own finger. |
| 🔬 **18 correction models compared** | Translation, axial and radial deadzones, ellipse, hysteresis, median, Kalman, low-pass and more, replayed on the *same* gestures. Each one is scored on residual drift **and** on how much small intended movement it eats. |
| 🧠 **Internal calibration inspector** | Reads the 12 stick calibration values and the memory lock state, three times with alternating checks to catch stale replies. Read-only. |
| 🛡️ **Guarded re-centring** | A RAM-only trial first, then an optional single permanent save, each with backups, typed confirmation and simulated tests. |
| 🪶 **Zero dependencies** | C# compiled with the .NET Framework that ships with Windows, plus standard-library Python. |

## 🖼️ Screenshots

<div align="center">
<img src="assets/screenshots/guided-start.png" width="49%" alt="Guided course, start screen">
<img src="assets/screenshots/guided-move.png" width="49%" alt="Guided course, both sticks to the right">
</div>

## 🔁 How it works

```mermaid
flowchart LR
    A[🎮 DualSense<br/>USB] -->|HID 250 Hz| B[Recorder<br/>rest captures]
    A --> C[Guided course<br/>+ R1 tagging]
    A -->|read-only| D[Snapshot<br/>12 internal values]
    B & C --> E[analyze.py · study.py<br/>18 models compared]
    D --> F{Stored centre<br/>wrong?}
    E --> F
    F -->|yes| G[CenterTrial<br/>RAM only]
    G -->|re-measure| E
    G -->|owner says go| H[FlashCenter<br/>one save cycle]
    F -->|no, wear| I[Software deadzone<br/>or hardware repair]
```

## 🚀 Quick start

> Requirements: Windows 10/11, a DualSense (`054C:0CE6`) **plugged in over USB**, and Python 3 for the offline analysis. Nothing to install: `build.cmd` uses the C# compiler bundled with Windows.

```bat
git clone https://github.com/Soupedecactus/dualsense-drift-lab.git
cd dualsense-drift-lab\DualSense-Drift-Lab
build.cmd

:: 1. Is the controller visible? (prints live axes)
bin\Recorder.exe probe

:: 2. Leave the controller flat, thumbs off: 30 s, 60 s and 5 min rest captures
bin\Recorder.exe rest

:: 3. Guided 3-minute course (window opens, start with Cross)
bin\Parcours.exe

:: 4. Offline analysis of any capture
python src\analyze.py captures\<capture>.csv
```

If `LX`/`LY` at rest are far from 127‑128 and stay there after a power-off, you are probably looking at a **stored calibration offset**, not just wear.

### The tools

| Tool | What it does | Touches the controller? |
|---|---|---|
| `Recorder.exe` | 250 Hz captures, rest series, reconnect test | Read-only |
| `Parcours.exe` | 50-step guided course | Read-only |
| `Controle.exe` | R1-confirmed release test | Read-only |
| `Compare.exe` | Replays captures through 18 correction models | No (offline) |
| `Snapshot.exe inspect` | Reads the 12 internal calibration values and the lock state | Read-only |
| `CenterTrial.exe` | One RAM-only centre pass | Writes RAM ⚠️ |
| `FlashCenter.exe` | One permanent save of the RAM calibration | Writes NVS ⚠️ |
| `analyze.py`, `study.py`, `witness.py` | Offline statistics, train/test splits, paired returns | No |

## 🛡️ Safety first

Writing to a controller's memory can make things worse, and there is no factory reset. The lab is built around that:

- **Read-only by default.** The recorder, course and analysis never send a write command.
- **Writes are isolated.** They live in two separate executables, are never linked into the other tools, and each run asks for a typed confirmation.
- **Locked to one controller on purpose.** `CenterTrial` and `FlashCenter` refuse to run unless the firmware, board revision **and** the 12 calibration values exactly match the controller that was measured. They are a documented case study, **not a one-click fixer**. Adapting them to your controller means re-doing the measurements and editing the expected values.
- **Backups before anything.** All 12 values are read three times, compared and saved locally first.
- **One save cycle, always re-locked.** Unlock is sent once and lock is always sent afterwards, even after an error (retried at most once). Any unexpected final state aborts loudly.
- **Tested without hardware.** `tests/` simulates disconnects, bad replies, low battery, a moving stick and a stuck lock.
- **Privacy.** No serial numbers, MAC addresses or device paths are stored in reports. Captures stay local (`.gitignore`).

> ⚠️ **Use at your own risk.** If you just want to try a calibration, the community tools credited below have a much larger user base. Bluetooth is deliberately not supported for writes.

## 📚 Documentation

The detailed research notes are in French:

| Document | Content |
|---|---|
| [HID_PROTOCOL.md](DualSense-Drift-Lab/HID_PROTOCOL.md) | Feature reports, calibration commands, NVS lock model, GO/NO-GO criteria |
| [HARDWARE_DIAGNOSIS.md](DualSense-Drift-Lab/HARDWARE_DIAGNOSIS.md) | The measured controller: internal values, interpretation |
| [RESEARCH.md](DualSense-Drift-Lab/RESEARCH.md) | Method: series, metrics, deadzone theory |
| [DECISIONS.md](DualSense-Drift-Lab/DECISIONS.md) | Timestamped log of every decision |
| [SOURCES.md](DualSense-Drift-Lab/SOURCES.md) · [REPOSITORIES.md](DualSense-Drift-Lab/research/REPOSITORIES.md) | Rated sources and an audit of existing projects |

## 🙏 Credits

This work stands on public research:
- [**dualshock-tools**](https://github.com/dualshock-tools/dualshock-tools.github.io), the reference for DualSense calibration commands
- **sense-calibrator**, for its conservative safety model and open hardware checks
- The Linux [`hid-playstation`](https://github.com/torvalds/linux/blob/master/drivers/hid/hid-playstation.c) driver, for the report formats

## 📄 License

[MIT](LICENSE). *DualSense and PlayStation are trademarks of Sony Interactive Entertainment. This project is not affiliated with or endorsed by Sony.*

<div align="center">

**If this saved you from buying a new controller, a ⭐ helps others find it.**

</div>
