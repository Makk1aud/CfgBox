using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Archives;

[Trait("Category", "Integration")]
public sealed class ApexVideoTests
{
    const string Key = "Saved Games/Respawn/Apex/local/videoconfig.txt";
    const string Video = """
        "VideoConfig"
        {
            "setting.cl_particle_fallback_base" "0"
            "setting.r_lod_switch_scale" "1.0"
            "setting.mat_vsync_mod" "2"
            "setting.fullscreen" "0"
            "setting.fadeDistScale" "1.000"
            "setting.stream_memory" "600000"
            "setting.cpu_level" "8"
            "setting.dynamic_streaming_budget" "3"
            "setting.defaultres" "1920"
            "setting.gamma" "0.91"
            "setting.sound_volume" "0.8"
            "setting.configversion" "7"
        }
        """;

    [Fact]
    public async Task OptimizePreviewsOnlyRecommendedGameFieldsBeforeSave()
    {
        using var temp = new TestFolder();
        temp.Write("dst", Key, Video);
        var file = Assert.Single(temp.Pc("dst").Scan());
        var vm = new ConfigEditorViewModel(file.App, [file], () => false, (_, _) => false);
        await vm.SelectFile.ExecuteAsync(file);
        Assert.True(vm.CanOptimize, vm.Message);
        Assert.Equal(8, vm.Rows.Length);
        await vm.Optimize.ExecuteAsync(null);
        Assert.Equal(Video, temp.Read(Key));
        Assert.False(vm.CanClose());
        var changes = vm.Rows.Where(r => r.Changed).ToDictionary(r => r.Key, r => r.Value);
        Assert.Equal(4, changes.Count);
        Assert.Equal("3", changes["setting.cl_particle_fallback_base"]);
        Assert.Equal("0.6", changes["setting.r_lod_switch_scale"]);
        Assert.Equal("0", changes["setting.mat_vsync_mod"]);
        Assert.Equal("1", changes["setting.fullscreen"]);
    }

    [Fact]
    public void SaveProtectsExcludedFieldsAndPreservesOriginalBackup()
    {
        using var temp = new TestFolder();
        temp.Write("dst", Key, Video);
        var catalog = temp.Pc("dst");
        var editor = ConfigEditorService.Default.Load(Assert.Single(catalog.Scan()));
        foreach (var setting in editor.Settings)
            new SettingRow(setting, () => { }).Optimize();
        var backup = editor.Save(temp.Backups);
        var result = temp.Read(Key);
        Assert.Contains("\"setting.r_lod_switch_scale\" \"0.6\"", result);
        Assert.Contains("\"setting.stream_memory\" \"600000\"", result);
        Assert.Contains("\"setting.cpu_level\" \"8\"", result);
        Assert.Contains("\"setting.fadeDistScale\" \"1.000\"", result);
        Archive.Import(backup, Archive.Read(backup, catalog), catalog, temp.Backups);
        Assert.Equal(Video, temp.Read(Key));
    }

    [Fact]
    public void NonListedValueIsRejectedBeforeWriting()
    {
        using var temp = new TestFolder();
        temp.Write("dst", Key, Video);
        var editor = ConfigEditorService.Default.Load(Assert.Single(temp.Pc("dst").Scan()));
        editor.Settings.Single(f => f.Key == "setting.cl_particle_fallback_base").Value = "2";
        Assert.Throws<InvalidDataException>(() => editor.Save(temp.Backups));
        Assert.Equal(Video, temp.Read(Key));
    }

    [Theory]
    [InlineData("Apex Legends", "local/settings.cfg")]
    [InlineData("Counter-Strike 2", "cs2_video.txt")]
    public async Task OtherFilesAreNeverOptimized(string app, string key)
    {
        using var temp = new TestFolder();
        temp.Write("dst", key, Video);
        var file = new Config(app, key, key, temp.At("dst", key), Video.Length);
        var model = new ConfigEditorViewModel(app, [file], () => false, (_, _) => false);
        await model.SelectFile.ExecuteAsync(file);
        Assert.False(model.CanOptimize);
        Assert.False(model.Optimize.CanExecute(null));
        Assert.False(model.Dirty);
    }
}
