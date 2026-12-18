# ThermoTray uninstaller, run from "Apps & features" or directly. Asks for administrator
# rights, stops the app, removes the startup task, the uninstall entry, the Start Menu
# shortcut and the install folder.

& {
    $ErrorActionPreference = 'Stop'

    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $isAdmin = ([Security.Principal.WindowsPrincipal]$identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    if (-not $isAdmin) {
        Start-Process powershell.exe -Verb RunAs -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`""
        return
    }

    $target = Join-Path $env:ProgramFiles 'ThermoTray'

    $running = @(Get-Process -Name ThermoTray -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($target, [StringComparison]::OrdinalIgnoreCase) })
    if ($running.Count -ne 0) {
        $running | Stop-Process -Force
        $running | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
    }

    # cmd avoids PS 5.1 throwing on native stderr when the task does not exist.
    cmd /c "schtasks /delete /tn ThermoTray /f >nul 2>&1"
    Remove-Item 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ThermoTray' -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path ([Environment]::GetFolderPath('CommonPrograms')) 'ThermoTray.lnk') -Force -ErrorAction SilentlyContinue

    # This script lives in the folder it deletes; Windows lets a running script file go.
    Remove-Item $target -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path $target) { Write-Host "Some files are still in use; delete $target after signing out." }

    Write-Host 'ThermoTray was uninstalled.'
    Write-Host "Settings and logs in $env:APPDATA\ThermoTray were kept; PawnIO has its own uninstall entry."
}
