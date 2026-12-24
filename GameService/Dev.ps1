param([string]$PgBin = 'D:\PostgreSQL\18\bin',
      [string]$State = "$env:LOCALAPPDATA\SpaceMMO\Dev70",
      [ValidateSet('Start','Stop','Backup','Restore','Server','StopServer','Import','Api')][string]$Action='Start',
      [string]$Login,[string]$Profile,
      [string]$Backup, [string]$Listen='127.0.0.1', [int]$Port=7777,
      [string]$Player="$PSScriptRoot\..\SpaceMMO\Builds\Network70\SpaceMMO.exe")
$ErrorActionPreference='Stop'
$bin=Join-Path $PgBin 'pg_ctl.exe'
$data=Join-Path $State 'pgdata'
New-Item -ItemType Directory -Force $State | Out-Null
$secret=Join-Path $State 'local.xml'
if (!(Test-Path $secret)) {
    if(Test-Path $data){throw 'Missing database credentials'}
    $r=[System.Security.Cryptography.RandomNumberGenerator]::Create()
    function New-SpaceSecret { $bytes=New-Object byte[] 32; $r.GetBytes($bytes); ConvertTo-SecureString ([Convert]::ToBase64String($bytes)) -AsPlainText -Force }
    @{db=New-SpaceSecret;key=New-SpaceSecret} | Export-Clixml $secret
}
$creds=Import-Clixml $secret
$dbPassword=[System.Net.NetworkCredential]::new('', $creds.db).Password
$env:SPACE_SERVER_KEY=[System.Net.NetworkCredential]::new('', $creds.key).Password
$env:SPACE_WORLD_FILE=Join-Path $State "world-$Port.json"
$signal=$env:SPACE_WORLD_FILE+'.stop'
if($Action -eq 'StopServer'){
    New-Item -ItemType File -Force -Path $signal | Out-Null
    return
}
if($Action -eq 'Server'){
    if(Test-Path -LiteralPath $signal){Remove-Item -LiteralPath $signal}
    if($Listen -notmatch '^[0-9.]+$' -or $Port -lt 1 -or $Port -gt 65535){throw 'Invalid endpoint'}
    Invoke-RestMethod http://127.0.0.1:5087/health | Out-Null
    $argsServer="-batchmode -nographics -spaceServer -spaceListen $Listen -spacePort $Port -logFile `"$State\server.log`""
    Start-Process -FilePath $Player -ArgumentList $argsServer -WindowStyle Hidden -PassThru
    return
}
if($Action -eq 'Stop'){
    & $bin -D $data stop -m fast
    return
}
if(!(Test-Path "$data\PG_VERSION")){
    $pwFile=Join-Path $State ([guid]::NewGuid().ToString())
    try {
        Set-Content -LiteralPath $pwFile -Value $dbPassword -Encoding ascii
        & "$PgBin\initdb.exe" -D $data -U spacedev --auth=scram-sha-256 "--pwfile=$pwFile" -E UTF8 --locale=C
    } finally {Remove-Item -LiteralPath $pwFile}
    if($LASTEXITCODE){throw 'initdb failed'}
}
& $bin -D $data status *> $null
if($LASTEXITCODE){
    $startArgs='-D "{0}" -l "{1}\db.log" -o "-h 127.0.0.1 -p 55470" -w start' -f $data,$State
    $control=Start-Process -FilePath $bin -ArgumentList $startArgs -WindowStyle Hidden -PassThru
    $control.WaitForExit()
    if($control.ExitCode){throw 'Database start failed'}
}
if($Action -in 'Backup','Restore'){
    $env:PGPASSWORD=$dbPassword
    if($Action -eq 'Backup'){
        if(!$Backup){$Backup=Join-Path $State ("pilots-"+(Get-Date -Format yyyyMMddHHmmss)+".dump")}
        if(Test-Path $Backup){throw 'Choose a new backup file'}
        & "$PgBin\pg_dump.exe" -h 127.0.0.1 -p 55470 -U spacedev -d postgres -Fc -f $Backup -t pilots
    }else{
        if(!$Backup -or !(Test-Path $Backup)){throw 'Backup path required'}
        $dest="restore_"+(Get-Date -Format yyyyMMddHHmmss)
        & "$PgBin\createdb.exe" -h 127.0.0.1 -p 55470 -U spacedev $dest
        if($LASTEXITCODE){throw 'Cannot create separate database'}
        & "$PgBin\pg_restore.exe" -h 127.0.0.1 -p 55470 -U spacedev -d $dest --exit-on-error $Backup
        if(!$LASTEXITCODE){& "$PgBin\psql.exe" -h 127.0.0.1 -p 55470 -U spacedev -d $dest -c 'SELECT count(*) FROM pilots'}
    }
    if($LASTEXITCODE){throw 'Database operation failed'}
    return
}
$env:SPACE_DB="Host=127.0.0.1;Port=55470;Database=postgres;Username=spacedev;Password=$dbPassword"
if($Action -eq 'Import'){
    if(!$Login -or !$Profile){throw 'Provide -Login and -Profile'}
    $source=(Resolve-Path -LiteralPath $Profile).Path
    Set-Location $PSScriptRoot
    dotnet run --no-launch-profile --no-build -- --import-pilot $Login $source
    exit $LASTEXITCODE
}
Set-Location $PSScriptRoot
if($Action -eq 'Api'){
    $app=Join-Path $PSScriptRoot 'bin\Debug\net10.0\GameService.exe'
    Start-Process -FilePath $app -ArgumentList '--urls "http://127.0.0.1:5087;http://127.0.0.1:5088"' -WindowStyle Hidden -PassThru -RedirectStandardOutput "$State\api.log" -RedirectStandardError "$State\api-errors.log"
    return
}
dotnet run --no-launch-profile --no-restore --urls http://127.0.0.1:5087
