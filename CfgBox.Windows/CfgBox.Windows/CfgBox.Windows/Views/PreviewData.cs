namespace CfgBox.Windows.Views;

// Только образцы для просмотра разметки. Не читают данные приложения и файлы пользователя.
internal static class PreviewData
{
    public static object[] Applications(
        bool incoming) =>
    [
        Card("Counter-Strike 2", "CS", "#996122", "12 КБ", incoming, "Настройки видео", "Назначение клавиш", "Команды при запуске"),
        Card("Visual Studio Code", "VS", "#176598", "8 КБ", incoming, "Настройки редактора", "Сочетания клавиш"),
        Card("Windows Terminal", "›_", "#394455", "4 КБ", incoming, "Профили терминала")
    ];

    private static object Card(
        string name,
        string initials,
        string color,
        string size,
        bool incoming,
        params string[] labels) => new
    {
        Name = name, Initials = initials, Color = color, Size = size,
        CountText = $"0 из {labels.Length}", Activity = "", Result = "", Hint = "",
        Highlight = false, Enabled = true, All = false, HasDetected = false, DeleteLabel = "",
        Rows = labels.Select(label => new
        {
            Label = label, Size = "4 КБ", Selected = false, Available = true, Imported = false,
            Incoming = incoming, State = "Без изменений", Last = false, Highlight = false,
            Hint = label, LocationHint = "Показать в папке", File = new { IsCustom = false },
            Destination = "", ShowChooser = false, ChooseLabel = ""
        }).ToArray()
    };

    public static object[] Destinations { get; } =
    [
        new { Name = "Мои файлы", IsPersonal = true },
        new { Name = "Counter-Strike 2", IsPersonal = false },
        new { Name = "Visual Studio Code", IsPersonal = false },
        new { Name = "Windows Terminal", IsPersonal = false }
    ];

    public static object[] Games { get; } =
    [
        new { Name = "Counter-Strike 2", Initials = "CS", Color = "#996122", Found = true, Status = "Настроить", Activity = "" }
    ];

    public static object Library { get; } = new
    {
        Warning = "",
        Apps = new[]
        {
            new
            {
                Name = "Counter-Strike 2", Initials = "CS", Color = "#996122",
                Cards = new[]
                {
                    new
                    {
                        Source = "Локальный конфиг", TargetLabel = "cs2_video.txt", Action = "Просмотреть", Available = true,
                        Preset = new { Name = "Ручная настройка", Description = "Параметры графики и визуальных эффектов." }
                    }
                }
            }
        }
    };

    public static object[] Backups { get; } =
    [
        new
        {
            Heading = "Counter-Strike 2", Metadata = "Пример резервной копии · 12 КБ", Path = "Пример.zip",
            ToggleHint = "Показать или скрыть содержимое", ToggleName = "Состав копии", SummaryName = "Counter-Strike 2",
            HasError = false, Error = "", MultipleApps = false,
            Groups = new[]
            {
                new { Name = "Counter-Strike 2", Files = new[] { new { Label = "Настройки видео", Key = "cs2_video.txt", Size = "12 КБ" } } }
            }
        }
    ];

    public static object Editor { get; } = new
    {
        App = "Counter-Strike 2", CanOptimize = true, Message = "", Error = false,
        Current = new { Label = "Настройки видео", Path = "cs2_video.txt" },
        Rows = new[]
        {
            new
            {
                Label = "Обломки при взрывах", Key = "setting.cl_gib_allow", IsSwitch = true,
                Enabled = true, SwitchState = "Вкл.", Value = "1", HasOptions = false,
                Options = Array.Empty<string>(), SelectedOption = "", Hint = "0 — выкл., 1 — вкл.", Changed = false, OriginalDisplay = "1"
            },
            new
            {
                Label = "Упрощение эффектов при нагрузке", Key = "setting.cl_particle_fallback_base", IsSwitch = false,
                Enabled = false, SwitchState = "", Value = "2", HasOptions = false,
                Options = Array.Empty<string>(), SelectedOption = "", Hint = "От 0 до 3", Changed = false, OriginalDisplay = "2"
            }
        }
    };
}
