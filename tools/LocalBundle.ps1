function Resolve-LocalBundle {
    param(
        [string] $Bundle,
        [string] $ImportedAssets,
        [string] $AssetRecipes,
        [string] $Snapshot
    )

    if ($Bundle -and ($ImportedAssets -or $AssetRecipes)) {
        throw 'Choose an existing bundle or specify asset inputs to build the local bundle.'
    }

    $root = Split-Path $PSScriptRoot
    if (-not $Bundle) {
        $Bundle = Join-Path $root 'boom.local.boomassets'
        $defaultImported = Join-Path $root 'private/imported'
        if (-not $ImportedAssets -and (Test-Path -LiteralPath $defaultImported -PathType Container)) {
            $ImportedAssets = $defaultImported
        }
    }

    if ($AssetRecipes -and -not $ImportedAssets) {
        throw 'An asset recipe directory requires imported assets.'
    }

    # Windows PowerShell 5.1 can escape brackets in the current directory twice on relative paths.
    $paths = $ExecutionContext.SessionState.Path
    if ($ImportedAssets) {
        if (-not $AssetRecipes) { $AssetRecipes = Join-Path $root 'assets/links' }
        $recipes = Get-Item -LiteralPath $paths.GetUnresolvedProviderPathFromPSPath($AssetRecipes)
        $imported = Get-Item -LiteralPath $paths.GetUnresolvedProviderPathFromPSPath($ImportedAssets)
        if ($recipes -isnot [IO.DirectoryInfo] -or $imported -isnot [IO.DirectoryInfo]) {
            throw 'Asset recipes and imported assets must be directories.'
        }

        # Each publish owns its snapshot, even if play.ps1 rebuilds the local bundle concurrently.
        if ($Snapshot) { $Bundle = $Snapshot }
        $packer = Join-Path $root 'src/Boom.AssetLinks/Boom.AssetLinks.csproj'
        $manifest = Join-Path $root 'assets/share.json'
        dotnet run --project $packer --configuration Release -- pack-local $recipes.FullName $imported.FullName $Bundle $manifest | Out-Host
        if ($LASTEXITCODE -ne 0) { return $null }
    }

    $source = Get-Item -LiteralPath $paths.GetUnresolvedProviderPathFromPSPath($Bundle)
    if ($source -isnot [IO.FileInfo]) { throw "Expected a bundle file at $Bundle." }
    if ($Snapshot -and -not $ImportedAssets) {
        [IO.File]::Copy($source.FullName, $Snapshot)
        return Get-Item -LiteralPath $Snapshot
    }
    return $source
}
