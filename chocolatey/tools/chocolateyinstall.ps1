$ErrorActionPreference = 'Stop'

$packageArgs = @{
  packageName    = $env:ChocolateyPackageName
  softwareName   = 'SnapApp Translate*'
  fileType       = 'exe'
  url            = 'https://github.com/founden-bot/snapapp-translate-windows/releases/download/v1.0.0/SnapApp-Translate-Setup-1.0.0.exe'
  checksum       = '6166601c4a8ca20f758202aa8b2d4692ad953a44a511560f9c2aef9bd2f253e5'
  checksumType   = 'sha256'
  silentArgs     = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
  validExitCodes = @(0)
}

Install-ChocolateyPackage @packageArgs
