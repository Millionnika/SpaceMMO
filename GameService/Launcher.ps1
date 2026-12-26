param([ValidateSet("Local","Friends","Internet","Stop")] [string]$Mode,
      [string]$State="$env:LOCALAPPDATA\SpaceMMO\Dev70")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force $State | Out-Null
$dev=Join-Path $PSScriptRoot 'Dev.ps1'
trap {
    $_.Exception.Message | Set-Content "$State\launcher-error.txt" -Encoding UTF8
    exit 1
}
$player=[IO.Path]::GetFullPath("$PSScriptRoot\..\SpaceMMO\Builds\Network70\SpaceMMO.exe")
$apiPath=Join-Path $PSScriptRoot 'bin\Debug\net10.0\GameService.exe'
$pg='D:\PostgreSQL\18\bin'
if(!(Test-Path "$pg\pg_ctl.exe")){ $pg="$env:ProgramFiles\PostgreSQL\18\bin" }
$options=@{State=$State;PgBin=$pg}
function Get-ManagedProcess($name,$path){
    $file="$State\$name.pid"
    if(!(Test-Path $file)){return}
    $process=Get-Process -Id ([int](Get-Content $file)) -ErrorAction SilentlyContinue
    if($process -and $process.Path -eq $path){return $process}
}
function Stop-ManagedStack {
    $game=Get-ManagedProcess game $player
    if($game){
        & $dev @options -Action StopServer
        # World checkpoint (15s) plus profile drain (10s) and process shutdown.
        if(!$game.WaitForExit(30000)){throw 'Server still saving. Retry Stop.'}
    }
    $api=Get-ManagedProcess api $apiPath
    if($api){
        $api.Kill()
        $api.WaitForExit()
    }
    if(Test-Path "$State\managed-db"){
        if(Test-Path "$State\pgdata\postmaster.pid"){
            & $dev @options -Action Stop | Out-Null
            if($LASTEXITCODE){throw 'PostgreSQL stop failed'}
        }
        Remove-Item -LiteralPath "$State\managed-db"
    }
}
function Test-ApiReady {
    try { return (Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 http://127.0.0.1:5087/health).StatusCode -eq 200 }
    catch {return $false}
}
$lock=[IO.File]::Open("$State\launcher.lock",'OpenOrCreate','ReadWrite','None')
try {
    if($Mode -eq 'Stop'){
        Stop-ManagedStack
        'STOPPED'
        return
    }
    if(Get-ManagedProcess game $player){
        if((Get-Content "$State\mode.txt") -ne $Mode){throw 'Stop the running server first'}
        if(!(Test-ApiReady)){throw 'Account service offline. Stop server and restart.'}
        Get-Content "$State\endpoint.txt"
        return
    }
    $listen='127.0.0.1'
    $endpoint=$listen
    if($Mode -eq 'Internet'){
        $network=Get-Content "$State\network.json" -Raw | ConvertFrom-Json
        $listen=$network.lan
        if(!(Get-NetIPAddress -IPAddress $listen -ErrorAction SilentlyContinue)){throw 'LAN address changed. Check router forwarding.'}
        $env:SPACE_INTERNET_IP=$listen
    }
    if($Mode -eq 'Friends'){
        $tailscale="$env:ProgramFiles\Tailscale\tailscale.exe"
        if(!(Test-Path $tailscale)){throw 'Install Tailscale first'}
        $net=& $tailscale status --json | ConvertFrom-Json
        if($net.BackendState -ne 'Running'){throw 'Sign in to Tailscale'}
        $listen=& $tailscale ip -4
        $endpoint=$net.Self.DNSName.TrimEnd('.')
        if(!$listen -or $endpoint -notlike '*.ts.net'){throw 'Check Tailscale MagicDNS'}
    }
    if(!(Test-Path "$pg\pg_ctl.exe")){throw 'PostgreSQL 18 not found'}
    if(!(Test-Path $player)){throw 'Missing Windows build'}
    if(Get-ManagedProcess api $apiPath){Stop-ManagedStack}
    if(Test-ApiReady){throw 'Another account service is running on 5087'}
    if([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveUdpListeners().Port -contains 7777){throw 'UDP 7777 busy'}
    dotnet build --nologo -p:NuGetAudit=false *> "$State\build.log"
    if($LASTEXITCODE){throw "Check $State\build.log"}
    if($Mode -eq 'Internet'){
        $keyName='SpaceMMO.Dev70.HTTPS'
        if(![Security.Cryptography.CngKey]::Exists($keyName)){
            [Security.Cryptography.CngKey]::Create([Security.Cryptography.CngAlgorithm]::Rsa,$keyName).Dispose()
        }
        $session=& $apiPath --create-session
        if($LASTEXITCODE -or $session[0] -notmatch '^[0-9A-F]{64}$'){throw 'Cannot create server certificate'}
        $pem=($session[1..($session.Length-1)] -join [Environment]::NewLine)+[Environment]::NewLine
        $parts=$pem -split '(?=-----BEGIN CERTIFICATE-----)'
        $env:SPACE_HTTPS_PEM=$parts[1]
        $env:SPACE_CA_PEM=$parts[2]
        $env:SPACE_TRANSPORT_PEM=$parts[3]
        $endpoint=$listen+'#'+$session[0]
        ($network.wan+'#'+$session[0]) | Set-Content "$State\invite.txt"
    }
    try {
        if(!(Test-Path "$State\pgdata\postmaster.pid")){New-Item -Force -ItemType File "$State\managed-db" | Out-Null}
        $api=& $dev @options -Action Api | Where-Object {$_ -is [Diagnostics.Process]}
        $api.Id | Set-Content "$State\api.pid"
        $limit=(Get-Date).AddSeconds(30)
        while(!(Test-ApiReady)){
            if($api.HasExited -or (Get-Date) -gt $limit){throw "Check $State\api-errors.log"}
            Start-Sleep -Milliseconds 300
        }
        if($Mode -eq 'Friends'){
            Invoke-WebRequest -UseBasicParsing -TimeoutSec 10 "https://${endpoint}:8443/health" | Out-Null
        }
        $log="$State\server.log"
        if(Test-Path $log){Move-Item -LiteralPath $log -Destination "$log.previous" -Force}
        $game=& $dev @options -Action Server -Listen $listen -Player $player
        $game.Id | Set-Content "$State\game.pid"
        $limit=(Get-Date).AddSeconds(45)
        while($true){
            if($game.HasExited -or (Get-Date) -gt $limit){throw "Check $log"}
            if((Test-Path $log) -and (Select-String -Quiet -SimpleMatch 'Dedicated server ready' -Path $log)){break}
            Start-Sleep -Milliseconds 300
        }
        $endpoint | Set-Content "$State\endpoint.txt"
        $Mode | Set-Content "$State\mode.txt"
        $endpoint
    } catch {
        Stop-ManagedStack
        throw
    }
} finally { $lock.Dispose() }
