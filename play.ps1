[CmdletBinding()]
param(
    [string] $Bundle,
    [string] $SaveDirectory,
    [string] $ImportedAssets,
    [string] $AssetRecipes
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools/LocalBundle.ps1')
$source = Resolve-LocalBundle -Bundle $Bundle -ImportedAssets $ImportedAssets -AssetRecipes $AssetRecipes
if (-not $source) { exit $LASTEXITCODE }

$menu = @('menu', $source.FullName)
if ($SaveDirectory) {
    $menu += $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($SaveDirectory)
}

$project = Join-Path $PSScriptRoot 'src/Boom.Player/Boom.Player.csproj'
dotnet run --project $project --configuration Release -- @menu
exit $LASTEXITCODE
