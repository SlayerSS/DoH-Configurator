[Console]::OutputEncoding = [Text.Encoding]::UTF8
$ErrorActionPreference = 'Stop'
$root = 'HKLM:\SOFTWARE\SlayerNSK\DoHConfigurator'
$url = $env:SLAYER_ENDPOINT
function Template($ip) {
    Get-DnsClientDohServerAddress | Where-Object { $_.ServerAddress -eq $ip }
}
function Interface($guid) {
    $items = @(Get-NetAdapter -IncludeHidden | Where-Object { $_.InterfaceGuid -eq [guid]$guid })
    if ($items.Count -ne 1) { throw 'Не найден сетевой адаптер. Резервная копия сохранена.' }
    return $items[0].ifIndex
}
function Current($index) {
    (Get-DnsClientServerAddress -InterfaceIndex $index -AddressFamily IPv4).ServerAddresses
}
function Put($index,$ips) {
    $net = Join-Path ([Environment]::SystemDirectory) 'netsh.exe'
    if (!$ips) {
        & $net interface ipv4 set dnsservers name=$index source=dhcp | Out-Null
        if ($LASTEXITCODE) { throw 'Ошибка возврата DHCP' }
        return
    }
    $n=0
    foreach ($addr in $ips) {
        $n++
        if ($n -eq 1) {
            & $net interface ipv4 set dnsservers name=$index source=static address=$addr validate=no | Out-Null
        } else {
            & $net interface ipv4 add dnsservers name=$index address=$addr index=$n validate=no | Out-Null
        }
        if ($LASTEXITCODE) { throw 'Ошибка установки DNS IPv4' }
    }
    if (((Current $index) -join ',') -ne ($ips -join ',')) { throw 'Windows не подтвердила DNS' }
}
function Undo($saved) {
    $index=Interface $saved.Guid
    Put $index $saved.Servers
    $old=$saved.Old
    $ip=$saved.IP
    $now=Template $ip
    if ($now -and $now.DohTemplate -ne $saved.Url -and $now.DohTemplate -ne $old.DohTemplate) {
        throw 'Шаблон изменён вне программы. Копия сохранена.'
    }
    if ($old) {
        $argsMap=@{ServerAddress=$ip;DohTemplate=$old.DohTemplate;AutoUpgrade=[bool]$old.AutoUpgrade;AllowFallbackToUdp=[bool]$old.AllowFallbackToUdp}
        if ($now) { Set-DnsClientDohServerAddress @argsMap | Out-Null }
        else { Add-DnsClientDohServerAddress @argsMap | Out-Null }
    } elseif ($now) {
        Remove-DnsClientDohServerAddress -ServerAddress $ip -Confirm:$false | Out-Null
    }
    $check=Template $ip
    if ($old) {
        if (!$check -or $check.DohTemplate -cne $old.DohTemplate -or $check.AutoUpgrade -ne $old.AutoUpgrade -or $check.AllowFallbackToUdp -ne $old.AllowFallbackToUdp) { throw 'Шаблон не восстановлен' }
    } elseif ($check) { throw 'Не удалось удалить временный шаблон' }
    Remove-ItemProperty -Path $root -Name Snapshot
}
try {
    $saved=$null
    if (Test-Path $root) {
        $json=(Get-ItemProperty $root).Snapshot
        if ($json) { $saved=$json | ConvertFrom-Json }
    }
    if (!$url) {
        if (!$saved) { throw 'Нет копии Windows версии 2.0.' }
        Undo $saved
        Write-Output 'OK Настройки IPv4 восстановлены.'
        exit 0
    }
    if ($saved) { throw 'Перед сменой сервера восстановите предыдущие настройки Windows.' }
    $list=@(Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' })
    if ($list.Count -ne 1) { throw 'Нужен один активный адаптер с IPv4-шлюзом.' }
    $adapter=Get-NetAdapter | Where-Object { $_.ifIndex -eq $list[0].InterfaceIndex }
    if (!$adapter) { throw 'Интерфейс не найден' }
    $guid=([guid]$adapter.InterfaceGuid).ToString('B')
    $path='HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\'+$guid
    $servers=@((Get-ItemProperty $path).NameServer -split '[,;\s]+' | Where-Object { $_ })
    foreach ($s in $servers) { if (([ipaddress]$s).AddressFamily -ne 'InterNetwork') { throw 'Смешанная конфигурация DNS' } }
    $manual=$env:SLAYER_MANUAL -eq '1'
    if ($manual -and $env:SLAYER_IP) {
        $ip=([ipaddress]$env:SLAYER_IP).IPAddressToString
        if (([ipaddress]$ip).AddressFamily -ne 'InterNetwork') { throw 'Требуется IPv4' }
    } else {
        $ip=([Net.Dns]::GetHostAddresses(([uri]$url).DnsSafeHost) | Where-Object { $_.AddressFamily -eq 'InterNetwork' } | Select-Object -First 1).IPAddressToString
    }
    if (!$ip) { throw 'Нет IPv4 сервера. Введите его вручную.' }
    $old=Template $ip | Select-Object DohTemplate,AutoUpgrade,AllowFallbackToUdp
    if ($old -and $old.DohTemplate -cne $url) { throw 'Этот IP уже занят другим шаблоном DoH.' }
    $saved=[pscustomobject]@{Guid=$guid;Servers=$servers;IP=$ip;Url=$url;Old=$old}
    if (!(Test-Path $root)) { New-Item -Path $root -Force | Out-Null }
    New-ItemProperty -Path $root -Name Snapshot -PropertyType String -Value ($saved | ConvertTo-Json -Compress) | Out-Null
    try {
        if ($old) {
            Set-DnsClientDohServerAddress -ServerAddress $ip -DohTemplate $url -AutoUpgrade $true -AllowFallbackToUdp $false | Out-Null
        } else {
            Add-DnsClientDohServerAddress -ServerAddress $ip -DohTemplate $url -AutoUpgrade $true -AllowFallbackToUdp $false | Out-Null
        }
        $now=Template $ip
        if (!$now.AutoUpgrade -or $now.AllowFallbackToUdp -or $now.DohTemplate -cne $url) { throw 'Не подтверждён строгий DoH' }
        Put $adapter.ifIndex @($ip)
        if (!$manual) { Resolve-DnsName example.org -Type A -DnsOnly -QuickTimeout | Out-Null }
    } catch {
        $reason=$_.Exception.Message
        Undo $saved
        throw ('Откат выполнен. '+$reason)
    }
    if ($manual) { Write-Output ('OK IPv4 '+$ip+' записан вручную. Доступность не проверена.'); exit 0 }
    Write-Output ('OK Windows IPv4 · '+$adapter.Name+' · '+$ip+' · шаблон проверен. Политики браузеров сохранены.')
} catch { Write-Output ('Ошибка Windows · '+$_.Exception.Message); exit 1 }
