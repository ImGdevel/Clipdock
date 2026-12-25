param([string]$Runtime = [System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier)
$ErrorActionPreference='Stop'
if (!$Runtime) { $Runtime='win-x64' }
Push-Location $PSScriptRoot
try {
    dotnet publish -c Release -r $Runtime --self-contained true -o "artifacts/$Runtime"
    if ($LASTEXITCODE) { throw 'Publish failed' }
} finally { Pop-Location }
