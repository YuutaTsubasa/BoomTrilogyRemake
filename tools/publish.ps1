[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('win-x64', 'linux-x64')][string] $RuntimeIdentifier,
    [Parameter(Mandatory)][string] $Bundle,
    [ValidatePattern('^[0-9a-fA-F]{64}$')][string] $BundleSha256
)

$ErrorActionPreference = 'Stop'
$source = Get-Item -LiteralPath $Bundle
if ($source -isnot [IO.FileInfo]) { throw "Expected a bundle file at $Bundle." }

$project = Split-Path $PSScriptRoot
$buildId = [Guid]::NewGuid().ToString('N')
$work = [IO.Directory]::CreateDirectory((Join-Path $project 'artifacts/publish-work'))
$staging = Join-Path $work.FullName $buildId
$output = [IO.Directory]::CreateDirectory((Join-Path $project "artifacts/publish/$RuntimeIdentifier"))
$destination = Join-Path $output.FullName $buildId
$snapshot = Join-Path $work.FullName "$buildId.boomassets"

Push-Location -LiteralPath $project
try {
    [IO.File]::Copy($source.FullName, $snapshot)
    if ($BundleSha256 -and (Get-FileHash -LiteralPath $snapshot -Algorithm SHA256).Hash -ne $BundleSha256) {
        throw 'The copied bundle does not match the supplied SHA-256.'
    }
    dotnet run --project src/Boom.AssetLinks -c Release -- verify-local $snapshot | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Local bundle verification failed.' }

    dotnet publish src/Boom.Player -c Release -r $RuntimeIdentifier --self-contained true -o $staging | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Player publish failed for $RuntimeIdentifier." }

    [IO.File]::Move($snapshot, (Join-Path $staging 'boom.local.boomassets'))
    [IO.Directory]::Move($staging, $destination)
    $destination
}
finally {
    Pop-Location
    if ([IO.File]::Exists($snapshot)) { [IO.File]::Delete($snapshot) }
    if ([IO.Directory]::Exists($staging)) {
        $partial = Get-Item -LiteralPath $staging
        if ($partial.Parent.FullName -eq $work.FullName -and $partial.Name -eq $buildId) {
            Remove-Item -LiteralPath $partial.FullName -Recurse -Force
        }
    }
}
