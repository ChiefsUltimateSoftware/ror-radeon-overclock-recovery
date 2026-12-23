# Builds the original WinForms executable using the .NET Framework compiler installed in Windows.
# Obtains the third-party RadTune ADLX CLI automatically; no startup registration until requested.
[CmdletBinding()] param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
try {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        $argsList = @('-NoLogo','-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'))
        if ($Uninstall) { $argsList += '-Uninstall' }
        $p=Start-Process -FilePath "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -ArgumentList ($argsList -join ' ') -Verb RunAs -Wait -PassThru
        exit $p.ExitCode
    }
    if (-not [Environment]::Is64BitOperatingSystem) { throw '64-bit Windows 10 or 11 is required.' }
    $programFiles = [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFiles)
    $dest = Join-Path $programFiles 'RadeonRecovery'
    $exe = Join-Path $dest 'ROR.exe'
    $legacyExe = Join-Path $dest 'RadeonRecovery.exe'
    $upgrade = Test-Path -LiteralPath $legacyExe -PathType Leaf
    $local = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)) 'RadeonRecovery'
    $taskName = 'ROR-' + $identity.User.Value
    $legacyTaskName = 'RadeonRecovery-' + $identity.User.Value
    $shortcutPath = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::Programs)) 'ROR - Radeon Overclock Recovery Utility.lnk'
    $previousRorShortcut = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::Programs)) 'ROR - Radeon Overclock Recovery.lnk'
    $legacyShortcut = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::Programs)) 'Radeon Recovery.lnk'
    $existing = @(Get-Process -Name ROR,RadeonRecovery -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -eq $exe -or $_.Path -eq $legacyExe } catch { $false } })
    if ($existing.Count -gt 0) { throw 'ROR or an earlier Radeon Recovery build is running. Open its tray menu, select End Program (or Exit / Close & Exit on older versions), and run this installer again. Do not stop it while a restore is in progress.' }
    if ($Uninstall) {
        Write-Host 'Remove the installed ROR application and its startup task? Profile and logs will be kept.'
        if ((Read-Host 'Type YES to uninstall') -ne 'YES') { exit 0 }
        foreach ($name in @($taskName,$legacyTaskName)) {
            $task = Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
            if ($task) { Unregister-ScheduledTask -TaskName $name -Confirm:$false }
        }
        foreach ($name in @('ROR','Radeon Recovery')) {
            Remove-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name $name -ErrorAction SilentlyContinue
        }
        foreach ($link in @($shortcutPath,$previousRorShortcut,$legacyShortcut)) { if (Test-Path -LiteralPath $link) { Remove-Item -LiteralPath $link -Force } }
        if (Test-Path -LiteralPath $dest) { Remove-Item -LiteralPath $dest -Recurse -Force }
        Write-Host "Uninstalled. Profile and history remain in $local."; exit 0
    }
    $csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path -LiteralPath $csc)) { throw 'The Windows .NET Framework C# compiler was not found. Enable/install .NET Framework 4.8 and retry.' }
    $source = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
    if ($source.Count -ne 3) { throw 'Extract the entire ZIP before running Install.cmd.' }
    $appIcon=Join-Path $PSScriptRoot 'assets\RadeonRecovery.ico'
    if (-not (Test-Path -LiteralPath $appIcon -PathType Leaf)) { throw 'The ROR application icon is missing. Extract the entire ZIP before running Install.cmd.' }
    $setup=Join-Path $PSScriptRoot 'EngineSetup.ps1'
    if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Extract the entire ZIP before running Install.cmd.' }
    . $setup
    Test-EngineSetupLogic
    Assert-PlainDirectory $dest
    # Compile as ROR.exe in a protected staging directory so Win32 version metadata
    # and its original filename both match the final process identity.
    $buildDir = Join-Path $dest ('ror-build-' + [Guid]::NewGuid().ToString('N'))
    Assert-PlainDirectory $buildDir
    $staging = Join-Path $buildDir 'ROR.exe'
    $compilerArgs = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',('/out:'+$staging),('/win32icon:'+$appIcon),('/resource:'+ $appIcon + ',RadeonRecovery.AppIcon.ico'),'/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xml.dll','/r:System.Xml.Linq.dll','/r:System.Management.dll','/r:Microsoft.CSharp.dll') + $source
    Write-Host 'Building ROR 1.1 with Windows .NET Framework...'
    try {
        & $csc @compilerArgs
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $staging)) { throw 'Compilation failed. Copy the compiler errors from this window.' }

        Write-Host 'Checking executable icons, timing decode, countdown, row bounds, native minimize/reopen, session timers, two-stage read-only startup recovery, manual countdown advance, persisted Tweak Mode, manual profile binding, immediate re-arm, non-disruptive verification and reset-settings regression, stock-baseline regression, early-exit fault recovery and clean-fault monitoring resumption, AMD-specific driver-update hold, hybrid monitoring and persistence self-tests...'
        $test = Start-Process -FilePath $staging -ArgumentList '--self-test' -Wait -PassThru
        if ($test.ExitCode -ne 0) { throw "Self-tests failed. See $local\recovery.log. The application was not installed." }
        # No profile writes occur during setup. The ADLX runtime is provided by the AMD driver.
        Install-RecoveryEngine $dest
        Move-Item -LiteralPath $staging -Destination $exe -Force
    } finally { if (Test-Path -LiteralPath $buildDir) { Remove-Item -LiteralPath $buildDir -Recurse -Force } }
    # Retire only our previous app entry, shortcut and executable. Keep stored profile,
    # log history and installed engine. Require explicit re-arming after renaming.
    if ($upgrade) {
        $legacyTask=Get-ScheduledTask -TaskName $legacyTaskName -ErrorAction SilentlyContinue
        if ($legacyTask) { Unregister-ScheduledTask -TaskName $legacyTaskName -Confirm:$false }
        Remove-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'Radeon Recovery' -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $legacyShortcut) { Remove-Item -LiteralPath $legacyShortcut -Force }
        if (Test-Path -LiteralPath $legacyExe) { Remove-Item -LiteralPath $legacyExe -Force }
        Write-Host 'Previous version retired. Your saved profile is preserved; verify and arm ROR once again.'
    }
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $exe; $shortcut.IconLocation = $exe + ',0'; $shortcut.WorkingDirectory = $dest; $shortcut.Description = 'ROR 1.1 - Radeon Overclock Recovery Utility'; $shortcut.Save()
    if (Test-Path -LiteralPath $previousRorShortcut) { Remove-Item -LiteralPath $previousRorShortcut -Force }
    Write-Host 'Installed ROR 1.1. No GPU settings have been applied. Opening the dashboard...'
    if ($upgrade) { Start-Process -FilePath $exe -ArgumentList '--upgrade' }
    else { Start-Process -FilePath $exe }
    exit 0
} catch { Write-Host "`nInstallation error: $($_.Exception.Message)" -ForegroundColor Red; Read-Host 'Press Enter to close'; exit 1 }
