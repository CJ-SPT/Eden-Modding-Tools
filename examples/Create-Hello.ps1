[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Reference,
    [Parameter(Mandatory)][string]$Destination
)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
& dotnet run --project (Join-Path $repositoryRoot 'src/Eden.Modding.Tools.Cli') -- `
    new Combined example.hello $Destination $Reference
if ($LASTEXITCODE -ne 0) { throw 'Example project generation failed.' }
