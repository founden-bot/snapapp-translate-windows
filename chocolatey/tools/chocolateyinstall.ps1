$ErrorActionPreference = 'Stop'

$packageArgs = @{
  packageName    = $env:ChocolateyPackageName
  softwareName   = 'SnapApp Translate*'
  fileType       = 'exe'
  url            = 'https://github.com/founden-bot/snapapp-translate-windows/releases/download/v1.0.0/SnapApp-Translate-Setup-1.0.0.exe'
  checksum       = '0000000000000000000000000000000000000000000000000000000000000000'
  checksumType   = 'sha256'
  silentArgs     = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
  validExitCodes = @(0)
}

Install-ChocolateyPackage @packageArgs
