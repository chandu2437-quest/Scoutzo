param(
    [ValidateSet('start','restart','appoffline','deploy','status')]
    [string]$Action = 'status'
)
$ErrorActionPreference = 'Stop'
$Root = $PSScriptRoot
$StateDir = Join-Path $env:LOCALAPPDATA 'ScoutzoLocalLauncher'
$StateFile = Join-Path $StateDir 'processes.json'
$ApiProject = Join-Path $Root 'src\Host\Scoutzo.Api\Scoutzo.Api.csproj'
$Web = Join-Path $Root 'web'
if (!(Test-Path $ApiProject) -or !(Test-Path (Join-Path $Web 'package.json'))) {
    throw 'Place app.ps1 in the Scoutzo-main folder, alongside src and web.'
}
New-Item -ItemType Directory -Force -Path $StateDir | Out-Null

function Read-State {
    if (Test-Path $StateFile) { return @(Get-Content $StateFile -Raw | ConvertFrom-Json) }
    return @()
}
function Get-OwnedProcess($Record) {
    $p = Get-CimInstance Win32_Process -Filter "ProcessId = $($Record.Pid)" -ErrorAction SilentlyContinue
    if ($p -and $p.Name -eq 'powershell.exe' -and $p.CommandLine -like "*$($Record.Token)*") { return $p }
    return $null
}
function Stop-App {
    foreach ($record in (Read-State)) {
        if (Get-OwnedProcess $record) {
            & taskkill.exe /PID $record.Pid /T /F | Out-Null
            if ($LASTEXITCODE -ne 0 -and (Get-OwnedProcess $record)) { throw "Could not stop $($record.Name)." }
        }
    }
    Remove-Item $StateFile -ErrorAction SilentlyContinue
    Write-Host 'Launcher-managed app processes stopped.'
}
function Test-Ports {
    foreach ($port in @(5080,3000)) {
        if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) {
            throw "Port $port is already in use. Close old manual app windows (Ctrl+C) before retrying."
        }
    }
}
function Start-App {
    foreach ($record in (Read-State)) {
        if (Get-OwnedProcess $record) { throw 'An app window is already running. Use restart instead.' }
    }
    Test-Ports
    $safeRoot = $Root.Replace("'", "''")
    $apiCode = @"
`$Host.UI.RawUI.WindowTitle = 'Scoutzo API - ScoutzoLocal database'
Set-Location '$safeRoot'
`$env:DOTNET_ENVIRONMENT = 'Development'
`$env:ConnectionStrings__Scoutzo = 'Server=.\SQLEXPRESS;Database=ScoutzoLocal;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
`$env:Database__MigrateOnStartup = 'false'
dotnet run --project '.\src\Host\Scoutzo.Api' --no-launch-profile -- --urls http://localhost:5080
Write-Host 'API stopped. Review output above.'
Read-Host 'Press Enter to close'
"@
    $webCode = @"
`$Host.UI.RawUI.WindowTitle = 'Scoutzo website - local development'
Set-Location '$safeRoot\web'
`$env:SCOUTZO_API_URL = 'http://localhost:5080'
npm.cmd run dev -- --hostname 127.0.0.1
Write-Host 'Website stopped. Review output above.'
Read-Host 'Press Enter to close'
"@
    $records = @()
    try {
        foreach ($item in @(@{Name='API';Code=$apiCode}, @{Name='Website';Code=$webCode})) {
            $token = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($item.Code))
            $p = Start-Process powershell.exe -ArgumentList @('-NoProfile','-EncodedCommand',$token) -PassThru
            $records += [pscustomobject]@{Name=$item.Name;Pid=$p.Id;Token=$token}
            ConvertTo-Json -InputObject @($records) | Set-Content $StateFile
        }
    } catch { Stop-App; throw }
    Write-Host 'Startup requested. Check the two app windows for errors.'
    Write-Host 'Website: http://localhost:3000   API: http://localhost:5080/health'
}
function Build-App {
    Push-Location $Root
    try {
        & dotnet build $ApiProject
        if ($LASTEXITCODE -ne 0) { throw 'Backend build failed. App remains offline.' }
        Set-Location $Web
        if (Test-Path 'package-lock.json') { & npm.cmd ci } else { & npm.cmd install }
        if ($LASTEXITCODE -ne 0) { throw 'Dependency installation failed. App remains offline.' }
        & npm.cmd run build
        if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed. App remains offline.' }
    } finally { Pop-Location }
}
switch ($Action) {
    'start' { Start-App }
    'restart' { Stop-App; Start-App }
    'appoffline' { Stop-App }
    'deploy' { Stop-App; Test-Ports; Build-App; Start-App }
    'status' {
        foreach ($target in @(@{Name='API';Url='http://localhost:5080/health'},@{Name='Website';Url='http://localhost:3000'})) {
            try {
                $r = Invoke-WebRequest $target.Url -UseBasicParsing -TimeoutSec 10
                Write-Host "$($target.Name): HTTP $($r.StatusCode)"
            } catch { Write-Host "$($target.Name): unavailable or returned an error" }
        }
    }
}
