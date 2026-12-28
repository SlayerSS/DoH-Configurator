# Offline. Replace OS interfaces before invoking the transaction.
$ErrorActionPreference='Stop'
$code=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../Network.ps1'))
$null=[scriptblock]::Create($code)
if($code.Contains('"')) { throw 'Unexpected command line double quote' }
$code=$code.Replace("Join-Path ([Environment]::SystemDirectory) 'netsh.exe'","'FakeNet'").Replace('exit 0','return').Replace('exit 1','return')
if(!$code.Contains("'FakeNet'")) {throw 'No netsh mock'}
$body=[scriptblock]::Create($code)
function FakeNet {
    $global:LASTEXITCODE=0
    if($args -notcontains 'name=9') {throw ('Wrong index '+$args)}
    if($args -contains 'source=dhcp') { $script:dns=@();return }
    if($args -contains 'set') {$script:dns=@()}
    foreach($a in $args) {if($a -match '^address=(.+)$') {$script:dns+=$Matches[1]}}
}
function Get-NetIPConfiguration { [pscustomobject]@{InterfaceIndex=9;IPv4DefaultGateway=1;NetAdapter=@{Status='Up'}} }
function Get-NetAdapter {param($InterfaceIndex,[switch]$IncludeHidden) [pscustomobject]@{InterfaceGuid='12345678-1234-1234-1234-123456789abc';ifIndex=9;Name='Mock'} }
function Get-DnsClientDohServerAddress { $script:config }
function Get-DnsClientServerAddress { @{ServerAddresses=$script:dns} }
function Add-DnsClientDohServerAddress { param($ServerAddress,$DohTemplate,$AutoUpgrade,$AllowFallbackToUdp)
    $script:config=[pscustomobject]@{ServerAddress=$ServerAddress;DohTemplate=$DohTemplate;AutoUpgrade=$AutoUpgrade;AllowFallbackToUdp=$AllowFallbackToUdp} }
function Set-DnsClientDohServerAddress {param($ServerAddress,$DohTemplate,$AutoUpgrade,$AllowFallbackToUdp) Add-DnsClientDohServerAddress @PSBoundParameters}
function Remove-DnsClientDohServerAddress {$script:config=$null}
function Test-Path {return $true}
function Get-ItemProperty { @{Snapshot=$script:snapshot;NameServer='8.8.8.8,8.8.4.4'} }
function New-ItemProperty {param($Path,$Name,$PropertyType,$Value) $script:snapshot=$Value}
function Remove-ItemProperty {$script:snapshot=$null}
function Resolve-DnsName {if($script:failure){ throw 'Network error' }}
function RunMock($endpoint,$ok) {
    $env:SLAYER_ENDPOINT=$endpoint
    $reply= & $body
    if($reply.StartsWith('OK ') -ne $ok) {throw $reply}
    Write-Output $reply
}
$env:SLAYER_IP=''
$env:SLAYER_MANUAL='0'
$target='https://1.1.1.1/dns-query'
RunMock $target $true
if(!$snapshot -or $dns[0] -ne '1.1.1.1'){throw 'No snapshot or DNS'}
RunMock $target $false
RunMock '' $true
if($snapshot -or $config -or $dns -join ',' -ne '8.8.8.8,8.8.4.4'){throw 'Restore failed'}
Add-DnsClientDohServerAddress '1.1.1.1' $target $false $true
$failure=$true
RunMock $target $false
if($snapshot -or $config.AutoUpgrade -or !$config.AllowFallbackToUdp){throw 'Rollback failed'}
$env:SLAYER_MANUAL='1'
$env:SLAYER_IP='192.0.2.44'
RunMock 'https://offline.invalid/dns-query' $true
if($dns[0] -ne '192.0.2.44' -or !$snapshot) {throw 'Manual IP not retained'}
RunMock '' $true
if($snapshot -or $dns -join ',' -ne '8.8.8.8,8.8.4.4') {throw 'Manual restore failed'}
$env:SLAYER_MANUAL='0'
$env:SLAYER_IP=''
$failure=$false
RunMock $target $true
function FakeNet {$global:LASTEXITCODE=1}
RunMock '' $false
if(!$snapshot){throw 'Lost backup'}
'PASS 8 mock scenarios'
