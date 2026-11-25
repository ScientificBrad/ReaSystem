$ErrorActionPreference='Stop'
$entries=@(
  @{system='GameGear';filename='bios.gg';expectedSize=1024;expectedMd5='672e104c3be3a238301aceffc3b23fd6';type='Original optional Game Gear BIOS'},
  @{system='AtariLynx';filename='lynxboot.img';expectedSize=512;expectedMd5='fcd403db69f54290b51035d82f835e7b';type='Original Atari Lynx boot image'},
  @{system='MegaDrive';filename='bios_MD.bin';expectedSize=2048;expectedMd5='d3293ebaaa7f4eb2a6766b68a0fb4609';type='Original optional 2KB TMSS startup ROM, No-Intro World variant'},
  @{system='GameBoyColor';filename='cgb_boot.bin';expectedSize=2304;expectedMd5='dbfce9db9deaa2567f6a84fde55f9680';type='Original Game Boy Color boot ROM'}
)
$log='D:\Emulation\GameGear\SOURCES\firmware_download_log.json'
$prior=Get-Content -LiteralPath $log -Raw | ConvertFrom-Json
foreach($entry in $entries){
  $path=Join-Path (Join-Path 'D:\Emulation' $entry.system) ('BOOTROM\'+$entry.filename)
  if(-not(Test-Path -LiteralPath $path)){throw ('Missing BIOS: '+$path)}
  $bytes=(Get-Item -LiteralPath $path).Length
  $md5=(Get-FileHash -LiteralPath $path -Algorithm MD5).Hash.ToLowerInvariant()
  $sha256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
  if($bytes -ne $entry.expectedSize -or $md5 -ne $entry.expectedMd5){throw ('BIOS verification FAILED: '+$entry.system)}
  $old=$prior | Where-Object {$_.system -eq $entry.system}
  $old.status='PASS'
  $out=[ordered]@{
     system=$entry.system
     status='VERIFIED_KNOWN_DUMP'
     originalFirmware=$true
     redistributionPermission='Not verified; do not publish original firmware'
     type=$entry.type
     path=$path
     size=$bytes
     md5=$md5
     sha256=$sha256
     source=$old.url
     sourceBlobSha=$old.blob_sha
  }
  $out | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path 'D:\Emulation' ($entry.system+'\SOURCES\firmware_manifest.json')) -Encoding UTF8
  Write-Output ('PASS '+$entry.system+' '+$entry.filename+' '+$bytes+' bytes MD5 '+$md5)
}
$prior | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $log -Encoding UTF8
Write-Output 'All four firmware files validated.'
