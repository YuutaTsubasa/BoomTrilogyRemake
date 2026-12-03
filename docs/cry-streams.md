# Wii U CryEngine stream archives

After copying a game file with `read-wux`, run `Boom.AssetLinks list-cry <local .stream file>`. Each tab-separated row contains the signed variant, stored byte count, expanded byte count and internal asset name, in archive order. This lists the archive without decompressing its payloads.

`CryArchive.Read` keeps slices of the supplied archive in memory. `DefaultAssets` selects the first negative variant for each case-insensitive name and falls back to the first entry in archive order. Treat internal names as asset identifiers. Some of the game's localization names start with two dots and a slash.

Use `Boom.AssetLinks read-cry <local .stream file> <asset name>` to write the default variant's expanded bytes to standard output. Redirect that output to a local file of your choice. The asset name is looked up inside the archive and is never used as a destination path.
