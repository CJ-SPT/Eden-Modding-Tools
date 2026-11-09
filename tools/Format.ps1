[CmdletBinding()]
param([switch]$Check)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $style = @('format', 'style', 'Eden.Modding.Tools.slnx', '--no-restore', '--severity', 'warn')
    if ($Check) { $style += '--verify-no-changes' }
    & dotnet @style
    if ($LASTEXITCODE -ne 0) { throw 'Style verification failed.' }
    $action = if ($Check) { 'check' } else { 'format' }
    if ($Check) { & dotnet csharpier $action . }
    else { & dotnet csharpier $action . --no-cache }
    if ($LASTEXITCODE -ne 0) { throw 'Formatting verification failed.' }
    & python tools/check_width.py
    if ($LASTEXITCODE -ne 0) { throw 'Line-width verification failed.' }
}
finally { Pop-Location }
