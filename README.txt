ROR  |  Radeon Overclock Recovery Utility  |  Version 1.1
Windows 10 / 11 x64 · .NET Framework 4.8 · administrator account
Don’t let driver crashes slow you down.

WHAT IT DOES
The custom crimson ROR cube logo appears in the dashboard, Windows executable,
Start menu shortcut and notification tray. The two side faces carry R and R; the top face carries O.
The settings dashboard uses an original graphite/red row layout inspired by
Radeon software. The header reads Built for RDNA / With ADLX Engine. The engine attribution
to RadTune by banorz remains below in the setup documentation. The red right-side ARMED switch
represents permission to restore the verified profile. Left/gray PAUSED means
automatic writes are disabled. The live countdown shows time remaining and
an elapsed progress bar: 01:30 for the read-only startup check, a separate
01:00 restore countdown if startup tuning differs under the active mode,
up to five fault diagnostics followed by 01:00 only when restoration is needed,
or 01:00 after a silent reset, and the actual
10:00 repeating poll countdown.
The startup row displays Complete after a successful startup check. The
Instructions button opens a detailed, scrollable guide inside ROR. The red
Check Now / Restore Now button advances the eligible actual countdown to
00:01; it is disabled during active engine work, a driver-update hold or
while paused. GPU and write validation remain unchanged.
The app's icon is compiled into ROR.exe and its assembly metadata identifies
it as ROR - Radeon Overclock Recovery Utility; both window icon sizes and the tray
icon are explicitly assigned. Installer self-tests extract the executable icon
using the Windows shell API and check that the expected red logo is present.
This is a new Windows background utility that imports an AMD Adrenalin tuning
XML, validates it against the current GPU using an ADLX command-line engine,
and restores the verified settings after a matching Windows GPU timeout and confirmed Radeon tuning reset.
The installer automatically obtains the third-party RadTune CLI from its
GitHub project and installs it as the ADLX backend. AMD display drivers
provide the ADLX runtime. It does not automate mouse clicks, flash a BIOS, change TDR registry
values, or force a new overclock. AMD Software need not be open during recovery.

FIRST RUN
1. Extract this entire ZIP to a local folder. Double-click Install.cmd.
   Accept the Windows administrator prompt for your own administrator account.
   The installer compiles the included original C# source using the Windows
   .NET Framework compiler, runs self-tests, and installs ROR.exe
   under Program Files. Internet access is required on first install: setup
   requests the latest stable RadTune release from github.com/banorz/radtune,
   verifies the download against the SHA-256 digest published in GitHub's
   release metadata, and extracts only the x64 CLI executable. Neither AMD
   Software nor a separate RadTune window needs to be open afterward.
   On repeat installs, an unchanged previously verified engine is reused.
   No automated engine updates happen in the background. No GPU settings
   are changed during installation. If GitHub has no compatible release
   asset with a digest, or a download is unsuccessful, setup stops instead
   of installing an unverified binary. Rerun Install.cmd to retry.
   RadTune is third-party software (not AMD); digest verification confirms
   package integrity, not independent publisher authentication or code audit.
2. In AMD Software: Adrenalin Edition, go to Performance > Tuning > Custom.
   Configure and TEST your daily-use profile, Apply Changes, then Export Profile
   (XML). Leave these same values active when verifying the XML.
3. Open ROR (Radeon Overclock Recovery Utility). The ADLX engine has already been provisioned by
   setup; there is no engine-selection or configuration step. Choose the
   exported XML and review each decoded setting on the right. The entire XML
   is saved locally immediately, even before verification. You may remove the
   original export after import. A newly imported profile remains paused until
   it is verified and armed. The verified XML, timing, and armed state survive
   shutdowns and normal restarts; no re-import is required.
4. For the supplied RX 7900 XTX device/revision, XML timing code 3 is
   recognized as Fast Timing. The app cross-checks against live ADLX. For an
   unfamiliar timing code, it records the active Default or Fast Timing
   reported by ADLX during verification; keep the exact exported profile active.
   No manual timing dropdown or guessed mapping is needed.
5. Click Verify profile. This reads but does not modify tuning. First-time
   verification requires all imported supported values to match the live values.
   Repeat verification of an already verified XML is diagnostic only: it logs
   matches or differences without changing armed/paused state, timer deadlines,
   learned defaults, Tweak Mode or the recovery-attempt marker. An elapsed timer
   waits for the read-only command to finish instead of overlapping it, then
   runs on its existing deadline. A genuine GPU/engine or malformed readback
   validation failure pauses for safety; AMD update activity uses the normal
   driver-update hold. Use Apply Profile Now while paused to apply the imported profile
   and verify the readback in one step. The button is separate from automatic
   recovery; it asks approval, checks GPU identity, AMD installation activity,
   hotspot temperature and the results of the write. It does not enable
   automatic recovery; after successful readback, you can arm immediately.
   Fresh XML with unfamiliar memory timing must first be
   applied in Adrenalin and verified once; the resolved timing is then saved.
6. After real gaming stability testing, move the Automatic recovery switch
   to the right (ARMED). No separate Profile tested toggle is required. Startup is registered for your Windows sign-in in Startup Apps. The entry invokes a same-user elevated on-demand Task Scheduler task, with no repeated UAC prompt expected. Windows can disable the registry startup entry from Startup Apps.
   Hide to tray, the X, and minimize hide the dashboard without stopping ROR.
   The titlebar minimize command is intercepted before the normal native
   minimize transition; external shell minimize messages defer the same hide
   action. Reopen from the tray menu or double-click the icon. ROR restores
   the previous normal/maximized state without changing the window handle.
   A reopening request cancels any queued minimize action.
   Reset Settings (bottom row) asks Yes or No before clearing the imported
   XML copy, learned stock baseline, Advanced settings, Tweak Mode and Windows
   startup preference. It cancels pending recovery and saves a clean paused
   configuration. It never writes GPU tuning, deletes the original export,
   or clears the recovery history. No leaves settings unchanged.
   End Program terminates the process and stops monitoring until the next
   enabled Windows startup or manual launch. The tray menu offers the same
   actions. Start with Windows is a separate toggle; arming enables it, and
   you can switch startup off afterward.
   Switching Automatic recovery left cancels the countdown
   and persistently disarms automatic writes.
   During GPU checks it cancels before the write starts; it cannot interrupt
   an ADLX command that has already begun. Confirm and re-arm deliberately.
7. Optional advanced settings and Tweak Mode (off by default):
   Normal mode checks the saved XML and restores any valid stable mismatch;
   no learned stock baseline is required. To keep manual tuning changes:
   a. Verify the imported custom profile, then pause ROR.
   b. Enable advanced settings. In Adrenalin select Default, then click
      Learn stock settings in ROR, and confirm Default is active.
   c. Enable Tweak Mode (Advanced) while paused. The learned defaults remain
      saved even when the advanced controls are hidden or ROR is restarted.
   d. Click Apply Profile Now; it restores and verifies the imported settings.
      Test stability and arm recovery.
   Tweak Mode leaves non-default custom tuning intact on startup, polling,
   after a timeout, and after driver updates. Only an exact match of the
   learned default values for XML-owned tuning fields permits restoration.
   No heuristic default match is accepted in this mode. Advanced settings,
   mode, profile and baseline persist across restarts. A changed XML or
   incompatible verification binding requires a new baseline to arm Tweak
   Mode. If a new driver changes the stock values, relearn defaults as needed.
   Switch Tweak Mode off while paused for normal enforcement.

UPGRADING FROM AN EARLIER BUILD
Use the previous version's End Program, Close & Exit or tray Exit action first. Extract the full new ZIP
and run Install.cmd. The installer retires the previous RadeonRecovery.exe,
its shortcut and startup entry; profile and history remain in the existing
local app-data folder. Existing ROR 1.0 installations keep the same executable path, saved profile,
settings and startup entry. The installer replaces the old Start menu shortcut with the Utility name. Open the new ROR shortcut; if verification is
required, re-verify the active saved profile, test stability and arm.
If you pinned the old program, unpin its obsolete taskbar shortcut and pin ROR.
Windows sometimes caches old icons; unpin and re-pin ROR if a previous
icon remains visible. No forced Explorer restart or global icon-cache deletion.

WHAT THE SUPPLIED MYOC.xml DECODES AS
GPU PCI DEV_744C / REV_C8; minimum 1111 MHz; maximum 3144 MHz;
voltage slider 1095 mV; VRAM maximum 2710 MHz; Fast Timing (code 3);
power +15%; automatic fan behavior (no fan changes); CPU ignored.
These are examples decoded from the supplied file, NOT hardcoded restore values.

RECOVERY
- Subscribe to new System/Display event 4101 and Application/Windows Error
  Reporting event 1001 only for LiveKernelEvent code 141 or 117. An AMD
  driver identifier is preferred, but an unattributed timeout is now a
  read-only diagnostic hint, not ignored. No ordinary application crash
  triggers this sequence. Duplicate WER reports are coalesced before the
  bounded inbox; a later AMD attribution is retained.
- On a fault, pause the ten-minute poll and perform five sequential
  read-only checks: immediately, +15, +30, +45, +60 seconds (minimum target
  times; slow driver queries may finish later). No writes during checks.
  If a check finds any validated mismatch in Normal Mode, or an exact learned
  default match in Tweak Mode, skip all remaining checks and begin a fresh
  60-second reset countdown. Advanced settings visibility alone has no effect.
  If no check confirms a recovery-eligible mismatch, clear the fault after the
  fifth check and restart regular ten-minute monitoring without a restore
  countdown or GPU write. Readback failures are logged, not treated as
  confirmed resets. An interrupted startup check resumes first. A new
  directly attributed System fault after the initial burst restarts the
  checks; later hints may extend the final wait without restarting all
  probes. If startup is pending its 90-second minimum also applies.
- At final readback, any detected timeout uses the same mode-specific rule:
  Normal Mode may restore a validated difference from the saved profile even
  if the event lacks AMD attribution or the values do not match learned stock.
  Tweak Mode still requires the exact learned default signature. The event
  alone never authorizes a write; final readback and all write safeguards apply.
  Both early exit and the final readback use the same mode-specific eligibility
  rule; Normal Mode does not need a stock baseline or heuristic reset pattern.
  Tweak Mode only recognizes the exact learned default signature.
- After startup completes, every 600 seconds while armed and idle, ROR reads
  the complete configured values of the imported XML. It ignores instantaneous
  operating clocks, voltages and telemetry. Normal mode restores a stable
  difference from the verified profile; Tweak Mode preserves all differences
  other than the exact learned default.
- On an eligible difference, wait 60 seconds and repeat the readback. If the
  profile already matches, or Tweak Mode detects non-default settings, do not
  write. Require the same signature before writing; a changed signature
  blocks restoration. Two consecutive failed read-only polls pause recovery.
- The red Check Now or Restore Now button beside the main timer shortens
  the visible eligible countdown to one second (without lengthening an
  already shorter one). Check Now advances the current check; Restore Now
  advances the normal final validation. An explicitly requested restore may
  shorten the usual post-fault wait for the current event only; a newer
  fault supersedes the request. AMD update safety holds, readback, identity,
  temperature, cooldown and signature safeguards still apply. No writes
  start directly from the button and no engine operations overlap.
- Reopen the ADLX engine only as needed. Confirm the exact device/revision,
  unique matching RX 6000/7000 model, driver readiness/version and engine checksum.
  If initialization/readback is not ready, perform up to two additional
  read-only checks 15 seconds apart. No retries of an attempted write.
- Read the current configured values. Do nothing if they are already equal.
  Before a write, require hotspot telemetry <= 90 C and no newer fault.
  The engine runs one documented -set command, and the utility reads all
  expected tuning values back. Missing or mismatched readback pauses recovery.
- An unattended second restoration request within 10 minutes of an automatic
  write attempt pauses protection. The attempt is persisted BEFORE writing so
  a terminated process cannot silently restart an overclock loop. An incomplete
  attempt disarms on launch. Explicitly re-arming a verified profile starts
  a fresh recovery session without a wait, including after Apply Profile Now.
  The ten-minute recurring silent check is independent of this interlock.
- A driver version change alone does not disarm recovery. Before scheduled
  ADLX reads and immediately before an automatic write, ROR checks
  AMD setup/cleanup process names and the exact verified Radeon PCI device
  using Windows Configuration Manager: started/problem/removal status, the
  device-specific InstallState property when available, and driver version.
  Unrelated Windows device/software installations do not start the hold
  as long as the verified Radeon device remains healthy.
  AMD installation activity, unavailable Radeon readiness or a newly observed driver
  version enters an armed Driver update safety hold. It retries every 15
  seconds and waits at least 60 seconds of observed stable readiness after
  installation/driver transition. It then validates the same physical GPU,
  engine and complete tuning readback; an eligible mismatch starts a new
  60-second countdown. It accepts the new version on a successful readback
  or verified restore, preserving the custom profile and armed state.
  In Tweak Mode an older stored stock fingerprint may still match; if driver
  defaults changed, nonmatching tuning stays untouched until relearned.
  A different GPU/engine, invalid tuning readback, ambiguous changes,
  overheating, log watcher failure or an actual interrupted write can still
  block recovery. The update guard is best-effort, not an exclusive OS lock:
  installation activity could begin after the final check. For maximum
  protection, manually pause ROR while updating drivers.
  Compatible driver updates normally need no ROR update; changed XML/ADLX
  behavior may still require one.
- At Windows sign-in, the app opens directly to the notification tray. Any
  armed launch (automatic or manual) normally waits 90 seconds before
  checking the saved profile. If launched paused, the 90-second countdown
  begins on the first arm. Startup Check Now only advances the read-only
  check. If the readback is eligible for recovery under the active mode,
  start a separate 60-second restore countdown with Restore Now available.
  The actual write can occur only after this separate countdown and a fresh
  validated readback. If no restoration is needed, startup completes at once.
  After accepted readback or verified restoration, Startup check displays
  Complete for the rest of the session.
  Then the ten-minute silent reset check starts. Each completed poll
  or recovery starts a fresh ten-minute polling cycle while armed;
  no polls run until startup completes. Pausing before startup completes
  cancels it; re-arming starts a fresh startup countdown. If a fault happens
  during startup, both the 90-second startup delay and 60-second fault delay
  apply unless the user explicitly advances an eligible timer.
  Switching Automatic recovery left cancels that check as well. Windows may delay starting a
  Startup Apps item, so the delay is measured after the utility itself starts.
  A task created during setup is used to run the ADLX engine elevated; disable
  startup from the dashboard or Windows Startup Apps.

TROUBLESHOOTING
A profile already matching the card should generate an 'already matches' result.
Do not deliberately force a hardware crash to test this app. After a natural
fault, view the history and confirm settings in Adrenalin. If any field is
rejected or the backend interface differs, share the relevant log lines.
Log and settings location: %LOCALAPPDATA%\RadeonRecovery\
Log: recovery.log rotates at 2 MiB and retains one previous file. The UI
reads at most 24 KiB of recent history. Settings: settings.xml contains a
local snapshot of the imported XML, verified timing and identity metadata.
There is no high-frequency idle polling, log heartbeat, telemetry upload or
background updater. Windows event subscriptions wake the app on matching
events. A separate ten-minute timer runs only while armed, startup-complete and idle;
the recovery timer runs only when recovery is pending. A visual-only timer
refreshes the visible dashboard labels while a real deadline is active; it
is disabled when the dashboard is hidden. Successful routine
polls run read-only CLI queries and produce no ROR disk writes unless the
verified driver version has changed. No permanent
RadTune subprocess is kept open. Event backlog and engine output are
bounded. The app writes only on relevant events and actions; Windows and
AMD may independently write their own logs.
Long-duration memory usage still needs validation on Windows hardware.
The tool does not transmit your profile or recovery logs.

SCOPE / LIMITATIONS
This 1.1 release package was developed in a Linux workspace; the supplied export was
inspected and its numeric values validated, but the Windows executable and
real ADLX engine have not been run on actual Radeon hardware here. The project's
release documentation was verified, but the current downloadable release
asset and its digest could not be independently retrieved in this workspace.
Installation runs additional in-process self-tests, including native shell icon
extraction, countdown formatting, timing resolution, bounded events and row
layout sizing, persisted profile round trips, stock classification,
second-read signature checks, repeating monotonic deadlines, burst grouping, five-probe fault sequences and startup/polling gates. The installer also sends
native minimize commands to an invisible WinForms test window using the
same tray-window class as the dashboard; it tests repeated hide/reopen,
maximized restore, direct native minimize, and a reopen before a queued
hide. These tests do not validate Radeon hardware or a long-running tray
session, and they execute on the user's Windows system during installation.
The supported XML layout is the absolute-value manual tuning layout seen on
RDNA2/3, with Radeon RX 7000 as the primary target. The engine also documents
RDNA4 tuning, but RX 9000 XML uses different frequency/voltage semantics.
The Windows GPU timeout detection is architecture-independent
(the same filters can detect matching events from RX 6000, 7000 and 9000).
Detection is not equivalent to restoring tuning: some failures have no
matchable Windows timeout event, and the hardware here is not tested.
RDNA4 import is deliberately blocked until an actual export and matching
hardware readback can validate its schema; no conversion is guessed.
Manual fan curves and other enabled unfamiliar tuning domains are refused in
this version rather than silently applying only part of them. Automatic fan
control is left untouched. The application does not claim to change SmartAccess
Memory, CPU tuning, per-game graphics settings or driver settings. Unrelated events are excluded; unattributed timeout reports can start
read-only checks; a validated final mismatch can permit Normal Mode restoration, while Tweak Mode requires exact learned defaults.
Live driver behavior (including maximum frequency clamping) varies by driver,
GPU and backend release. A rejected or partial ADLX write is logged and leaves
recovery paused rather than guessing additional values or resetting the card.
AMD warns that operation outside factory settings may cause instability, data
loss, damage and reduced warranty coverage. Use only a genuinely tested profile.

UNINSTALL
End Program using the tray menu, then run Uninstall.cmd from this extracted folder.
Confirm the removal. It removes this app and its current-user startup task.
Your imported profile and log remain in the local app-data folder.

REFERENCES
AMD Adrenalin tuning/export documentation:
https://www.amd.com/en/resources/support-articles/faqs/DH3-020.html
Microsoft device-specific installation state and device readiness APIs:
https://learn.microsoft.com/windows-hardware/drivers/install/devpkey-device-installstate
https://learn.microsoft.com/windows/win32/api/cfgmgr32/nf-cfgmgr32-cm_get_devnode_status
Microsoft TDR documentation:
https://learn.microsoft.com/en-us/windows-hardware/drivers/display/timeout-detection-and-recovery
AMD ADLX SDK:
https://gpuopen.com/adlx/
https://gpuopen.com/manuals/adlx/programming-with-adlx/adlx-programming-guide/specifications/compatibility/
RadTune CLI contract and build instructions:
https://github.com/banorz/radtune
