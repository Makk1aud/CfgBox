# Покрытие CfgBox модульными тестами

Замер выполнен на Windows в Release для .NET 10 с Coverlet Collector 6.0.4. Сравнение с 846a34c после подключения коллектора. В обоих запусках измерена одна и та же сборка приложения, включая WPF. В фильтр входят только тесты категории Unit. Параметризованные случаи считаются отдельно.

| Метрика | До | После |
| --- | ---: | ---: |
| Модульные случаи | 65 | 150 |
| Строки | 370 / 2046 (18,08%) | 630 / 2046 (30,79%) |
| Ветки | 234 / 1646 (14,22%) | 473 / 1646 (28,73%) |

Добавлены проверки манифеста и лимитов ZIP в памяти, разрешений на импорт, переносимых путей, шаблонов, выбора файлов, карточек копий, ошибок и отмены команд.

Нулевое покрытие в таблице относится только к модульному запуску. Операции с реальными файлами, включая откат и замену, проверяются отдельно в Integration. Отрисовка WPF, системные значки и поиск установленных программ остаются вне этого набора.

## Повторный замер из корня проекта

```powershell
dotnet test CfgBox.Tests -c Release --filter Category=Unit --collect:"XPlat Code Coverage" --results-directory work/coverage/unit
```

В конце запуска dotnet test выводит путь к файлу coverage.cobertura.xml. Для сравнения используйте атрибуты lines-covered, lines-valid, branches-covered и branches-valid корневого элемента coverage.

## Покрытые строки по файлам

| Файл | До | После | Всего |
| --- | ---: | ---: | ---: |
| `App.xaml` | 0 | 0 | 1 |
| `Configuration/Definitions.cs` | 4 | 4 | 7 |
| `Configuration/DefinitionValidator.cs` | 31 | 31 | 35 |
| `Configuration/FilePattern.cs` | 35 | 46 | 46 |
| `Configuration/SettingsLoader.cs` | 0 | 0 | 39 |
| `Models/Config.cs` | 2 | 4 | 4 |
| `Models/CustomKey.cs` | 2 | 21 | 21 |
| `Services/Archives/Archive.cs` | 0 | 1 | 27 |
| `Services/Archives/ArchiveFormat.cs` | 11 | 69 | 84 |
| `Services/Archives/ArchiveWriter.cs` | 0 | 0 | 40 |
| `Services/Archives/BackupHistory.cs` | 0 | 1 | 26 |
| `Services/Archives/FileTransaction.cs` | 0 | 0 | 61 |
| `Services/Archives/ImportPlan.cs` | 0 | 0 | 26 |
| `Services/Archives/ImportService.cs` | 0 | 0 | 54 |
| `Services/Discovery/BuiltInDiscovery.cs` | 0 | 8 | 96 |
| `Services/Discovery/Catalog.cs` | 1 | 1 | 54 |
| `Services/Discovery/Catalog.Search.cs` | 4 | 4 | 12 |
| `Services/Discovery/CustomFileIndex.cs` | 0 | 0 | 49 |
| `Services/Discovery/CustomPaths.cs` | 0 | 24 | 50 |
| `Services/Discovery/CustomPaths.Files.cs` | 0 | 3 | 52 |
| `Services/Discovery/CustomPaths.Folders.cs` | 0 | 0 | 45 |
| `Services/Discovery/DiscoveryPaths.cs` | 7 | 7 | 25 |
| `Services/Discovery/ImportApproval.cs` | 0 | 13 | 13 |
| `Services/Discovery/ProcessActivity.cs` | 16 | 16 | 37 |
| `Services/Discovery/SteamLocator.cs` | 0 | 0 | 30 |
| `Services/Icons/InstalledIcons.cs` | 0 | 0 | 176 |
| `ViewModels/AddFilesViewModel.cs` | 20 | 20 | 20 |
| `ViewModels/ApplicationViewModel.cs` | 52 | 57 | 62 |
| `ViewModels/BackupCardViewModel.cs` | 0 | 36 | 38 |
| `ViewModels/DeletionPrompt.cs` | 0 | 3 | 12 |
| `ViewModels/DisplayFormat.cs` | 8 | 8 | 9 |
| `ViewModels/FileListViewModel.cs` | 67 | 67 | 67 |
| `ViewModels/FileRowViewModel.cs` | 17 | 31 | 31 |
| `ViewModels/HistoryViewModel.cs` | 6 | 22 | 47 |
| `ViewModels/ImportStatus.cs` | 7 | 11 | 11 |
| `ViewModels/ItemCommand.cs` | 4 | 4 | 6 |
| `ViewModels/IUserInteraction.cs` | 1 | 1 | 1 |
| `ViewModels/MainViewModel.cs` | 58 | 87 | 127 |
| `ViewModels/MainViewModel.CustomFiles.cs` | 0 | 7 | 55 |
| `ViewModels/MainViewModel.Transfer.cs` | 3 | 9 | 70 |
| `ViewModels/ObservableObject.cs` | 5 | 5 | 5 |
| `ViewModels/RelayCommand.cs` | 9 | 9 | 9 |
| `Views/AddFilesDialog.xaml` | 0 | 0 | 2 |
| `Views/AddFilesDialog.xaml.cs` | 0 | 0 | 30 |
| `Views/BackupCard.xaml` | 0 | 0 | 1 |
| `Views/BackupCard.xaml.cs` | 0 | 0 | 9 |
| `Views/Dialogs/Prompt.cs` | 0 | 0 | 133 |
| `Views/MainWindow.Actions.cs` | 0 | 0 | 24 |
| `Views/MainWindow.Applications.cs` | 0 | 0 | 44 |
| `Views/MainWindow.Controls.cs` | 0 | 0 | 19 |
| `Views/MainWindow.CustomFiles.cs` | 0 | 0 | 11 |
| `Views/MainWindow.Files.cs` | 0 | 0 | 26 |
| `Views/MainWindow.xaml` | 0 | 0 | 1 |
| `Views/MainWindow.xaml.cs` | 0 | 0 | 43 |
| `Views/NestedScrollViewer.cs` | 0 | 0 | 3 |
| `Views/SearchBox.xaml` | 0 | 0 | 3 |
| `Views/SearchBox.xaml.cs` | 0 | 0 | 14 |
| `Views/ViewFactory.cs` | 0 | 0 | 3 |
