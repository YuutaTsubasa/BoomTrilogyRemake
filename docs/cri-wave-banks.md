# Rise of Lyric wave banks

After obtaining a local AFS2 bank, use `Boom.AssetLinks list-awb <bank.awb>` to see its numeric wave IDs, aligned offsets and stored sizes. Use `Boom.AssetLinks read-awb <bank.awb> <wave ID>` to copy one encoded track to standard output. Redirect binary output to a local file. These commands read the index and access only the selected extent.

The companion ACB cue sheet maps game names such as the title theme to wave IDs. The game's music importer uses that mapping before decoding a wave into PCM.

Use `Boom.AssetLinks list-acb <sheet.acb>` to resolve the names. The columns are cue name, declared duration in milliseconds, wave ID and storage location. A duration of -1 is retained when the sheet supplies it. One cue can reference several waves. Streamed waves live in the companion AWB bank, and embedded waves live in the cue sheet's own bank.
