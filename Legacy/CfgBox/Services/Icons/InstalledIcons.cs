using System.Windows.Media.Imaging;

namespace CfgBox;

public static class InstalledIcons
{
    private static readonly Lazy<IconRules?> Rules = new(() =>
        IconResolver<BitmapSource>.Try(() => SettingsLoader.Read<IconRules>("icons.json")));
    private static readonly IconResolver<BitmapSource> Resolver = new(new WindowsIconPlatform());

    public static bool Supports(string name) => Rules.Value?.Apps?.ContainsKey(name) == true;
    public static BitmapSource? Load(string app) => Resolver.Load(Rules.Value, app);
}
