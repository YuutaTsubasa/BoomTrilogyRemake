[CmdletBinding()]
param(
    [string] $Bundle,
    [string] $SaveDirectory,
    [string] $ImportedAssets,
    [string] $AssetRecipes
)

$ErrorActionPreference = 'Stop'
if ($Bundle -and ($ImportedAssets -or $AssetRecipes)) {
    throw 'Choose an existing bundle or specify asset inputs to build the local bundle.'
}

if (-not $Bundle) {
    $Bundle = Join-Path $PSScriptRoot 'boom.local.boomassets'
    $defaultImported = Join-Path $PSScriptRoot 'private/imported'
    if (-not $ImportedAssets -and (Test-Path -LiteralPath $defaultImported -PathType Container)) {
        $ImportedAssets = $defaultImported
    }
}

if ($AssetRecipes -and -not $ImportedAssets) {
    throw 'An asset recipe directory requires imported assets.'
}

if ($ImportedAssets) {
    if (-not $AssetRecipes) { $AssetRecipes = Join-Path $PSScriptRoot 'assets/links' }
    $recipes = Get-Item -LiteralPath $AssetRecipes
    $imported = Get-Item -LiteralPath $ImportedAssets
    if ($recipes -isnot [IO.DirectoryInfo] -or $imported -isnot [IO.DirectoryInfo]) {
        throw 'Asset recipes and imported assets must be directories.'
    }

    $packer = Join-Path $PSScriptRoot 'src/Boom.AssetLinks/Boom.AssetLinks.csproj'
    $manifest = Join-Path $PSScriptRoot 'assets/share.json'
    dotnet run --project $packer --configuration Release -- pack-local $recipes.FullName $imported.FullName $Bundle $manifest
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$source = Get-Item -LiteralPath $Bundle
if ($source -isnot [IO.FileInfo]) { throw "Expected a bundle file at $Bundle." }

$menu = @('menu', $source.FullName)
if ($SaveDirectory) {
    $menu += $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($SaveDirectory)
}

$project = Join-Path $PSScriptRoot 'src/Boom.Player/Boom.Player.csproj'
dotnet run --project $project --configuration Release -- @menu
exit $LASTEXITCODE
