# Wii U CryEngine stream archives

Each entry starts with four big-endian 32-bit words. The stored length (zero for an uncompressed entry) and expanded length occupy the first two. The word at offset 8 may be a name hash. The low 16 bits at offset 12 encode the signed variant. The meaning of the high 16 bits is unconfirmed. The importer uses the full internal name for lookup.

The offline listing tool holds one whole archive in memory. The largest observed archive on the tested disc is about 207 MB. A runtime loader that only needs one object can index offsets on a seekable stream to avoid holding the whole level archive.

After copying a game file with `read-wux`, run `Boom.AssetLinks list-cry <local .stream file>`. Each tab-separated row contains the signed variant, stored byte count, expanded byte count and internal asset name, in archive order. This lists the archive without decompressing its payloads.

`CryArchive.Read` keeps slices of the supplied archive in memory. `DefaultAssets` selects the first negative variant for each case-insensitive name and falls back to the first entry in archive order. Treat internal names as asset identifiers. Some of the game's localization names start with two dots and a slash.

Use `Boom.AssetLinks read-cry <local .stream file> <asset name>` to write the default variant's expanded bytes to standard output. Redirect that output to a local file of your choice. The asset name is looked up inside the archive and is never used as a destination path.

To import the Rise of Lyric logo and save-slot atlases, run the following command once per texture recipe. It reads the archive and its default DDS variant directly from your local image. SDL3 converts the top-level BGRA pixels to RGBA and encodes the PNG, preserving the alpha channel. The output filename is the asset ID followed by `.png`.

```shell
Boom.AssetLinks import-wux IMAGE DISC_KEY_FILE COMMON_KEY_FILE assets/links/rol.title.logo-atlas.asset.json imported
Boom.AssetLinks import-wux IMAGE DISC_KEY_FILE COMMON_KEY_FILE assets/links/rol.title.save-slot-atlas.asset.json imported
```
