$ErrorActionPreference='Stop'
$items=@(
  @{name='GameGear'; upstream='Sega - Game Gear'; file='bios.gg'; expected=1024; expectedMd5='672e104c3be3a238301aceffc3b23fd6'},
  @{name='AtariLynx'; upstream='Atari - Lynx'; file='lynxboot.img'; expected=512; expectedMd5='fcd403db69f54290b51035d82f835e7b'},
  @{name='MegaDrive'; upstream='Sega - Mega Drive - Genesis'; file='bios_MD.bin'; expected=2048; expectedMd5='d3293ebaaa7f4eb2a6766b68a0fb4609'},
  @{name='GameBoyColor'; upstream='Nintendo - Gameboy Color'; file='cgb_boot.bin'; expected=2304; expectedMd5='dbfce9db9deaa2567f6a84fde55f9680'}
)
$h=@{'User-Agent'='Historical-Emulation-Research'}
$out=@()
foreach($item in $items) {
    try {
        $api='https://api.github.com/repos/interface/retroarch_system/contents/'+[uri]::EscapeDataString($item.upstream)+'/'+$item.file+'?ref=libretro'
        $meta=Invoke-RestMethod -Uri $api -Headers $h
        $dest=Join-Path (Join-Path 'D:\Emulation' $item.name) ('BOOTROM\'+$item.file)
        Invoke-WebRequest -UseBasicParsing -Uri $meta.download_url -OutFile $dest -ErrorAction Stop
        $size=(Get-Item -LiteralPath $dest).Length
        $md5=(Get-FileHash -LiteralPath $dest -Algorithm MD5).Hash.ToLowerInvariant()
        $sha=(Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash.ToLowerInvariant()
        $status=if($size -eq $item.expected -and $md5 -eq $item.expectedMd5){'PASS'}else{'MISMATCH / investigate'}
        $out += [PSCustomObject]@{system=$item.name;filename=$item.file;bytes=$size;md5=$md5;sha256=$sha;status=$status;url=$meta.download_url;blob_sha=$meta.sha}
        Write-Output ("RESULT {0} {1} size={2} md5={3} status={4}" -f $item.name,$item.file,$size,$md5,$status)
    } catch {
        Write-Output ('FAILED '+$item.name+': '+$_.Exception.Message)
        $out += [PSCustomObject]@{system=$item.name;filename=$item.file;status='DOWNLOAD_FAILED';error=$_.Exception.Message}
    }
}
$out | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 'D:\Emulation\GameGear\SOURCES\firmware_download_log.json'
