$ErrorActionPreference = 'Stop'

$packageArgs = @{
  packageName    = $env:ChocolateyPackageName
  softwareName   = 'SnapApp Translate*'
  fileType       = 'exe'
  url            = 'https://github.com/founden-bot/snapapp-translate-windows/releases/download/v1.1.1/SnapApp-Translate-Setup-1.1.1.exe'
  checksum       = 'e674d782f82a8ba44c20897f9c848f580fffba365a1189e8d0c4dbca5b8c544b'
  checksumType   = 'sha256'
  silentArgs     = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
  validExitCodes = @(0)
}

Install-ChocolateyPackage @packageArgs
