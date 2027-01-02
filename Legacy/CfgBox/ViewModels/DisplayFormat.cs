namespace CfgBox;

public static class DisplayFormat
{
    public static string Plural(int n, string one, string few, string many) => (n % 100) is 11 or 12 or 13 or 14
        ? many : (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };

    public static string Size(long bytes) => bytes switch
    {
        >= 1073741824 => $"{bytes / 1073741824d:0.##} ГБ",
        >= 1048576 => $"{bytes / 1048576d:0.#} МБ",
        >= 1024 => $"{bytes / 1024d:0.#} КБ",
        _ => $"{bytes} Б"
    };
}
