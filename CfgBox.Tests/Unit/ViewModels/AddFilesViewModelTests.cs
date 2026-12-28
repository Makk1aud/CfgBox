namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class AddFilesViewModelTests
{
    [Fact]
    public void PersonalFilesAreFirstAndApplicationsAreSorted()
    {
        var picker = new AddFilesViewModel(["Beta", "Alpha"]);

        Assert.Collection(picker.Matches,
            personal => Assert.True(personal.IsPersonal),
            first => Assert.Equal("Alpha", first.Name),
            second => Assert.Equal("Beta", second.Name));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChoicePassesExactApplicationAndAttachmentType(bool folder)
    {
        var picker = new AddFilesViewModel(["Beta", "Alpha"]);
        var requests = new List<AddRequest>();
        picker.Chosen += (app, isFolder) => requests.Add(new(app, isFolder));
        var selected = picker.Matches.Single(choice => choice.Name == "Beta");

        var command = folder ? selected.Folder : selected.Files;
        await command.ExecuteAsync(null);

        Assert.Equal(new AddRequest("Beta", folder), Assert.Single(requests));
    }

    [Fact]
    public async Task ClearSearchRestoresAllChoicesWithoutChoosingOne()
    {
        var picker = new AddFilesViewModel(["Beta!", "Alpha"]);
        var choices = picker.Matches.ToArray();
        picker.Chosen += (_, _) => Assert.Fail("Clearing search must not add files");
        picker.Search = "  !  ";
        Assert.Equal("Beta!", Assert.Single(picker.Matches).Name);

        await picker.ClearSearch.ExecuteAsync(null);

        Assert.Empty(picker.Search);
        Assert.Equal(choices, picker.Matches);
    }
}
