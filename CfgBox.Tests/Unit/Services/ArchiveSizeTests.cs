using static CfgBox.ArchiveFormat;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class ArchiveSizeTests
{
    const long MiB = 1024 * 1024;

    [Theory]
    [InlineData("Editor", "prefs.ini", -1)]
    [InlineData("Editor", "addon.vpk", 64 * MiB + 1)]
    [InlineData("Deadlock", "addon.vpk.bak", 64 * MiB + 1)]
    [InlineData("Deadlock", "addon.vpk", 2048 * MiB + 1)]
    public void RejectsInvalidIndividualSizes(string app, string key, long size)
    {
        Assert.Throws<InvalidDataException>(() => new SizeBudget().Add(app, key, size));
    }

    [Fact]
    public void ModsDoNotConsumeTheOrdinaryFileAllowance()
    {
        var budget = new SizeBudget();
        budget.Add("Deadlock", "mods/map.VPK", 2048 * MiB);
        for (int i = 0; i < 8; i++)
            budget.Add("Editor", $"file{i}", 64 * MiB);

        Assert.Throws<InvalidDataException>(() => budget.Add("Other", "extra", 1));
    }

    [Fact]
    public void ArchiveLimitIncludesBothOrdinaryFilesAndMods()
    {
        var budget = new SizeBudget();
        budget.Add("Editor", "file", 1);
        for (int i = 0; i < 3; i++)
            budget.Add("Deadlock", $"map{i}.vpk", 2048 * MiB);
        budget.Add("Deadlock", "last.vpk", 2048 * MiB - 1);

        Assert.Throws<InvalidDataException>(() => budget.Add("Deadlock", "extra.vpk", 1));
    }
}
