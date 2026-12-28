using System.IO;
using System.Security.Cryptography;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class ArchiveCopyTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(16383)]
    [InlineData(16384)]
    [InlineData(16385)]
    [InlineData(49000)]
    public void CopiesDeclaredBytesAndReturnsTheirDigest(int length)
    {
        var payload = new byte[length];
        new Random(42).NextBytes(payload);
        using var source = new MemoryStream(payload);
        using var destination = new MemoryStream();

        var digest = ArchiveFormat.CopyAndHash(source, destination, length);

        Assert.Equal(payload, destination.ToArray());
        Assert.Equal(Convert.ToHexString(SHA256.HashData(payload)), digest);
    }

    [Fact]
    public void ExtraBytesNeverReachDestination()
    {
        using var source = new MemoryStream("data-extra"u8.ToArray());
        using var destination = new MemoryStream();

        Assert.Throws<InvalidDataException>(() => ArchiveFormat.CopyAndHash(source, destination, 4));
        Assert.Equal("data"u8.ToArray(), destination.ToArray());
    }

    [Fact]
    public void TruncatedInputFailsInsteadOfReturningDigest()
    {
        using var source = new MemoryStream("partial"u8.ToArray());

        Assert.Throws<EndOfStreamException>(() => ArchiveFormat.CopyAndHash(source, Stream.Null, 8));
    }
}
