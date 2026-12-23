# ROR — Radeon Overclock Recovery Utility

**Don't let driver crashes slow you down.**

**Version 1.1** · Windows 10/11 x64 · Built for RDNA · With ADLX Engine

ROR is a lightweight Windows utility designed to restore your saved AMD Radeon GPU tuning profile when a driver timeout, unexpected tuning reset, or system restart causes AMD Software: Adrenalin Edition to lose your custom settings.

Instead of repeatedly opening Adrenalin and reimporting your overclock, undervolt, or memory tuning profile, ROR runs quietly in the Windows notification area, watches for GPU fault events, and periodically verifies that your configured tuning still matches your saved profile.

Your settings. Your hardware. Your control.

> **Compatibility:** Radeon RX 7000 series (RDNA 3) is the primary target. Recovery has been user-tested on an RX 7900 XTX. RX 6000 series (RDNA 2) support is implemented for compatible absolute-value XML profiles but requires broader hardware testing. RX 9000 series (RDNA 4) tuning restoration is not enabled in v1.1; its XML and tuning semantics need separate validation.

## Contents

- [Features](#features)
- [How recovery works](#how-recovery-works)
- [Compatibility and requirements](#compatibility-and-requirements)
- [Installation](#installation)
- [First-time setup](#first-time-setup)
- [Dashboard and controls](#dashboard-and-controls)
- [Advanced settings and Tweak Mode](#advanced-settings-and-tweak-mode)
- [Recovery safeguards](#recovery-safeguards)
- [Resource usage and privacy](#resource-usage-and-privacy)
- [Upgrading, resetting, and uninstalling](#upgrading-resetting-and-uninstalling)
- [Testing and troubleshooting](#testing-and-troubleshooting)
- [Technical overview](#technical-overview)
- [Known limitations](#known-limitations)
- [Credits and disclaimer](#credits-and-disclaimer)

## Features

- **Automatic profile recovery:** Restores your saved GPU tuning when monitoring detects a validated, recovery-eligible mismatch.
- **Hybrid crash and reset detection:** Windows GPU timeout events provide fast fault detection, while periodic read-only checks catch silent tuning resets.
- **Native AMD tuning interface:** Uses an ADLX-based command-line engine to read and apply tuning without clicking through the Adrenalin interface.
- **Custom XML import:** Import your existing global Adrenalin tuning profile instead of configuring fixed overclock values in ROR.
- **Persistent settings:** Retains the imported profile, verified GPU binding, preferences, and learned defaults across Windows sessions.
- **Windows startup support:** Launches in the notification area at user sign-in and checks the saved profile after initialization.
- **Live countdowns:** Displays startup, fault diagnostic, restoration, and periodic check timers.
- **Check Now / Restore Now:** Advance the current eligible countdown without bypassing validation safeguards.
- **Manual application:** Apply and verify the imported profile on demand while automatic recovery is paused.
- **Advanced Tweak Mode:** Preserve experimental custom tuning and restore only when the exact learned default values return.
- **Safety protections:** Includes crash-loop protection, GPU identity verification, readback validation, temperature checks, and AMD driver-update awareness.
- **Low-background-activity design:** Event subscriptions and infrequent checks; no continuously running tuning subprocess.
- **In-app instructions and recovery history:** See what the utility is doing and why an operation was accepted, delayed, or blocked.

## How recovery works

ROR separates **reading GPU tuning** from **writing GPU tuning**. Detecting a driver fault alone is not permission to write settings. Before an automatic restoration, the utility re-reads and validates the target card and its current configuration.

### 1. Startup check

When ROR launches armed, it normally waits 90 seconds to give Windows and the graphics driver time to initialize. If it launches paused, the countdown begins when recovery is armed.

- If the active settings match the imported profile, startup completes without writing to the GPU.
- If the active settings require recovery under the selected mode, a separate 60-second restoration countdown begins.
- After the final readback and successful restoration, the startup check is marked **Complete**.
- Regular silent reset monitoring then begins.

The **Check Now** button advances the startup check only. It does not implicitly advance the subsequent restoration countdown.

### 2. Driver timeout recovery

ROR listens for relevant Windows display-driver and Windows Error Reporting events. When a supported GPU timeout is detected, it performs a sequence of read-only tuning checks, since Adrenalin may reset settings only after some delay.

| Diagnostic check | Target time after detection |
| --- | --- |
| Check 1 | Immediately |
| Check 2 | 15 seconds |
| Check 3 | 30 seconds |
| Check 4 | 45 seconds |
| Check 5 | 60 seconds |

The target times are minimums; actual driver query time may delay a check.

If a diagnostic check detects a recovery-eligible mismatch, the remaining checks are skipped and a new **60-second restoration countdown** begins. If all five checks end without a recovery-eligible mismatch, ROR clears the fault indicator and immediately restarts its regular ten-minute silent reset monitoring without a restoration countdown or a GPU write. An interrupted startup check resumes first. An unavailable read is logged rather than treated as a confirmed reset.

At the end of the countdown, ROR performs a fresh readback. It restores the imported tuning only if still needed and permitted by the active mode and safeguards. If the values already match, no write is performed.

In Normal Mode, any validated mismatch can qualify for recovery, including a mismatch following a timeout report without explicit AMD attribution. In Tweak Mode, the exact learned default signature must match.

### 3. Silent reset detection

Some tuning resets occur without a recognizable Windows timeout event. To catch these, ROR checks the configured settings every **10 minutes** while armed, startup-complete, and idle.

- Matching profile: no write; restart the monitoring interval.
- Recovery-eligible mismatch: begin a fresh 60-second restoration countdown.
- Before applying: re-read tuning and confirm the mismatch is still eligible and, for a silent-reset recovery, that its signature has not changed.
- After recovery: verify the full profile and restart monitoring.

ROR compares configured tuning values, not instantaneous GPU clock speed or voltage telemetry.

### Countdown summary

| Countdown | Default duration |
| --- | ---: |
| Startup initialization | 90 seconds |
| Fault diagnostics | Up to five checks at 0, 15, 30, 45, and 60 seconds |
| Restoration delay | 60 seconds |
| Silent reset monitoring | 10 minutes |
| Crash-loop protection | 10 minutes after an automatic write attempt |
| AMD update hold retry | Normally 15 seconds |
| AMD driver stabilization | At least 60 seconds of observed stable readiness |

### Recovery flow

```mermaid
flowchart TD
    A[Armed startup or recurring silent check] --> B[Read configured tuning]
    C[Windows GPU timeout] --> D[Read-only fault diagnostics]
    D --> E{Recovery-eligible mismatch?}
    B --> F{Recovery needed?}
    F -- No --> K[Continue monitoring]
    F -- Yes --> G[60-second restore countdown]
    E -- Yes --> G
    E -- No after five checks --> K
    G --> H[Fresh tuning and GPU validation]
    H --> I{Still eligible and safeguards pass?}
    I -- Yes --> J[Apply saved XML settings and verify]
    J --> K
    I -- No --> L[No write; monitor, hold, or pause as appropriate]
```

## Compatibility and requirements

| Platform or component | Status |
| --- | --- |
| Radeon RX 7000 series / RDNA 3 | Primary target; RX 7900 XTX is user-tested |
| Radeon RX 6000 series / RDNA 2 | Implemented for supported XML exports; broader validation needed |
| Radeon RX 9000 series / RDNA 4 | Tuning import/restoration not yet enabled |
| Windows | Windows 10 or 11, 64-bit |
| Runtime | .NET Framework 4.8 and the Windows C# compiler |
| Driver | Compatible AMD Radeon driver and ADLX runtime |
| Permissions | Administrator account for installation and elevated tuning operations |
| Internet | Required for first-time engine provisioning; not required for monitoring itself |

ROR supports compatible global manual GPU tuning exports containing absolute settings, such as:

- Minimum GPU frequency
- Maximum GPU frequency
- GPU voltage tuning value
- Maximum VRAM frequency
- Supported VRAM timing modes
- Power limit

The exact fields depend on the imported XML and the target GPU. The utility does not guess unsupported tuning semantics, and it does not include a universal preset for every GPU. Custom fan curves are not supported in this version; automatic fan control is left alone. CPU tuning, SmartAccess Memory, BIOS settings, and game-specific graphics settings are outside the application's scope.

## Installation

1. Obtain the v1.1 ZIP package or the complete matching source tree.
2. Extract all files to a local folder. Do not run the installer from inside the compressed archive.
3. Run **`Install.cmd`**.
4. Accept the Windows administrator prompt.
5. Wait for compilation, self-tests, and engine provisioning to complete.
6. Open **ROR — Radeon Overclock Recovery Utility** from the Start menu.

The installer builds the x64 WinForms executable using the Windows .NET Framework compiler. It automatically obtains the compatible RadTune ADLX command-line backend from its upstream GitHub release and checks the package against the SHA-256 digest published in release metadata. A compatible previously verified engine can be reused.

No separate engine setup, project build environment, or Adrenalin GUI automation is required. Setup stops rather than installing an unverified engine when a suitable release or digest cannot be obtained. Digest checking verifies download integrity, not publisher identity or an independent security audit.

Installing ROR does not change GPU tuning.

## First-time setup

### Step 1 — Create and export your profile

Open AMD Software: Adrenalin Edition and navigate to **Performance → Tuning**. Set up your custom GPU tuning, test it for stability, apply the changes, and export your tuning profile to an XML file.

Keep a backup of the original export. Use only a profile appropriate for your particular card and cooling configuration.

### Step 2 — Import the XML

In ROR, select **Import XML** and choose your Adrenalin export.

The imported tuning values are displayed for review. ROR stores its own local copy of the XML, so moving the original export later will not break recovery.

Importing a profile does not apply it to your GPU or automatically arm recovery.

### Step 3 — Verify the profile

With the same exported tuning active in Adrenalin, click **Verify Profile**. ROR compares the imported settings against the driver's configured values, confirms the target GPU and resolves supported memory timing.

If the profile is not already applied, you can use **Apply Profile Now** while paused. An unfamiliar memory timing code must first be verified against the exact active Adrenalin profile; ROR will not guess its mapping.

### Step 4 — Arm recovery

Once the profile is verified and tested, switch **Automatic Recovery** to **ARMED**.

Arming enables the Windows startup entry; you can disable **Start with Windows** separately if preferred. Recovery begins the startup countdown when needed.

### Step 5 — Hide the dashboard

Click **Hide to Tray**, minimize the window, or use the window's close button. ROR continues monitoring in the background.

Double-click the notification-area icon, or select the dashboard from its tray menu, to reopen it.

## Dashboard and controls

| Control | Function |
| --- | --- |
| Automatic Recovery | Right/red is armed; left/gray is paused. Pausing cancels pending automatic recovery. |
| Start with Windows | Controls the current user's Windows sign-in startup entry. |
| Open Adrenalin | Opens AMD Software at the standard installation path; use the Start menu if installed elsewhere. |
| Import XML | Imports and saves a new tuning profile. |
| Verify Profile | Read-only comparison. A repeat verification of an already verified profile does not reset timers or arming merely because tuning matches or differs. |
| Apply Profile Now | While paused, explicitly applies and verifies the saved profile after confirmation. Does not arm automatically. |
| Check Now | Shortens an eligible check countdown to one second. |
| Restore Now | Shortens an eligible restoration countdown to one second. Final validation still applies. |
| Enable Advanced Settings | Shows optional default learning and Tweak Mode controls. |
| Learn / Relearn Default Settings | Captures the current verified card's exact stock values while paused. |
| Tweak Mode (Advanced) | Restores only the exact learned default signature, preserving other custom changes. |
| Instructions | Opens the detailed in-app guide. |
| Hide to Tray | Hides the dashboard without ending monitoring. |
| Reset Settings | Clears ROR's profile, learned defaults, and preferences after confirmation. Does not change the GPU. |
| End Program | Terminates ROR; monitoring resumes only on manual launch or enabled Windows startup. |

**Check Now** and **Restore Now** are disabled while paused, during active engine operations, or during an update safety hold. New GPU faults may supersede a pending request. A pause can cancel a write before it begins, but cannot interrupt an ADLX write already in progress.

## Advanced settings and Tweak Mode

ROR has two recovery modes:

| Behavior | Normal Mode (default) | Tweak Mode (Advanced) |
| --- | --- | --- |
| Requires learned default values | No | Yes |
| Active tuning matches saved XML | No write | No write |
| User makes a different custom tuning adjustment | Eligible for restoration | Preserved |
| Exact learned defaults return | Eligible for restoration | Eligible for restoration |
| Arbitrary mismatch after a driver fault | Eligible for restoration | Preserved unless exact defaults match |

All eligible restorations still require revalidation and the normal safeguards.

### Enable Tweak Mode

1. Import and verify your custom XML.
2. Pause automatic recovery.
3. Enable Advanced Settings.
4. In Adrenalin, select **Default** tuning.
5. Use **Learn Default Settings** and confirm that the default profile is active.
6. Use **Apply Profile Now** to restore the imported profile.
7. Enable Tweak Mode and arm automatic recovery.

Learned defaults are saved locally, including when Advanced Settings or Tweak Mode is turned off. Restarting ROR or powering off the computer does not erase them.

Disabling Advanced Settings returns to Normal Mode enforcement. Re-enabling Advanced Settings does not automatically turn Tweak Mode back on. The baseline remains available if it still belongs to the verified GPU and imported profile.

A new profile, incompatible binding, or changed defaults after a driver update may require learning the baseline again. A baseline is an exact signature of the verified XML-owned fields, not a heuristic estimate of stock tuning.

## Recovery safeguards

### Crash-loop protection

An unstable tuning profile could cause a repeated crash-and-restore cycle. ROR records the time of an automatic write attempt before applying tuning.

If another unattended restoration is requested within ten minutes, ROR pauses protection instead of repeatedly applying a potentially problematic profile. The attempt record persists across application restarts. An interrupted write also requires review before recovery can resume.

After checking the GPU and tuning, the user can deliberately re-arm a verified profile. A successful manual application does not impose a new ten-minute wait before arming.

### AMD driver updates

ROR distinguishes recognized AMD GPU driver or Adrenalin installation activity from ordinary unrelated Windows updates.

The guard checks AMD installer/cleanup activity, the verified GPU's device status and installation state when available, and its driver version. When a relevant update or driver transition is observed, ROR enters a safety hold while remaining armed. Automatic tuning writes are deferred until the driver has been observed ready for a stable interval.

A driver version change alone does not permanently disarm recovery. The same GPU and engine must still validate, and the imported profile must remain compatible. Changed factory defaults may require relearning in Tweak Mode.

The guard is best-effort and cannot guarantee exclusive access against an installer that begins after the final validation. For maximum protection, manually pause ROR during AMD driver installation and resume after the update is complete.

### Additional protections

- Confirms the expected, uniquely identified GPU and verified engine checksum.
- Checks complete, valid tuning readback before restoration.
- Requires valid hotspot telemetry and blocks a write above the utility's 90°C hotspot threshold.
- Cancels a pending automatic write when superseded by a newer fault or pause.
- Checks AMD installation activity again immediately before writing.
- Reads all intended values back after the engine command.
- Pauses on invalid or mismatched post-write readback rather than retrying blindly.
- Pauses after two consecutive failed periodic tuning checks.

These checks reduce the likelihood of an inappropriate restoration, but cannot prove that an overclock is stable. The utility cannot make unstable hardware settings safe.

## Resource usage and privacy

ROR is designed to stay unobtrusive:

- Windows event subscriptions instead of continuous event-log polling.
- A ten-minute read-only tuning check when armed and idle.
- Short-lived backend processes only when a tuning operation is required.
- No permanently resident RadTune subprocess.
- Dashboard refresh timers only while visible and relevant.
- No ROR telemetry transmission or background engine updater.
- No routine log heartbeat or successful idle-poll log writes, except when relevant state such as driver version changes.
- Bounded event buffering and rotating recovery history.

The imported XML, tuning metadata, learned defaults, and recovery history are stored locally.

```text
%LOCALAPPDATA%\RadeonRecovery\
    settings.xml
    recovery.log
```

The log rotates at approximately 2 MiB and retains one previous file. During first-time installation, the installer uses GitHub to obtain the engine. No profile or recovery log is uploaded by ROR.

Actual RAM and CPU usage depend on Windows, driver behavior, and active operations; long-duration profiling and leak validation on a wider range of hardware remain ongoing.

## Upgrading, resetting, and uninstalling

### Upgrade

1. End the previous version of ROR (or Radeon Recovery) from the dashboard or tray menu.
2. Extract the complete new package.
3. Run `Install.cmd`.
4. Reopen ROR and re-verify/re-arm if prompted.

The installer retires older app shortcuts and startup entries as appropriate, preserving the locally saved profile and history. If an old pinned shortcut still uses a cached icon, unpin it and pin the updated ROR application.

### Reset ROR only

Use **Reset Settings** and confirm the prompt. ROR clears its saved XML copy, learned stock baseline, advanced preferences, arming state, and Windows startup preference. The original Adrenalin export, recovery history, and active GPU tuning are not changed.

### Uninstall

1. End ROR, waiting for any active engine operation to finish.
2. Run `Uninstall.cmd` from the extracted package.
3. Type `YES` when prompted.

This removes the installed utility, its Start menu shortcut, and its current-user startup task and entry. Local profile data and recovery history remain for possible future use.

## Testing and troubleshooting

### Quick functional test

Use an already-tested tuning profile and close any important unsaved work. There is no need to deliberately cause a GPU crash to test the utility.

1. Verify and arm your imported profile in Normal Mode.
2. Wait for the startup check to complete.
3. Select Default in Adrenalin.
4. Click **Check Now** in ROR.
5. Confirm a new 60-second countdown appears and the button changes to **Restore Now**.
6. Allow the countdown to finish or explicitly advance it.
7. Confirm all imported settings match in Adrenalin and recovery history reports successful restoration.

For independent repeat recovery tests, review the result and deliberately pause/re-arm between tests so that the ten-minute crash-loop protection does not block the next intended test. To test crash-loop protection itself, leave the utility armed between the two recovery requests.

### Common issues

| Symptom | What to check |
| --- | --- |
| Recovery pauses with “Crash-loop cooldown still active” | A previous automatic write attempt occurred within ten minutes. Check stability and the history before deliberately re-arming. |
| Profile will not verify | Apply the exact exported tuning, confirm the correct GPU and memory timing, then verify again. |
| Driver update safety hold | Wait for AMD installation and driver initialization to complete. Review the history if the hold persists. |
| Tweak Mode will not restore a changed profile | This is expected unless the active values exactly match the learned defaults. |
| Tweak Mode is unavailable | Verify the profile and learn valid stock values while paused. |
| Adrenalin fails to open from ROR | Launch AMD Software from the Windows Start menu. Recovery itself does not require its GUI to be open. |
| Engine unavailable or setup fails | Confirm network access, compatible x64 release availability and the Windows .NET Framework compiler; rerun the installer. |
| No fault event was detected | A failure may not produce a matching Windows log event. Check the next silent-reset poll and the event monitor status. |
| Write blocked or readback mismatch | Review recovery history, check the GPU/driver and supported XML fields, and do not repeatedly apply a rejected profile. |
| Unexpected taskbar icon | Unpin the old shortcut and pin the newly installed ROR application. |

### Reporting an issue

If reporting a reproducible bug in the repository's Issues section, include:

- ROR version and AMD graphics driver version
- Windows version and exact graphics card model
- Whether Normal Mode or Tweak Mode was enabled
- Steps to reproduce, expected behavior, and actual behavior
- Relevant timestamped recovery-history lines
- Whether the issue occurred on startup, after a crash, during polling, or during a driver update

Only share the minimum relevant log excerpts or XML fields. Review them for identifying information and private paths before publishing.

### Validation status

The installer runs non-hardware self-tests for XML decoding, icon embedding, tray minimize/reopen behavior, layout, startup and polling schedules, two-stage countdowns, advanced-mode persistence, fault sequence decisions, driver-update hold logic, and other recovery rules.

User testing on a Radeon RX 7900 XTX has demonstrated successful profile restoration, verification, startup recovery, and crash-loop protection. This does not certify all board variants, drivers, Windows configurations, or GPU generations.

## Technical overview

- **Language:** C#
- **Interface:** Windows Forms (.NET Framework)
- **Tuning backend:** RadTune CLI using AMD ADLX
- **Configuration:** Local XML
- **Monitoring:** Windows Event Log subscriptions and scheduled read-only ADLX queries
- **Startup:** Current-user Windows startup entry with an elevated on-demand scheduled task
- **Installer:** Windows batch and PowerShell scripts

The event monitor uses the Windows System Display event 4101 and relevant Application Windows Error Reporting event 1001 entries for LiveKernelEvent codes 117 and 141. Unattributed GPU timeout reports can start diagnostic reads; the event by itself does not authorize GPU writes.

The distributed source layout is:

```text
ROR/
├── Install.cmd
├── Install.ps1
├── EngineSetup.ps1
├── Uninstall.cmd
├── README.txt
├── README.md
├── assets/
│   └── RadeonRecovery.ico
└── src/
    ├── App.cs
    ├── Core.cs
    └── SelfTest.cs
```

- `App.cs`: dashboard, notification tray, application orchestration, Windows monitoring, and recovery scheduling.
- `Core.cs`: tuning XML parsing, settings persistence, backend validation, mode rules, update guard logic, and timers.
- `SelfTest.cs`: installer-executed regression tests.
- `EngineSetup.ps1`: engine selection, download integrity checks, and provisioning.

## Known limitations

- Recovery is not guaranteed for every GPU crash. A full system lockup, reboot, or failure without a matching event may leave only startup or periodic monitoring available.
- RX 9000 series restoration requires separate validation of its tuning semantics. Generic Windows timeout detection is not proof of tuning compatibility.
- Unsupported XML schemas, manually configured fan curves, ambiguous GPU bindings, and unfamiliar tuning domains may be rejected.
- An AMD driver may clamp or reject certain requested values. A mismatched readback causes ROR to pause rather than claim success.
- The same graphics card model can have different stable settings. ROR restores your profile; it does not automatically find a stable or optimal overclock.
- A compatible driver update generally requires no ROR update, but changes to Adrenalin exports, ADLX behavior, or the backend interface may require one.
- The release is hardware-tested on a limited configuration; broader compatibility and extended resource testing are still needed.

## Credits and disclaimer

ROR uses the AMD [ADLX SDK](https://gpuopen.com/adlx/) through [RadTune](https://github.com/banorz/radtune), a third-party CLI developed by banorz. Thanks to the developers of both projects for enabling programmatic Radeon tuning.

Further reading:

- [AMD Software: Adrenalin Edition performance tuning](https://www.amd.com/en/resources/support-articles/faqs/DH3-020.html)
- [Microsoft — Timeout Detection and Recovery (TDR)](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/timeout-detection-and-recovery)
- [AMD ADLX compatibility documentation](https://gpuopen.com/manuals/adlx/programming-with-adlx/adlx-programming-guide/specifications/compatibility/)

ROR is an independent utility and is not produced by, affiliated with, or endorsed by AMD or Microsoft. Product names and trademarks belong to their respective owners. Third-party components remain subject to their own licensing terms.

Overclocking and undervolting can cause instability, application crashes, data loss, or hardware damage and may affect warranty coverage. Automatic restoration does not establish that a profile is stable. Use only tuning settings you have tested, and pause recovery if you suspect a profile is responsible for recurring faults.

---

**ROR — Built for RDNA. With ADLX Engine.**

*Don't let driver crashes slow you down.*
