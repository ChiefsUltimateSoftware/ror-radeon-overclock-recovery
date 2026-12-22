# Radeon Overclock Recovery Utility engine setup. Called automatically by Install.ps1.
# Downloads the published Windows CLI from the named RadTune project only.
# GitHub's asset digest checks the downloaded bytes against the release metadata.
# This is NOT a signature or independent audit of third-party code.

function Assert-PlainDirectory([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) {
        New-Item -ItemType Directory -Path $Path -Force | Out-Null
    }
    $item=Get-Item -LiteralPath $Path -Force
    if (-not $item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unsafe installation directory: $Path"
    }
}

function Assert-X64Executable([string]$Path) {
    $stream=[IO.File]::OpenRead($Path)
    $reader=New-Object IO.BinaryReader($stream)
    try {
        if ($stream.Length -lt 256 -or $reader.ReadUInt16() -ne 0x5A4D) { throw 'Engine is not a Windows executable.' }
        $stream.Position=60
        $offset=$reader.ReadInt32()
        if ($offset -lt 64 -or $offset -gt ($stream.Length-26)) { throw 'Invalid PE header.' }
        $stream.Position=$offset
        if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664) {
            throw 'Engine must be an x64 Windows executable.'
        }
        $stream.Position=$offset+24
        if ($reader.ReadUInt16() -ne 0x20B) { throw 'Engine must be a 64-bit PE image.' }
    } finally { $reader.Dispose() }
}

function Get-EngineAsset($Release) {
    if (-not $Release -or $Release.draft -or $Release.prerelease) { throw 'No stable RadTune release was returned.' }
    $candidates=@($Release.assets | Where-Object {
        $_.state -eq 'uploaded' -and
        $_.digest -match '^sha256:[a-fA-F0-9]{64}$' -and
        $_.size -gt 256 -and $_.size -le 67108864 -and
        $_.name -match '^RadTune(?:[._-][a-zA-Z0-9._-]+)?\.(zip|exe)$' -and
        ($_.name -match '\.zip$' -or $_.name -ieq 'RadTune.exe') -and
        $_.name -notmatch '(?i)(arm64|aarch64|win32|x86(?![_-]64)(?:[._-]|$)|linux|macos|source|symbols|debug|gui|task)' -and
        $_.browser_download_url -match '^https://github\.com/banorz/radtune/releases/download/[a-zA-Z0-9._%+-]+/[a-zA-Z0-9._%+-]+$'
    })
    # Prefer architecture-labeled assets; then ZIP (the project's documented distribution).
    $x64=@($candidates | Where-Object {$_.name -match '(?i)(x64|amd64|win64|windows64|x86_64)'})
    if ($x64.Count -gt 0) { $candidates=$x64 }
    $zip=@($candidates | Where-Object {$_.name -match '\.zip$'})
    if ($zip.Count -gt 0) { $candidates=$zip }
    if ($candidates.Count -ne 1) {
        throw 'No unique, SHA-256-verifiable Windows RadTune release package was found. No unverified engine was installed. Try Install.cmd again later.'
    }
    return $candidates[0]
}

function Install-RecoveryEngine([string]$Destination) {
    Assert-PlainDirectory $Destination
    $engineDir=Join-Path $Destination 'engine'
    Assert-PlainDirectory $engineDir
    $engine=Join-Path $engineDir 'RadTune.exe'
    $receipt=Join-Path $engineDir 'release.json'

    # Reuse only a previously installed release whose saved checksum still matches.
    if ((Test-Path -LiteralPath $engine -PathType Leaf) -and (Test-Path -LiteralPath $receipt -PathType Leaf)) {
        try {
            foreach ($file in @($engine,$receipt)) {
                if ((Get-Item -LiteralPath $file -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected file link.' }
            }
            $prior=Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json
            if ($prior.repository -eq 'banorz/radtune' -and $prior.exeSha256 -match '^[0-9A-Fa-f]{64}$' -and
                (Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash -eq $prior.exeSha256) {
                Assert-X64Executable $engine
                Write-Host "Using previously verified RadTune release $($prior.tag)."
                return
            }
        } catch { Write-Host 'Existing engine could not be verified; replacing it.' }
    }
    foreach ($file in @($engine,$receipt)) {
        if ((Test-Path -LiteralPath $file) -and ((Get-Item -LiteralPath $file -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unexpected link at $file. Remove the previous installation before retrying."
        }
    }

    Write-Host 'Obtaining the ADLX engine automatically from github.com/banorz/radtune...'
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
    $headers=@{'Accept'='application/vnd.github+json'; 'X-GitHub-Api-Version'='2022-11-28'}
    try {
        $release=Invoke-RestMethod -Uri 'https://api.github.com/repos/banorz/radtune/releases/latest' -Headers $headers -UserAgent 'ROR-Installer/1.1' -TimeoutSec 45
    } catch {
        throw "Could not retrieve the RadTune release from GitHub. Check your internet connection and retry Install.cmd. $($_.Exception.Message)"
    }
    $asset=Get-EngineAsset $release
    $work=Join-Path $Destination ('engine-stage-'+[Guid]::NewGuid().ToString('N'))
    Assert-PlainDirectory $work
    try {
        $package=Join-Path $work 'download.bin'
        Write-Host "Downloading $($asset.name) (release $($release.tag_name))..."
        Invoke-WebRequest -Uri $asset.browser_download_url -UseBasicParsing -UserAgent 'ROR-Installer/1.1' -OutFile $package -TimeoutSec 120 -MaximumRedirection 5
        if ((Get-Item -LiteralPath $package).Length -ne [long]$asset.size) { throw 'Downloaded package length did not match release metadata.' }
        $digest=(Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash
        if ($digest -ne $asset.digest.Substring(7)) { throw 'Engine package failed SHA-256 verification.' }

        $stagedEngine=Join-Path $work 'RadTune.exe'
        if ($asset.name -match '\.zip$') {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $archive=[IO.Compression.ZipFile]::OpenRead($package)
            try {
                # Never expand an entire archive as administrator: extract a single known executable
                # to a fixed path, ignoring arbitrary archive-relative paths and extra binaries.
                $entries=@($archive.Entries | Where-Object {$_.Name -ieq 'RadTune.exe'})
                if ($entries.Count -ne 1 -or $entries[0].Length -lt 256 -or $entries[0].Length -gt 67108864) {
                    throw 'Release archive does not contain exactly one valid-size RadTune.exe.'
                }
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entries[0],$stagedEngine,$false)
            } finally { $archive.Dispose() }
        } else { Copy-Item -LiteralPath $package -Destination $stagedEngine }
        Assert-X64Executable $stagedEngine
        $exeHash=(Get-FileHash -LiteralPath $stagedEngine -Algorithm SHA256).Hash
        $metadata=[ordered]@{repository='banorz/radtune';tag=[string]$release.tag_name;asset=[string]$asset.name;packageSha256=$digest;exeSha256=$exeHash;installedUtc=[DateTime]::UtcNow.ToString('o')}
        $receiptStage=Join-Path $work 'release.json'
        $metadata | ConvertTo-Json | Set-Content -LiteralPath $receiptStage -Encoding UTF8
        Move-Item -LiteralPath $stagedEngine -Destination $engine -Force
        Move-Item -LiteralPath $receiptStage -Destination $receipt -Force
        Write-Host "Installed the RadTune ADLX CLI automatically. SHA-256: $exeHash"
    } finally { Remove-Item -LiteralPath $work -Recurse -Force }
}

function Test-EngineSetupLogic {
    # Pure metadata tests, no internet or hardware required.
    $sha='sha256:'+('a'*64)
    $base='https://github.com/banorz/radtune/releases/download/v-test/'
    $plain=[pscustomobject]@{state='uploaded';digest=$sha;size=4096;name='RadTune.zip';browser_download_url=($base+'RadTune.zip')}
    $x64=[pscustomobject]@{state='uploaded';digest=$sha;size=4096;name='RadTune-windows-x64.zip';browser_download_url=($base+'RadTune-windows-x64.zip')}
    $arm=[pscustomobject]@{state='uploaded';digest=$sha;size=4096;name='RadTune-arm64.zip';browser_download_url=($base+'RadTune-arm64.zip')}
    $unsigned=[pscustomobject]@{state='uploaded';digest='';size=4096;name='RadTune.exe';browser_download_url=($base+'RadTune.exe')}
    $other=[pscustomobject]@{state='uploaded';digest=$sha;size=4096;name='RadTune.zip';browser_download_url='https://example.com/RadTune.zip'}
    $release=[pscustomobject]@{draft=$false;prerelease=$false;assets=@($plain,$x64,$arm,$unsigned,$other)}
    if ((Get-EngineAsset $release).name -ne $x64.name) { throw 'Engine asset selection self-test failed.' }
    $release.assets=@($unsigned,$other,$arm)
    $rejected=$false
    try { $null=Get-EngineAsset $release } catch { $rejected=$true }
    if (-not $rejected) { throw 'Unverified engine rejection self-test failed.' }
    $release.assets=@($plain,$plain)
    $rejected=$false
    try { $null=Get-EngineAsset $release } catch { $rejected=$true }
    if (-not $rejected) { throw 'Ambiguous engine rejection self-test failed.' }
}
