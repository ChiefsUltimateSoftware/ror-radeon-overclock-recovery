# ROR — Radeon Overclock Recovery Utility (v1.1)

Don’t let driver crashes slow you down.

ROR is a lightweight Windows system-tray utility that monitors AMD Radeon driver timeouts and silent tuning resets, then restores an imported AMD Adrenalin XML profile after configurable recovery delays.

## Features
- **Adrenalin XML import & persistence:** Imports custom tuning profiles (including memory timing settings) and keeps a local copy across reboots/power cycles.
- **Hybrid detection:** Combines real-time Windows driver fault monitoring with periodic read-only tuning checks.
- **Recovery & check timings:**
  - Startup check: 90 seconds (runs once after arming, then marks complete)
  - Driver fault checks: 0, 15, 30, 45, and 60 seconds (advances early to recovery if a reset is confirmed)
  - Recovery countdown: 60 seconds
  - Silent reset check: every 5 minutes
- **AMD-specific update guard:** Stays armed while holding tuning writes during AMD software/driver updates, then resumes once driver readiness stabilizes.
- **Tray-first UI:** System tray icon with custom RR cube branding, Armed/Paused toggle, Instructions tab, Hide to tray, and End Program.

## Installation
1. Exit any running ROR / Radeon Recovery process.
2. Extract the release ZIP.
3. Run `Install.cmd` and approve the Administrator prompt.
4. Import your exported Adrenalin XML, verify your profile, and arm recovery.

## Compatibility & Notes
- Built for RDNA GPUs (primary target tested in development: RX 7000 / RDNA 3; RDNA 2 and RDNA 4 behavior depends on driver/XML support and validation).
- Uses ADLX-based tuning integration; credit to RadTune developer **banorz**.
- GPU overclocking/undervolting carries stability and hardware risks; test profiles thoroughly before relying on automatic restoration.
