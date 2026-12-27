$ErrorActionPreference = 'Stop'

$packageArgs = @{
  packageName    = $env:ChocolateyPackageName
  softwareName   = 'SnapApp Translate*'
  fileType       = 'exe'
  url            = 'https://github.com/founden-bot/snapapp-translate-windows/releases/download/v1.1.0/SnapApp-Translate-Setup-1.1.0.exe'
  checksum       = '62a7c51d19766ec01eaeba77afdec9112346d3a49a8ce7d929ec2fdeefd2b232'
  checksumType   = 'sha256'
  silentArgs     = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
  validExitCodes = @(0)
}

Install-ChocolateyPackage @packageArgs
