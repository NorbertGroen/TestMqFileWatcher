<#
.NOTES
Existing appsettings.json files are preserved. Before updating an older installation,
move the shared connection settings from Watchers[i].Queue to the root QueueManager
section, and move QueueName to Watchers[i].QueueName.
The password environment variable is QueueManager__Password.
The service remains stopped after deployment so configuration can be completed.
#>
$ErrorActionPreference = 'Stop'

$serviceName = 'TestMqFileWatcher'
$displayName = 'Test MQ File Watcher'
$installPath = 'D:\Watcher\TestMqFileWatcher'
$projectPath = Join-Path $PSScriptRoot 'TestMqFileWatcher\TestMqFileWatcher.csproj'
$publishPath = Join-Path $env:TEMP "$serviceName-publish-$([guid]::NewGuid().ToString('N'))"
$executablePath = Join-Path $installPath "$serviceName.exe"

$principal = [Security.Principal.WindowsPrincipal]::new(
    [Security.Principal.WindowsIdentity]::GetCurrent()
)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this script from an elevated PowerShell window.'
}

if (-not (Test-Path -LiteralPath $projectPath)) {
    throw "Project file not found: $projectPath"
}

try {
    & dotnet publish $projectPath -c Release -r win-x64 --self-contained true -o $publishPath
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($null -ne $service -and $service.Status -ne 'Stopped') {
        Stop-Service -Name $serviceName
        $service = Get-Service -Name $serviceName
        $service.WaitForStatus(
            [System.ServiceProcess.ServiceControllerStatus]::Stopped,
            [TimeSpan]::FromSeconds(30)
        )
    }

    New-Item -ItemType Directory -Path $installPath -Force | Out-Null
    Get-ChildItem -LiteralPath $publishPath -Force |
        Where-Object { $_.Name -ne 'appsettings.json' } |
        ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $installPath -Recurse -Force
        }

    $installedConfig = Join-Path $installPath 'appsettings.json'
    if (-not (Test-Path -LiteralPath $installedConfig)) {
        Copy-Item -LiteralPath (Join-Path $publishPath 'appsettings.json') -Destination $installedConfig
    }

    if ($null -eq $service) {
        New-Service -Name $serviceName `
            -DisplayName $displayName `
            -BinaryPathName "`"$executablePath`"" `
            -StartupType Automatic | Out-Null
    }
    else {
        & sc.exe config $serviceName binPath= "`"$executablePath`""
        if ($LASTEXITCODE -ne 0) {
            throw "Updating the service executable path failed with exit code $LASTEXITCODE."
        }
    }

    Write-Host "Service '$serviceName' is deployed to $installPath and remains stopped."
    Write-Host "Configuration: $installedConfig"
    Write-Host "Configure the password and watcher settings, then run: Start-Service $serviceName"
}
finally {
    if (Test-Path -LiteralPath $publishPath) {
        Remove-Item -LiteralPath $publishPath -Recurse -Force
    }
}
