using System.IO.Compression;
using System.Xml;

namespace Boom.Remake.Assets;

internal static class ConvertedXml
{
    public static void Validate(ZipArchive archive, IEnumerable<AssetLink> recipes)
    {
        const int FIRST = 0, NEXT = 1;
        recipes.Where(link => link.Format == AssetFormat.Xml).ToList().ForEach(link =>
        {
            using var input = archive.GetEntry(BundleItem.PathFor(link.Id, link.Format))!.Open();
            try
            {
                using var reader = XmlReader.Create(input);
                Enumerable.InfiniteSequence(FIRST, NEXT).First(_ => !reader.Read());
            }
            catch (XmlException error)
            {
                throw new InvalidDataException($"Invalid XML {link.Id}: {error.Message}", error);
            }
        });
    }
}
