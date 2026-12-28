using CfgBox.Tests.Applications;
using CfgBox.Tests.Archives;
using CfgBox.Tests.Backups;
using CfgBox.Tests.Infrastructure;

var cases = new (string Name, Action<TestFolder> Run)[]
{
    ("DiscoveryIntegrityTests / Batch", DiscoveryIntegrityTests.Batch),
    ("DiscoveryIntegrityTests / InvalidWatch", DiscoveryIntegrityTests.InvalidWatch),
    ("DiscoveryIntegrityTests / ConflictingRules", DiscoveryIntegrityTests.ConflictingRules),
    ("ArchiveRecoveryTests / ExpiredApproval", ArchiveRecoveryTests.ExpiredApproval),
    ("ArchiveRecoveryTests / MixedRollback", ArchiveRecoveryTests.MixedRollback),
    ("ArchiveRecoveryTests / PreserveLaterEdit", ArchiveRecoveryTests.PreserveLaterEdit),
    ("ArchiveRecoveryTests / RestoreBackup", ArchiveRecoveryTests.RestoreBackup),
    ("Stream large Deadlock VPKs and keep normal limits", ModTests.LargeMod),
    ("Restore nested Deadlock mods to a second library", CatalogExpansionTests.Mods),
    ("Transfer local game settings and versioned IDE profiles", CatalogExpansionTests.Profiles),
    ("Scan and import PUBG INI files selectively", PubgTests.Scan),
    ("DiscoveryTests / CorruptIndex", DiscoveryTests.CorruptIndex),
    ("ImportPlanTests / Snapshot", ImportPlanTests.Snapshot),
    ("ImportPlanTests / Approval", ImportPlanTests.Approval),
    ("ImportPlanTests / InvalidSelection", ImportPlanTests.InvalidSelection),
    ("ImportPlanTests / ChangedDestination", ImportPlanTests.ChangedDestination),
    ("FileListTests / Selection", FileListTests.Selection),
    ("FileListTests / Search", FileListTests.Search),
    ("FileListTests / Expansion", FileListTests.Expansion),
    ("FileListTests / LargeList", FileListTests.LargeList),
    ("Find apps by aliases and partial names", CatalogReviewTests.Search),
    ("Transfer alternate game and app settings without private storage", CatalogReviewTests.Transfer),
    ("Scan allowed configs only", ScanningTests.Scan),
    ("Discover folder additions and persist exclusions", CustomFolderTests.RefreshAndForget),
    ("Move a custom folder group without flattening its tree", CustomFolderTests.Relocate),
    ("Preserve a standalone file association on import", CustomFolderTests.AttachedFile),
    ("Keep built-in precedence and exclude custom files from deletion", CustomFolderTests.BuiltInAndDeletion),
    ("Forget a custom entry without deleting its file", CustomFileTests.Forget),
    ("Map custom files to missing destination folders", CustomFileTests.Transfer),
    ("Require custom approval and restore original settings", CustomFileTests.ApprovalAndRestore),
    ("Choose and approve a destination for an external file", CustomFileTests.ManualFolder),
    ("Locate an extra game config in another Steam library", CustomFileTests.SteamLibrary),
    ("Reject a changed destination after custom approval", CustomFileTests.ForgedDestination),
    ("Use custom JSON locations for scan and restore", ConfigurationTests.MoveRoot),
    ("Reject invalid and duplicate configuration rules", ConfigurationTests.RejectInvalidRules),
    ("Reject case-insensitive collisions with companion files", ConfigurationTests.RejectCompanionCollision),
    ("Resolve existing archive keys with local definitions", ConfigurationTests.ExistingKeys),
    ("Find configured files in secondary Steam libraries", ConfigurationTests.Library),
    ("Accumulate import labels without counting a file twice", StatusTests.ImportLabels),
    ("Show activity labels only for running apps", StatusTests.ActivityLabels),
    ("Allow OBS writes after a warning", ObsTests.RunningObs),
    ("Warn only for selected running apps", StatusTests.RunningWarnings),
    ("Allow mixed import after a warning", StatusTests.RunningMixed),
    ("Delete and restore one OBS scene with its hidden backup", ObsTests.ObsScene),
    ("Include only paired OBS backups when deleting all settings", ObsTests.ObsAll),
    ("Roll back OBS scene deletion when its backup is locked", ObsTests.ObsLocked),
    ("List multiple apps despite a damaged backup", HistoryTests.ListBackups),
    ("Remove only the selected backup", HistoryTests.DeleteBackup),
    ("Refuse deletion outside the backup directory", HistoryTests.OutsideBackup),
    ("Refuse deletion after a backup changes size", HistoryTests.ChangedBackup),
    ("Delete one app and restore its settings", DeletionTests.DeleteApp),
    ("Delete and restore just one config", DeletionTests.DeleteOne),
    ("Refuse single deletion without a backup", DeletionTests.DeleteOneNoBackup),
    ("Refuse a substituted path for single deletion", DeletionTests.DeleteOneWrongPath),
    ("Refuse deletion without backup or full confirmation", DeletionTests.DeleteFailure),
    ("Roll back deletion when second file is locked", DeletionTests.DeleteLocked),
    ("Match the Steam account", ScanningTests.Steam),
    ("Import selection and restore backup", ImportTests.Restore),
    ("Create missing files without a backup", ImportTests.Create),
    ("Back up only existing files in a mixed import", ImportTests.Mixed),
    ("Refuse a broken backup destination", ImportTests.BackupFailure),
    ("Preserve originals when a target is locked", ImportTests.Locked),
    ("Verify archive again after preview", SecurityTests.Corrupted),
    ("Reject a different valid archive after preview", SecurityTests.Swapped),
    ("Reject traversal in a manifest", SecurityTests.Traversal)
};

static Func<TestFolder, Task> Synchronous(Action<TestFolder> run) => folder =>
{
    run(folder);
    return Task.CompletedTask;
};

var suite = cases.Select(test => (test.Name, Run: Synchronous(test.Run))).ToList();
suite.Add(("Run scan, export, selective import, history and restore via MVVM commands", WorkflowTests.RoundTripAsync));
suite.Add(("Keep active view and selection when history cannot load", WorkflowTests.HistoryFailureAsync));

int failures = 0;
foreach (var test in suite)
{
    try
    {
        using var folder = new TestFolder();
        await test.Run(folder);
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"FAIL {test.Name}: {e}");
        failures++;
    }
}
return failures;
