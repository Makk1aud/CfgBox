
namespace CfgBox;

// Each editing session owns the original text and the fields found in that exact snapshot.
internal sealed class ConfigDocument(Config file, string original, IReadOnlyList<ConfigField> fields,
    IConfigFormat format, IConfigStorage storage)
{
    internal Config File => file;
    internal IReadOnlyList<ConfigField> Settings => fields;
    internal bool IsReadOnly => storage.IsReadOnly(file.Path);

    internal string Save(string backupDir, bool allowReadOnly = false)
    {
        var edited = format.Apply(original, fields);
        if (edited == original) throw new InvalidOperationException("Нет изменений для сохранения.");
        return storage.Save(file, original, edited, backupDir, allowReadOnly);
    }
}
