namespace CfgBox;

internal interface IBackupStore
{
    List<BackupInfo> List();
    void Delete(BackupInfo backup);
}

internal sealed class BackupStore(Func<Catalog> catalog, Func<string> directory) : IBackupStore
{
    public List<BackupInfo> List() => BackupHistory.List(directory(), catalog());
    public void Delete(BackupInfo backup) => BackupHistory.Delete(directory(), backup);
}
