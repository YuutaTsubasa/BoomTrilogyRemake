using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class WudGameChecks
{
    private const int START = 0, SI_SECTOR = 4, GM_SECTOR = 7, TOTAL = 10, SECTOR = 0x8000, BLOCK = 16;
    private const int TABLE = 0x18000, COUNT = 0x1c, ENTRY = 0x800, ENTRY_BYTES = 0x80, SECTOR_FIELD = 0x20;
    private const int WRAPPED = 0x1bf, ID = 0x1dc, SECTION_INDEX = 1, PARTITIONS = 2, ONE_SECTOR = 1;
    private const uint MAGIC = 0xcca6e67b;
    private const string SYSTEM = "SI", GAME = "GM000500000102030400000000000000", PATH = "/item";
    private const string DISC_KEY = "01010101010101010101010101010101", COMMON_KEY = "02020202020202020202020202020202";
    private const string TITLE_KEY = "03030303030303030303030303030303", TITLE_ID = "0005000001020304", OTHER_ID = "0005000001020305";
    private static readonly byte[] TICKET_NAME = "title.tik\0"u8.ToArray();
    private static readonly byte[] CONTENT = "synthetic-game-data"u8.ToArray();

    [TestMethod]
    public void SelectsTheGameTicketAndReadsTheMainPartitionWithItsWrappedKey()
    {
        using var image = _Image(TITLE_ID);
        using var reader = WudGame.Open(image, Convert.FromHexString(DISC_KEY), Convert.FromHexString(COMMON_KEY));
        using var output = new MemoryStream();
        reader.CopyTo(PATH, output);
        CollectionAssert.AreEqual(CONTENT, output.ToArray());
    }

    [TestMethod]
    [DataRow(OTHER_ID, COMMON_KEY)]
    [DataRow(TITLE_ID, DISC_KEY)]
    public void MismatchedTitleOrCommonKeyDoesNotOpenTheGame(string id, string key)
    {
        using var image = _Image(id);
        Assert.ThrowsExactly<InvalidDataException>(() => WudGame.Open(image, Convert.FromHexString(DISC_KEY), Convert.FromHexString(key)).Dispose());
    }

    private static MemoryStream _Image(string title)
    {
        var bytes = new byte[TOTAL * SECTOR];
        var table = new byte[SECTOR];
        var discKey = Convert.FromHexString(DISC_KEY);
        BinaryPrimitives.WriteUInt32BigEndian(table, MAGIC);
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(COUNT), PARTITIONS);
        Entry(ENTRY, SYSTEM, SI_SECTOR);
        Entry(ENTRY + ENTRY_BYTES, GAME, GM_SECTOR);
        Encrypt(table, discKey, new byte[BLOCK]).CopyTo(bytes, TABLE);
        var id = Convert.FromHexString(title);
        var ticket = new byte[ID + id.Length];
        var iv = new byte[BLOCK];
        id.CopyTo(iv, START);
        id.CopyTo(ticket, ID);
        var titleKey = Convert.FromHexString(TITLE_KEY);
        Encrypt(titleKey, Convert.FromHexString(COMMON_KEY), iv).CopyTo(ticket, WRAPPED);
        var sectionIv = new byte[BLOCK];
        BinaryPrimitives.WriteUInt16BigEndian(sectionIv, SECTION_INDEX);
        using var system = WudFileReaderChecks.Image(Encrypt(ticket, discKey, sectionIv), START, ticket.Length, ONE_SECTOR, key: discKey, name: TICKET_NAME);
        using var game = WudFileReaderChecks.Image(Encrypt(CONTENT, titleKey, sectionIv), START, CONTENT.Length, ONE_SECTOR, key: titleKey, name: null);
        system.ToArray().CopyTo(bytes, SI_SECTOR * SECTOR);
        game.ToArray().CopyTo(bytes, GM_SECTOR * SECTOR);
        return new(bytes, writable: false);

        void Entry(int at, string name, int sector)
        {
            Encoding.ASCII.GetBytes(name, table.AsSpan(at));
            BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(at + SECTOR_FIELD), sector);
        }

        static byte[] Encrypt(byte[] input, byte[] key, byte[] iv)
        {
            using var aes = Aes.Create();
            aes.SetKey(key);
            return aes.EncryptCbc(input, iv, PaddingMode.Zeros);
        }
    }
}
