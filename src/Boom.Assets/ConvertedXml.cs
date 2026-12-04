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
            var path = BundleItem.PathFor(link.Id, RecipeEnum<AssetFormat>.Name(link.Format));
            using var input = archive.GetEntry(path)!.Open();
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
