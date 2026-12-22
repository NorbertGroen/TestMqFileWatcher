<#
.SYNOPSIS
Stops and unregisters the TestMqFileWatcher Windows service and removes the application.

.DESCRIPTION
Run from an elevated PowerShell window. The entire D:\Watcher\TestMqFileWatcher
directory, including configuration, is removed. Other folders are not touched.
Use -WhatIf to preview.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param()

$ErrorActionPreference = 'Stop'
$serviceName = 'TestMqFileWatcher'
$installPath = 'D:\Watcher\TestMqFileWatcher'
$service = $null

try {
    $service = Get-Service -Name $serviceName -ErrorAction Stop
}
catch {
    if ($_.FullyQualifiedErrorId -notlike 'NoServiceFoundForGivenName*') {
        throw
    }

    Write-Host "Service '$serviceName' is not installed. Checking application files."
}

try {
    if (-not $PSCmdlet.ShouldProcess("$serviceName and $installPath", 'Stop and unregister service; delete application and configuration')) {
        return
    }

    $principal = [Security.Principal.WindowsPrincipal]::new(
        [Security.Principal.WindowsIdentity]::GetCurrent()
    )
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Run this script from an elevated PowerShell window.'
    }

    if (Test-Path -LiteralPath $installPath) {
        $directory = Get-Item -LiteralPath $installPath -Force
        if (-not $directory.PSIsContainer -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Expected a normal installation directory, not a file or link: $installPath"
        }
    }

    if ($null -ne $service) {
        $service.Refresh()
        if ($service.Status -ne 'Stopped') {
            if ($service.Status -ne 'StopPending') {
                Stop-Service -Name $serviceName -ErrorAction Stop
            }

            $service.WaitForStatus(
                [System.ServiceProcess.ServiceControllerStatus]::Stopped,
                [TimeSpan]::FromSeconds(30)
            )
        }

        & sc.exe delete $serviceName
        if ($LASTEXITCODE -ne 0) {
            throw "Service deletion failed with exit code $LASTEXITCODE."
        }

        Write-Host "Service '$serviceName' is stopped and marked for deletion."
        Write-Host 'Close Services and any attached debugger if the service remains listed.'
    }
}
finally {
    if ($null -ne $service) {
        $service.Dispose()
    }
}

if (Test-Path -LiteralPath $installPath) {
    Remove-Item -LiteralPath $installPath -Recurse -Force
    Write-Host "Application and configuration removed from $installPath."
}
else {
    Write-Host "Installation directory '$installPath' is already absent."
}
