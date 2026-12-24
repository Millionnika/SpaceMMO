# Run as administrator on the server PC.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$settings=Get-Content "$env:LOCALAPPDATA\SpaceMMO\Dev70\network.json" -Raw | ConvertFrom-Json
$network=Get-NetIPAddress -IPAddress $settings.lan -AddressFamily IPv4
$rules=@(
    @{Protocol='TCP';LocalPort=8443;Program="$root\GameService\bin\Debug\net10.0\GameService.exe"},
    @{Protocol='UDP';LocalPort=7777;Program="$root\SpaceMMO\Builds\Network70\SpaceMMO.exe"}
)
foreach($rule in $rules){
    if(!(Test-Path -LiteralPath $rule.Program)){throw 'Build first'}
    $name="SpaceMMO-$($rule.Protocol)-$($rule.LocalPort)"
    if(Get-NetFirewallRule -Name $name -ErrorAction SilentlyContinue){continue}
    New-NetFirewallRule @rule -Name $name -DisplayName $name -Direction Inbound -Action Allow -LocalAddress $network.IPAddress -InterfaceAlias $network.InterfaceAlias -Profile Any
}
