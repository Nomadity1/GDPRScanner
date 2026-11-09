param(
    [Parameter(Mandatory = $true)][string]$BuildOutput,
    [Parameter(Mandatory = $true)][string]$BrowserRoot
)

$ErrorActionPreference = 'Stop'
$installer = Join-Path $BuildOutput 'playwright.ps1'
$manifestPath = Join-Path $BuildOutput '.playwright\package\browsers.json'
if (!(Test-Path -LiteralPath $installer) -or !(Test-Path -LiteralPath $manifestPath)) {
    throw 'Playwright build output is incomplete. Build the API before publishing.'
}

# Use the installer from this build, so package updates also update Chromium.
# System certificate trust keeps HTTPS verification enabled during the download.
$env:PLAYWRIGHT_BROWSERS_PATH = $BrowserRoot
$env:NODE_OPTIONS = ($env:NODE_OPTIONS + ' --use-system-ca').Trim()
$windowsPowerShell = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
& $windowsPowerShell -NoProfile -ExecutionPolicy Bypass -File $installer install chromium --only-shell
if ($LASTEXITCODE -ne 0) {
    throw "Chromium installation failed with exit code $LASTEXITCODE. Publishing has been stopped."
}

# An older executable in the cache is not sufficient. Check the exact revision
# expected by this build, rather than accepting the first chrome executable found.
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$browser = @($manifest.browsers | Where-Object { $_.name -eq 'chromium-headless-shell' })
if ($browser.Count -ne 1 -or !$browser[0].revision) {
    throw 'The expected Chromium Headless Shell revision could not be determined.'
}
$revision = $browser[0].revision
$executable = Join-Path $BrowserRoot "chromium_headless_shell-$revision\chrome-headless-shell-win64\chrome-headless-shell.exe"
if (!(Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw "Chromium revision $revision is missing at $executable. Publishing has been stopped."
}
Write-Host "Verified Chromium Headless Shell revision $revision for this publish package."
