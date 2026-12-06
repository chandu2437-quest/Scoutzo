# Run on the Windows HOME SERVER, from Scoutzo-main, as administrator.
param([string]$RunAsUser)
$ErrorActionPreference = 'Stop'
$Root = $PSScriptRoot
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Open PowerShell as administrator. The startup account can be a different Windows account.'
}
$api = Join-Path $Root '.scoutzo-runtime\api\Scoutzo.Api.dll'
$web = Join-Path $Root 'web\.next\standalone\server.js'
foreach ($file in @($api, $web, (Join-Path $Root 'app.ps1'))) {
    if (!(Test-Path $file)) { throw "Missing $file. Deploy the production build first." }
}
$dotnet = (Get-Command dotnet.exe -ErrorAction Stop).Source
$node = (Get-Command node.exe -ErrorAction Stop).Source
$sql = Get-Service -Name 'MSSQL$SQLEXPRESS' -ErrorAction Stop
$tunnel = Get-Service -Name 'cloudflared' -ErrorAction Stop
$taskNames = @('ScoutzoHome-API','ScoutzoHome-Web')
foreach ($name in $taskNames) {
    if (Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue) {
        throw "Task $name already exists. Setup has already run; use app.ps1 status or report the issue."
    }
}
Write-Host "Installer administrator: $($identity.Name)"
Write-Host 'Choose the Windows account that successfully ran Scoutzo with the local database.'
if ([string]::IsNullOrWhiteSpace($RunAsUser)) {
    $RunAsUser = Read-Host 'Startup account (copy whoami from a NORMAL PowerShell window under your app account)'
}
if ([string]::IsNullOrWhiteSpace($RunAsUser)) { throw 'A startup account is required.' }
Write-Host 'Use the startup account''s Windows PASSWORD, not its Windows Hello PIN. Do not share it in chat.'
$credential = Get-Credential -UserName $RunAsUser -Message 'Password for the Windows account that runs Scoutzo and accesses SQL Server'
if (!$credential) { throw 'Cancelled; startup was not changed.' }
Write-Host "Selected startup account: $($credential.UserName)"
$runtime = Join-Path $Root '.scoutzo-runtime'
$runner = Join-Path $runtime 'run-service.ps1'
$template = @'
param([ValidateSet('API','Web')][string]$Component)
$ErrorActionPreference = 'Stop'
$Root = '__ROOT__'
$LogDir = Join-Path $Root '.scoutzo-runtime\logs'
New-Item -ItemType Directory -Force $LogDir | Out-Null
$log = Join-Path $LogDir ($Component + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
# Keep the newest 20 logs for each component.
Get-ChildItem $LogDir -Filter "$Component-*.log" | Sort-Object LastWriteTime -Descending |
    Select-Object -Skip 19 | Remove-Item -Force -ErrorAction SilentlyContinue
try {
    if ($Component -eq 'API') {
        $deadline = (Get-Date).AddMinutes(3)
        do {
            if ((Get-Service 'MSSQL$SQLEXPRESS').Status -eq 'Running') { break }
            Start-Sleep -Seconds 5
        } while ((Get-Date) -lt $deadline)
        if ((Get-Service 'MSSQL$SQLEXPRESS').Status -ne 'Running') { throw 'SQL Express did not start.' }
        Set-Location (Join-Path $Root '.scoutzo-runtime\api')
        $env:DOTNET_ENVIRONMENT = 'Production'
        $env:ASPNETCORE_ENVIRONMENT = 'Production'
        $env:App__PublicUrl = 'https://home.scoutzo.app'
        $env:ConnectionStrings__Scoutzo = 'Server=.\SQLEXPRESS;Database=ScoutzoLocal;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
        $env:Database__MigrateOnStartup = 'false'
        # Native stderr is captured as log output, not a terminating PowerShell error.
        $ErrorActionPreference = 'Continue'
        & '__DOTNET__' .\Scoutzo.Api.dll --urls http://127.0.0.1:5080 >> $log 2>&1
    } else {
        Set-Location (Join-Path $Root 'web\.next\standalone')
        $env:SCOUTZO_API_URL = 'http://127.0.0.1:5080'
        $env:NODE_ENV = 'production'
        $env:HOSTNAME = '127.0.0.1'
        $env:PORT = '3000'
        $ErrorActionPreference = 'Continue'
        & '__NODE__' .\server.js >> $log 2>&1
    }
} catch { $_ | Out-String | Add-Content $log }
# A server should stay running. Any exit asks Task Scheduler to restart it.
exit 1
'@
$template = $template.Replace('__ROOT__', $Root.Replace("'","''")).Replace('__DOTNET__', $dotnet.Replace("'","''")).Replace('__NODE__', $node.Replace("'","''"))
Set-Content -Path $runner -Value $template -Encoding UTF8
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew `
    -RestartCount 10 -RestartInterval (New-TimeSpan -Minutes 1) `
    -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
$registered = @()
try {
    foreach ($component in @('API','Web')) {
        $trigger = New-ScheduledTaskTrigger -AtStartup
        $trigger.Delay = if ($component -eq 'API') { 'PT30S' } else { 'PT45S' }
        $action = New-ScheduledTaskAction -Execute "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" `
            -Argument "-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File `"$runner`" -Component $component" -WorkingDirectory $Root
        $name = "ScoutzoHome-$component"
        Register-ScheduledTask -TaskName $name -Action $action -Trigger $trigger -Settings $settings `
            -User $credential.UserName -Password $credential.GetNetworkCredential().Password `
            -RunLevel Limited -Description "Scoutzo home server: $Root" | Out-Null
        $registered += $name
    }
} catch {
    foreach ($name in $registered) { Unregister-ScheduledTask -TaskName $name -Confirm:$false }
    throw
} finally { $credential = $null }
Set-Service -Name 'MSSQL$SQLEXPRESS' -StartupType Automatic
Set-Service -Name 'cloudflared' -StartupType Automatic
Start-Service -Name 'MSSQL$SQLEXPRESS'
Start-Service -Name 'cloudflared'
& (Join-Path $Root 'app.ps1') restart
Write-Host 'Startup tasks installed. They run without Windows sign-in and retry failures up to 10 times.'
Write-Host "Logs: $runtime\logs"
Write-Host 'Check app.ps1 status, then reboot and verify home.scoutzo.app from the development computer.'
Write-Host 'If your Windows password changes, update the saved password on BOTH tasks in Task Scheduler.'
