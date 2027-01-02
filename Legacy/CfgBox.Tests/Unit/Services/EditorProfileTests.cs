using Moq;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class EditorProfileTests
{
    static readonly Config Sample = new("Demo", "profile/slot2.cfg", "Demo", "demo.cfg", 0);
    readonly Mock<IConfigStorage> storage = new(MockBehavior.Strict);
    readonly Dictionary<string, Dictionary<string, FieldRule>> rules = new()
    {
        ["base.json"] = new() { ["detail"] = new("Detail", 0, 10, true) },
        ["extra.json"] = new() { ["DETAIL"] = new("Custom", 0, 2, true, Recommended: 1) }
    };

    ConfigEditorService Create(params string[] sources)
    {
        var definitions = new Dictionary<string, EditorDefinition[]>
        {
            ["Demo"] = [new(["slot{number}.cfg"], "numeric", sources)],
            ["Other"] = [new(["slot{number}.cfg"], "numeric", ["base.json"])]
        };
        var formats = new Dictionary<string, IConfigFormat> { ["numeric"] = new NumericAssignmentFormat() };
        return new(new(() => new EditorProfiles(definitions, formats, key => rules[key])), storage.Object);
    }

    [Fact]
    public void CustomProfileUsesExistingViewModelAndOverridesOnlyItsOwnFields()
    {
        var service = Create("base.json", "extra.json");
        var vm = new ConfigEditorViewModel("Demo", [Sample, Sample with { Key = "skip.cfg" }],
            () => true, (_, _) => false, service);
        Assert.Equal(Sample, Assert.Single(vm.Files));
        storage.Setup(s => s.Read(Sample.Path)).Returns("detail 2");
        var custom = Assert.Single(service.Load(Sample).Settings);
        Assert.Equal("Custom", custom.Label);
        Assert.Equal("1", custom.Recommended);
        var other = Assert.Single(service.Load(Sample with { App = "Other" }).Settings);
        Assert.Equal("Detail", other.Label);
        Assert.Null(other.Recommended);
    }

    [Fact]
    public void IndependentSessionsWriteOnlyChangedValuesThroughStorage()
    {
        var service = Create("base.json");
        const string text = "unknown 8\nDetail 2 // keep\n";
        storage.Setup(s => s.Read(Sample.Path)).Returns(text);
        storage.Setup(s => s.Save(Sample, text, "unknown 8\nDetail 5 // keep\n", "backups", false))
            .Returns("backup.zip");
        var first = service.Load(Sample);
        var second = service.Load(Sample);
        Assert.Single(first.Settings).Value = "5";
        Assert.Equal("backup.zip", first.Save("backups"));
        Assert.Equal("2", Assert.Single(second.Settings).Value);
        Assert.Throws<InvalidOperationException>(() => second.Save("backups"));
        storage.VerifyAll();
    }

    [Fact]
    public void InvalidRecommendationCannotBreakAnotherProfile()
    {
        var service = Create("extra.json");
        rules["extra.json"]["DETAIL"] = new("Detail", 0, 2, true, Recommended: 4);
        storage.Setup(s => s.Read(Sample.Path)).Returns("detail 2");
        Assert.Throws<InvalidDataException>(() => service.Load(Sample));
        Assert.Single(service.Load(Sample with { App = "Other" }).Settings);
    }

    [Fact]
    public void UnsupportedAndManuallyAttachedFilesNeverReachStorage()
    {
        var service = Create("base.json");
        Assert.False(service.Supports(Sample with { Key = "@file/Demo/Documents/slot2.cfg" }));
        Assert.Throws<InvalidDataException>(() => service.Load(Sample with { Key = "slotA.cfg" }));
        storage.VerifyNoOtherCalls();
    }
}
