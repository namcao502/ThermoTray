# ThermoTray installer. Run in PowerShell:
#   irm https://github.com/namcao502/ThermoTray/releases/latest/download/install.ps1 | iex
# Installs into %ProgramFiles%\ThermoTray (one UAC prompt) and adds it to "Apps & features".
# ASCII only: text piped through "irm | iex" may be decoded with the wrong code page.

& {
    $ErrorActionPreference = 'Stop'
    # Windows PowerShell 5 downloads very slowly while drawing a progress bar.
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    # THERMOTRAY_INSTALL_BASE points at a local folder of release assets, for testing.
    $base = 'https://github.com/namcao502/ThermoTray/releases/latest/download'
    if ($env:THERMOTRAY_INSTALL_BASE) { $base = $env:THERMOTRAY_INSTALL_BASE }
    $zipName = 'ThermoTray-win-x64.zip'

    $temp = Join-Path ([IO.Path]::GetTempPath()) ('thermotray-install-' + [Guid]::NewGuid())
    New-Item -ItemType Directory -Force $temp | Out-Null
    try {
        Write-Host 'Downloading ThermoTray...'
        if (Test-Path $base) {
            Copy-Item (Join-Path $base $zipName), (Join-Path $base 'SHA256SUMS.txt') $temp
        } else {
            Invoke-WebRequest "$base/$zipName" -OutFile "$temp\$zipName" -UseBasicParsing
            Invoke-WebRequest "$base/SHA256SUMS.txt" -OutFile "$temp\SHA256SUMS.txt" -UseBasicParsing
        }
        $expected = Get-Content "$temp\SHA256SUMS.txt" |
            Where-Object { ($_ -split '\s+')[1] -eq $zipName } |
            ForEach-Object { ($_ -split '\s+')[0] } | Select-Object -First 1
        $actual = (Get-FileHash "$temp\$zipName" -Algorithm SHA256).Hash
        if (-not $expected -or $actual -ne $expected) {
            throw "Checksum mismatch for $zipName (expected '$expected', got '$actual'). Nothing was installed."
        }

        Expand-Archive "$temp\$zipName" -DestinationPath "$temp\unzipped"
        $version = (Get-Content "$temp\unzipped\VERSION.txt" | Select-Object -First 1).Trim()

        # The admin-only part is its own script so the whole install costs a single UAC prompt.
        $elevated = Join-Path $temp 'install-elevated.ps1'
        $lines = @(
            'param([string]$Source, [string]$Version)',
            '$ErrorActionPreference = ''Stop''',
            '$target = "$env:ProgramFiles\ThermoTray"',
            '$exe = Join-Path $target ''ThermoTray.exe''',
            '',
            '# Stop copies running from the install folder so their files can be replaced.',
            '$running = @(Get-Process -Name ThermoTray -ErrorAction SilentlyContinue)',
            '$inTarget = @($running | Where-Object { $_.Path -and $_.Path.StartsWith($target, [StringComparison]::OrdinalIgnoreCase) })',
            'if ($inTarget.Count -ne 0) {',
            '    $inTarget | Stop-Process -Force',
            '    $inTarget | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue',
            '}',
            'if ($running.Count -ne $inTarget.Count) {',
            '    Write-Warning ''Another ThermoTray runs from a different folder; close it, or the new version cannot start (single instance).''',
            '}',
            '',
            '# Remove an install made under the old name TrayTemps; its startup task carries over.',
            '$legacyTarget = "$env:ProgramFiles\TrayTemps"',
            '$legacy = @(Get-Process -Name TrayTemps -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($legacyTarget, [StringComparison]::OrdinalIgnoreCase) })',
            'if ($legacy.Count -ne 0) {',
            '    $legacy | Stop-Process -Force',
            '    $legacy | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue',
            '}',
            'cmd /c "schtasks /query /tn TrayTemps >nul 2>&1"',
            '$hadLegacyTask = $LASTEXITCODE -eq 0',
            'if ($hadLegacyTask) { cmd /c "schtasks /delete /tn TrayTemps /f >nul 2>&1" }',
            'Remove-Item ''HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\TrayTemps'' -Recurse -Force -ErrorAction SilentlyContinue',
            'Remove-Item (Join-Path ([Environment]::GetFolderPath(''CommonPrograms'')) ''TrayTemps.lnk'') -Force -ErrorAction SilentlyContinue',
            'Remove-Item $legacyTarget -Recurse -Force -ErrorAction SilentlyContinue',
            '',
            'if (Test-Path $target) { Get-ChildItem $target -Force | Remove-Item -Recurse -Force }',
            'New-Item -ItemType Directory -Force $target | Out-Null',
            'Copy-Item (Join-Path $Source ''*'') $target -Recurse -Force',
            '',
            '# Re-point an existing "Start with Windows" task; cmd avoids PS 5.1 throwing on native stderr.',
            'cmd /c "schtasks /query /tn ThermoTray >nul 2>&1"',
            'if ($LASTEXITCODE -eq 0 -or $hadLegacyTask) {',
            '    schtasks /create /tn ThermoTray /tr "\"$exe\"" /sc onlogon /rl highest /f | Out-Null',
            '    if ($LASTEXITCODE -ne 0) { throw "schtasks failed (exit code $LASTEXITCODE)." }',
            '}',
            '',
            '$key = ''HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ThermoTray''',
            'New-Item -Force $key | Out-Null',
            '$uninstall = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$target\uninstall.ps1`""',
            'Set-ItemProperty $key -Name DisplayName -Value ''ThermoTray''',
            'Set-ItemProperty $key -Name DisplayVersion -Value $Version',
            'Set-ItemProperty $key -Name Publisher -Value ''namcao502''',
            'Set-ItemProperty $key -Name InstallLocation -Value $target',
            'Set-ItemProperty $key -Name DisplayIcon -Value $exe',
            'Set-ItemProperty $key -Name UninstallString -Value $uninstall',
            'Set-ItemProperty $key -Name NoModify -Value 1 -Type DWord',
            'Set-ItemProperty $key -Name NoRepair -Value 1 -Type DWord',
            '',
            '# All-users Start Menu shortcut, so the app can be found and relaunched after Exit.',
            '$shortcutPath = Join-Path ([Environment]::GetFolderPath(''CommonPrograms'')) ''ThermoTray.lnk''',
            '$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcutPath)',
            '$shortcut.TargetPath = $exe',
            '$shortcut.WorkingDirectory = $target',
            '$shortcut.IconLocation = "$exe,0"',
            '$shortcut.Description = ''CPU and GPU temperatures in the system tray''',
            '$shortcut.Save()',
            '',
            'Start-Process $exe'
        )
        Set-Content $elevated $lines -Encoding Ascii

        Write-Host 'Installing (accept the administrator prompt)...'
        # Not -Wait: it also waits for descendants, and the elevated step leaves ThermoTray running.
        $proc = Start-Process powershell.exe -Verb RunAs -PassThru -WindowStyle Hidden -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$elevated`"", "`"$temp\unzipped`"", $version
        $proc.WaitForExit()
        if ($proc.ExitCode -ne 0) { throw "The install step failed (exit code $($proc.ExitCode)). ThermoTray was not fully installed." }

        Write-Host "ThermoTray $version installed to $env:ProgramFiles\ThermoTray."
    } finally {
        Remove-Item -Recurse -Force $temp -ErrorAction SilentlyContinue
    }
}
