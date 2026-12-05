[CmdletBinding()]
param(
    [string] $Bundle,
    [string] $SaveDirectory
)

$ErrorActionPreference = 'Stop'
if (-not $Bundle) { $Bundle = Join-Path $PSScriptRoot 'boom.local.boomassets' }
$source = Get-Item -LiteralPath $Bundle
if ($source -isnot [IO.FileInfo]) { throw "Expected a bundle file at $Bundle." }

$menu = @('menu', $source.FullName)
if ($SaveDirectory) {
    $menu += $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($SaveDirectory)
}

$project = Join-Path $PSScriptRoot 'src/Boom.Player/Boom.Player.csproj'
dotnet run --project $project --configuration Release -- @menu
exit $LASTEXITCODE
