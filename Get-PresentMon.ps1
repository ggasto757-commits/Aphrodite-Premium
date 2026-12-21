$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path "tools" | Out-Null
$release = Invoke-RestMethod -Uri "https://api.github.com/repos/GameTechDev/PresentMon/releases/latest" -Headers @{ "User-Agent" = "AphroditePremiumBuild" }
$asset = $release.assets | Where-Object { $_.name -match 'x64' -and ($_.name -match '\.exe$' -or $_.name -match '\.zip$') } | Select-Object -First 1
if (-not $asset) { throw "Could not find an x64 PresentMon EXE or ZIP asset in latest release." }
$download = "tools/" + $asset.name
Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $download
if ($asset.name -match '\.exe$') {
  Copy-Item $download "tools/PresentMon.exe" -Force
  Remove-Item $download -Force
} else {
  Expand-Archive -Path $download -DestinationPath "tools/unpacked" -Force
  $exe = Get-ChildItem "tools/unpacked" -Recurse -Filter "*.exe" | Where-Object { $_.Name -match '^PresentMon.*x64.*\.exe$|^PresentMon.*\.exe$' } | Select-Object -First 1
  if (-not $exe) { throw "PresentMon executable not found in release archive." }
  Copy-Item $exe.FullName "tools/PresentMon.exe" -Force
  Remove-Item $download,"tools/unpacked" -Recurse -Force
}
Write-Host "Bundled PresentMon release $($release.tag_name)"
