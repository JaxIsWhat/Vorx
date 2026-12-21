# Vorx installer
# Usage: irm https://raw.githubusercontent.com/JaxIsWhat/Vorx/master/Resources/Installer/installer.ps1 | iex

function Install-Vorx {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

    $releaseApi = 'https://api.github.com/repos/JaxIsWhat/Vorx/releases/latest'
    $configUrl  = 'https://raw.githubusercontent.com/JaxIsWhat/Vorx/master/Resources/Git/BepInEx.cfg'
    $bepinexUrl = 'https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip'
    $pluginName = 'Vorx.dll'

    Write-Host "Vorx Installer" -ForegroundColor Yellow
    Write-Host ''

    # Find Gorilla Tag
    $candidates = @(
        'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag',
        'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag'
    )
    foreach ($drive in [char[]](67..90)) {
        $candidates += "${drive}:\SteamLibrary\steamapps\common\Gorilla Tag"
        $candidates += "${drive}:\Steam\steamapps\common\Gorilla Tag"
    }
    $gamePath = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1

    if (-not $gamePath) {
        Write-Host 'Gorilla Tag directory not found.' -ForegroundColor Red
        $gamePath = (Read-Host 'Enter where Gorilla Tag is on your PC').Trim('"', ' ')
        if (-not (Test-Path -LiteralPath $gamePath)) {
            Write-Host 'Error: that folder does not exist!' -ForegroundColor Red
            return
        }
    }
    Write-Host "Found Gorilla Tag: $gamePath"

    $zip = Join-Path $env:TEMP 'BPNX54234.zip'
    try {
        Write-Host '[1/4] Downloading BepInEx...'
        Invoke-WebRequest -Uri $bepinexUrl -OutFile $zip -UseBasicParsing
        Write-Host '[2/4] Extracting BepInEx...'
        Expand-Archive -Path $zip -DestinationPath $gamePath -Force
    }
    finally {
        Remove-Item -LiteralPath $zip -ErrorAction SilentlyContinue
    }

    $configDir  = Join-Path $gamePath 'BepInEx\config'
    $pluginsDir = Join-Path $gamePath 'BepInEx\plugins'
    New-Item -ItemType Directory -Force -Path $configDir, $pluginsDir | Out-Null

    Write-Host '[3/4] Downloading latest config...'
    Invoke-WebRequest -Uri $configUrl -OutFile (Join-Path $configDir 'BepInEx.cfg') -UseBasicParsing

    Write-Host "[4/4] Downloading Vorx..."
    $release = Invoke-RestMethod -Uri $releaseApi
    $asset = $release.assets | Where-Object { $_.name -eq $pluginName } | Select-Object -First 1
    if (-not $asset) {
        Write-Host 'Failed to find the latest release of the menu, please report to Discord' -ForegroundColor Red
        return
    }
    Invoke-WebRequest -Uri $asset.browser_download_url -OutFile (Join-Path $pluginsDir "Vorx.dll") -UseBasicParsing

    Write-Host ''
    Write-Host 'Congratulations, you now have the menu!' -ForegroundColor Green
}

try { Install-Vorx }
catch { Write-Host "Install failed: $($_.Exception.Message)" -ForegroundColor Red }
