param(
    [ValidateSet('start','restart','appoffline','deploy','status','secret-set','secret-list','secret-remove')]
    [string]$Action = 'status',
    # For the secret actions: the setting's name, e.g. GooglePlaces:ApiKey (or GooglePlaces__ApiKey).
    [string]$Name
)
$ErrorActionPreference = 'Stop'
$Root = $PSScriptRoot
$StateDir = Join-Path $env:LOCALAPPDATA 'ScoutzoLocalLauncher'
$StateFile = Join-Path $StateDir 'processes.json'
# Provider keys, kept outside the repo. Each value is encrypted by Windows (DPAPI) for this Windows user on this
# machine: the file is useless to another user or on another computer. Decrypted only by the API's own process at start.
$SecretFile = Join-Path $StateDir 'secrets.xml'
$ApiProject = Join-Path $Root 'src\Host\Scoutzo.Api\Scoutzo.Api.csproj'
$Web = Join-Path $Root 'web'
$ApiOutput = Join-Path $Root '.scoutzo-runtime\api'
$WebServer = Join-Path $Web '.next\standalone\server.js'
if (!(Test-Path $ApiProject) -or !(Test-Path (Join-Path $Web 'package.json'))) {
    throw 'Place app.ps1 in the Scoutzo-main folder, alongside src and web.'
}
New-Item -ItemType Directory -Force -Path $StateDir | Out-Null

function Read-State {
    if (Test-Path $StateFile) { return @(Get-Content $StateFile -Raw | ConvertFrom-Json) }
    return @()
}
function Read-Secrets {
    if (Test-Path $SecretFile) { return [hashtable](Import-Clixml $SecretFile) }
    return @{}
}
function Get-SecretName {
    if (!$Name) { throw 'Give the setting name: .\app.ps1 secret-set -Name GooglePlaces:ApiKey' }
    $key = $Name.Trim().Replace(':', '__')
    if ($key -notmatch '^[A-Za-z][A-Za-z0-9_.]*$') { throw "Not a setting name: $Name" }
    return $key
}
function Set-Secret {
    $key = Get-SecretName
    # Typed hidden: the value never reaches the command history or the screen.
    $value = Read-Host "Value for $key" -AsSecureString
    if ($value.Length -eq 0) { throw 'Nothing entered; nothing saved.' }
    $secrets = Read-Secrets
    $secrets[$key] = $value
    $secrets | Export-Clixml $SecretFile
    Write-Host "Saved $key (encrypted). Run .\app.ps1 restart to use it."
}
function Remove-Secret {
    $key = Get-SecretName
    $secrets = Read-Secrets
    if (!$secrets.ContainsKey($key)) { throw "No saved value for $key." }
    $secrets.Remove($key)
    $secrets | Export-Clixml $SecretFile
    Write-Host "Removed $key. Run .\app.ps1 restart to apply."
}
function Get-OwnedProcess($Record) {
    $p = Get-CimInstance Win32_Process -Filter "ProcessId = $($Record.Pid)" -ErrorAction SilentlyContinue
    if ($p -and $p.Name -eq 'powershell.exe' -and $p.CommandLine -like "*$($Record.Token)*") { return $p }
    return $null
}
function Get-AppTasks {
    $tasks = @()
    foreach ($name in @('ScoutzoHome-API','ScoutzoHome-Web')) {
        $task = Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
        if ($task) {
            if ($task.Description -ne "Scoutzo home server: $Root") { throw "Task $name belongs to a different folder." }
            $tasks += $task
        }
    }
    return $tasks
}
function Stop-App {
    foreach ($task in (Get-AppTasks)) { Stop-ScheduledTask -TaskName $task.TaskName }
    foreach ($record in (Read-State)) {
        if (Get-OwnedProcess $record) {
            & taskkill.exe /PID $record.Pid /T /F | Out-Null
            if ($LASTEXITCODE -ne 0 -and (Get-OwnedProcess $record)) { throw "Could not stop $($record.Name)." }
        }
    }
    Remove-Item $StateFile -ErrorAction SilentlyContinue
    $deadline = (Get-Date).AddSeconds(15)
    do {
        $listeners = @(Get-NetTCPConnection -State Listen -LocalPort 5080,3000 -ErrorAction SilentlyContinue)
        if ($listeners.Count -eq 0) { break }
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $deadline)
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
    if (!(Test-Path (Join-Path $ApiOutput 'Scoutzo.Api.dll')) -or !(Test-Path $WebServer)) {
        throw 'Production build is missing. Run .\app.ps1 deploy first.'
    }
    foreach ($record in (Read-State)) {
        if (Get-OwnedProcess $record) { throw 'An app window is already running. Use restart instead.' }
    }
    Test-Ports
    $tasks = @(Get-AppTasks)
    if ($tasks.Count -gt 0) {
        if ($tasks.Count -ne 2) { throw 'One startup task is missing. Restore it before starting.' }
        foreach ($task in $tasks) { Start-ScheduledTask -TaskName $task.TaskName }
        Write-Host 'Background startup requested. Use .\app.ps1 status to check HTTP responses.'
        Write-Host "Logs: $Root\.scoutzo-runtime\logs"
        return
    }
    $safeRoot = $Root.Replace("'", "''")
    $apiCode = @"
`$Host.UI.RawUI.WindowTitle = 'Scoutzo API - ScoutzoLocal database'
Set-Location '$safeRoot\.scoutzo-runtime\api'
`$env:DOTNET_ENVIRONMENT = 'Production'
`$env:ASPNETCORE_ENVIRONMENT = 'Production'
`$env:App__PublicUrl = 'https://home.scoutzo.app'
`$env:ConnectionStrings__Scoutzo = 'Server=.\SQLEXPRESS;Database=ScoutzoLocal;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
`$env:Database__MigrateOnStartup = 'false'
# Saved keys are decrypted here, into this process only: never on a command line or in a file.
`$secretFile = Join-Path `$env:LOCALAPPDATA 'ScoutzoLocalLauncher\secrets.xml'
if (Test-Path `$secretFile) {
    `$secrets = Import-Clixml `$secretFile
    foreach (`$key in `$secrets.Keys) {
        [Environment]::SetEnvironmentVariable(`$key, [Net.NetworkCredential]::new('', `$secrets[`$key]).Password, 'Process')
    }
    Write-Host "Loaded `$(`$secrets.Count) saved keys."
}
dotnet .\Scoutzo.Api.dll --urls http://127.0.0.1:5080
Write-Host 'API stopped. Review output above.'
Read-Host 'Press Enter to close'
"@
    $webCode = @"
`$Host.UI.RawUI.WindowTitle = 'Scoutzo website - production test'
Set-Location '$safeRoot\web\.next\standalone'
`$env:SCOUTZO_API_URL = 'http://127.0.0.1:5080'
`$env:NODE_ENV = 'production'
`$env:HOSTNAME = '127.0.0.1'
`$env:PORT = '3000'
node .\server.js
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
    $previousApiUrl = $env:SCOUTZO_API_URL
    $previousNodeEnv = $env:NODE_ENV
    try {
        & dotnet publish $ApiProject -c Release -o $ApiOutput
        if ($LASTEXITCODE -ne 0) { throw 'Backend build failed. App remains offline.' }
        Set-Location $Web
        $env:NODE_ENV = 'development'
        if (Test-Path 'package-lock.json') { & npm.cmd ci } else { & npm.cmd install }
        if ($LASTEXITCODE -ne 0) { throw 'Dependency installation failed. App remains offline.' }
        $env:NODE_ENV = 'production'
        $env:SCOUTZO_API_URL = 'http://127.0.0.1:5080'
        & npm.cmd run build
        if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed. App remains offline.' }
        if (!(Test-Path $WebServer)) { throw 'Expected .next\standalone\server.js was not generated. Send the build output.' }
        $standalone = Join-Path $Web '.next\standalone'
        New-Item -ItemType Directory -Force (Join-Path $standalone '.next') | Out-Null
        foreach ($name in @('public', '.next\static')) {
            $source = Join-Path $Web $name
            $target = Join-Path $standalone $name
            if (Test-Path $target) { Remove-Item $target -Recurse -Force }
            if (Test-Path $source) { Copy-Item $source $target -Recurse -Force }
        }
    } finally {
        $env:SCOUTZO_API_URL = $previousApiUrl
        $env:NODE_ENV = $previousNodeEnv
        Pop-Location
    }
}
switch ($Action) {
    'start' { Start-App }
    'restart' { Stop-App; Start-App }
    'appoffline' { Stop-App }
    'deploy' { Stop-App; Test-Ports; Build-App; Start-App }
    'secret-set' { Set-Secret }
    'secret-remove' { Remove-Secret }
    'secret-list' {
        $secrets = Read-Secrets
        if ($secrets.Count -eq 0) { Write-Host 'No saved keys.' }
        foreach ($key in ($secrets.Keys | Sort-Object)) { Write-Host $key }
    }
    'status' {
        foreach ($task in (Get-AppTasks)) {
            $info = Get-ScheduledTaskInfo -TaskName $task.TaskName
            Write-Host "$($task.TaskName): $($task.State), last result $($info.LastTaskResult)"
        }
        foreach ($target in @(@{Name='API';Url='http://localhost:5080/health'},@{Name='Website';Url='http://localhost:3000'})) {
            try {
                $r = Invoke-WebRequest $target.Url -UseBasicParsing -TimeoutSec 10
                Write-Host "$($target.Name): HTTP $($r.StatusCode)"
            } catch { Write-Host "$($target.Name): unavailable or returned an error" }
        }
    }
}
