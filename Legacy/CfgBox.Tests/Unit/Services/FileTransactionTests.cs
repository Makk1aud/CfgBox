using Moq;
using System.Security.Cryptography;
using static CfgBox.FileTransaction;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class FileTransactionTests
{
    const string Target = @"C:\Demo\prefs.ini";
    const string Backups = @"C:\Backups";
    static readonly Config Settings = new("Editor", "prefs.ini", "Preferences", Target, 3);
    static readonly string Digest = Convert.ToHexString(SHA256.HashData("old"u8));
    readonly Mock<IArchiveFiles> disk = new(MockBehavior.Strict);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StagingRegistersUndoOnlyForAnExistingTarget(bool exists)
    {
        disk.Setup(x => x.CreateDirectory(@"C:\Demo"));
        disk.Setup(x => x.Exists(Target)).Returns(exists);
        disk.Setup(x => x.CreateNew(It.IsAny<string>())).Returns(new MemoryStream());
        List<Change> pending = [];

        using var output = StageFile(Settings, Digest, pending, disk.Object);

        var change = Assert.Single(pending);
        Assert.Equal(@"C:\Demo", Path.GetDirectoryName(change.Staged));
        Assert.Equal(exists ? change.Staged + ".old" : null, change.Original);
        Assert.Equal(Digest, change.ImportedHash);
        disk.Verify(x => x.CreateNew(change.Staged!), Times.Once);
    }

    [Fact]
    public void NewFilesDoNotCreateEmptyBackups()
    {
        disk.Setup(x => x.Move("stage", Target, false));

        var backup = ApplyWithBackup([new(Settings, "stage", null, Digest)], Backups, disk.Object);

        Assert.Null(backup);
        disk.Verify(x => x.Move("stage", Target, false), Times.Once);
        disk.VerifyNoOtherCalls();
    }

    [Fact]
    public void BackupIsVerifiedAndPublishedBeforeReplacement()
    {
        var order = new MockSequence();
        var buffer = new MemoryStream();
        disk.InSequence(order).Setup(x => x.CreateDirectory(Backups));
        disk.InSequence(order).Setup(x => x.CreateNew(It.IsAny<string>())).Returns(buffer);
        disk.InSequence(order).Setup(x => x.OpenRead(Target)).Returns(new MemoryStream("old"u8.ToArray()));
        disk.InSequence(order).Setup(x => x.FlushToDisk(buffer));
        disk.InSequence(order).Setup(x => x.OpenRead(It.IsAny<string>())).Returns(() => new MemoryStream(buffer.ToArray()));
        disk.InSequence(order).Setup(x => x.Move(It.IsAny<string>(), It.IsAny<string>(), false));
        disk.InSequence(order).Setup(x => x.OpenRead(Target)).Returns(new MemoryStream("old"u8.ToArray()));
        disk.InSequence(order).Setup(x => x.Replace("stage", Target, "undo"));
        disk.InSequence(order).Setup(x => x.Delete("undo"));

        var backup = ApplyWithBackup([new(Settings, "stage", "undo", Digest)], Backups, disk.Object);

        Assert.Equal(Backups, Path.GetDirectoryName(backup));
        disk.Verify(x => x.Move(It.IsAny<string>(), backup!, false), Times.Once);
        disk.Verify(x => x.Delete("undo"), Times.Once);
    }

    [Fact]
    public void BackupReadFailureRemovesTemporaryArchiveAndLeavesOriginalAlone()
    {
        disk.Setup(x => x.CreateDirectory(Backups));
        disk.Setup(x => x.CreateNew(It.IsAny<string>())).Returns(new MemoryStream());
        disk.Setup(x => x.OpenRead(Target)).Throws(new UnauthorizedAccessException());
        disk.Setup(x => x.Delete(It.IsAny<string>()));

        Assert.Throws<UnauthorizedAccessException>(() =>
            ApplyWithBackup([new(Settings, "stage", "undo", Digest)], Backups, disk.Object));

        disk.Verify(x => x.Delete(It.Is<string>(path => Path.GetDirectoryName(path) == Backups)), Times.Once);
        disk.Verify(x => x.Replace("stage", Target, "undo"), Times.Never);
    }

    [Fact]
    public void ChangedOriginalStopsReplacement()
    {
        disk.Setup(x => x.OpenRead(Target)).Returns(new MemoryStream("edit"u8.ToArray()));

        var error = Assert.Throws<IOException>(() =>
            Apply([new(Settings, "stage", "undo", Digest)], new() { [Target] = Digest }, "backup", disk.Object));

        Assert.Contains(Target, error.Message);
        disk.Verify(x => x.Replace("stage", Target, "undo"), Times.Never);
    }

    [Fact]
    public void LaterFailureUndoesCompletedChangesInReverseOrder()
    {
        var created = Settings with { Path = "new" };
        var locked = Settings with { Path = "locked" };
        var order = new MockSequence();
        disk.InSequence(order).Setup(x => x.OpenRead(Target)).Returns(new MemoryStream("old"u8.ToArray()));
        disk.InSequence(order).Setup(x => x.Move(Target, "undo", false));
        disk.InSequence(order).Setup(x => x.Move("a", "new", false));
        disk.InSequence(order).Setup(x => x.Move("b", "locked", false)).Throws(new UnauthorizedAccessException());
        disk.InSequence(order).Setup(x => x.PlainPath("new")).Returns(true);
        disk.InSequence(order).Setup(x => x.Exists("new")).Returns(true);
        disk.InSequence(order).Setup(x => x.OpenRead("new")).Returns(new MemoryStream("old"u8.ToArray()));
        disk.InSequence(order).Setup(x => x.Delete("new"));
        disk.InSequence(order).Setup(x => x.PlainPath(Target)).Returns(true);
        disk.InSequence(order).Setup(x => x.Move("undo", Target, false));

        List<Change> changes = [new(Settings, null, "undo"), new(created, "a", null, Digest), new(locked, "b", null)];
        Assert.Throws<UnauthorizedAccessException>(() =>
            Apply(changes, new() { [Target] = Digest }, "backup", disk.Object));

        disk.Verify(x => x.Move("undo", Target, false), Times.Once);
    }

    [Fact]
    public void UnsafeRollbackReportsBackupAndOriginalError()
    {
        var failure = new IOException("locked");
        disk.Setup(x => x.Move("a", Target, false));
        disk.Setup(x => x.Move("b", "other", false)).Throws(failure);
        disk.Setup(x => x.PlainPath(Target)).Returns(false);

        List<Change> changes = [new(Settings, "a", null, Digest), new(Settings with { Path = "other" }, "b", null)];
        var error = Assert.Throws<IOException>(() => Apply(changes, [], "backup.zip", disk.Object));

        Assert.Same(failure, error.InnerException);
        Assert.Contains("backup.zip", error.Message);
        Assert.Contains(Target, error.Message);
        disk.Verify(x => x.Delete(Target), Times.Never);
    }
}
