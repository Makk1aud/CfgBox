# Покрытие CfgBox модульными тестами

Замер на Windows в Release для .NET 10 с Coverlet Collector 6.0.4. В фильтр входят только тесты категории Unit. Параметризованные случаи считаются отдельно. Включена вся сборка CfgBox с WPF. После выделения интерфейсов и адаптеров изменилось количество измеряемых строк и веток.

| Метрика | 846a34c с коллектором | 0b080bc | После выделения интерфейсов |
| --- | ---: | ---: | ---: |
| Модульные случаи | 65 | 150 | 219 |
| Строки | 370 / 2046 (18,08%) | 630 / 2046 (30,79%) | 1086 / 2128 (51,03%) |
| Ветки | 234 / 1646 (14,22%) | 473 / 1646 (28,73%) | 923 / 1678 (55,0%) |

Добавлены проверки транзакций и отката, изменений назначения между подтверждением и записью, удаления копий, обнаружения профилей и модов, выбора библиотеки Steam, состояния процессов и поиска значков. В тестах Moq подменяет системные зависимости.

Нулевое покрытие относится только к модульному запуску. Отдельно проверяются операции с временными файлами и сценарии через команды MVVM. Модульный запуск не проверяет отрисовку WPF, реальные значки Windows и содержимое реестра.

## Повторный замер из корня проекта

```powershell
dotnet test CfgBox.Tests -c Release --filter Category=Unit --collect:"XPlat Code Coverage" --results-directory work/coverage/unit
```

В конце запуска dotnet test выводит путь к файлу coverage.cobertura.xml. Для сравнения используйте атрибуты lines-covered, lines-valid, branches-covered и branches-valid корневого элемента coverage.

## Покрытые строки по файлам после рефакторинга

| Файл | Покрыто | Всего |
| --- | ---: | ---: |
| `App.xaml` | 0 | 1 |
| `Configuration/Definitions.cs` | 6 | 7 |
| `Configuration/DefinitionValidator.cs` | 31 | 35 |
| `Configuration/FilePattern.cs` | 46 | 46 |
| `Configuration/SettingsLoader.cs` | 0 | 39 |
| `Models/Config.cs` | 4 | 4 |
| `Models/CustomKey.cs` | 21 | 21 |
| `obj/Release/net10.0-windows/GeneratedInternalTypeHelper.g.cs` | 0 | 11 |
| `Services/Archives/Archive.cs` | 1 | 27 |
| `Services/Archives/ArchiveFormat.cs` | 85 | 86 |
| `Services/Archives/ArchiveWriter.cs` | 39 | 42 |
| `Services/Archives/BackupHistory.cs` | 1 | 26 |
| `Services/Archives/BackupStore.cs` | 2 | 3 |
| `Services/Archives/FileTransaction.cs` | 64 | 67 |
| `Services/Archives/IArchiveFiles.cs` | 0 | 12 |
| `Services/Archives/ImportPlan.cs` | 20 | 22 |
| `Services/Archives/ImportPreview.cs` | 1 | 11 |
| `Services/Archives/ImportService.cs` | 21 | 53 |
| `Services/Discovery/BuiltInDiscovery.cs` | 95 | 96 |
| `Services/Discovery/Catalog.cs` | 1 | 54 |
| `Services/Discovery/Catalog.Search.cs` | 4 | 12 |
| `Services/Discovery/CustomFileIndex.cs` | 0 | 49 |
| `Services/Discovery/CustomPaths.cs` | 24 | 50 |
| `Services/Discovery/CustomPaths.Files.cs` | 3 | 52 |
| `Services/Discovery/CustomPaths.Folders.cs` | 0 | 45 |
| `Services/Discovery/DiscoveryFiles.cs` | 0 | 6 |
| `Services/Discovery/DiscoveryPaths.cs` | 9 | 25 |
| `Services/Discovery/ImportApproval.cs` | 13 | 13 |
| `Services/Discovery/ProcessActivity.cs` | 37 | 37 |
| `Services/Discovery/ProcessWindows.cs` | 0 | 7 |
| `Services/Discovery/SteamEnvironment.cs` | 0 | 7 |
| `Services/Discovery/SteamLocator.cs` | 31 | 36 |
| `Services/Icons/IconResolver.cs` | 118 | 130 |
| `Services/Icons/InstalledIcons.cs` | 0 | 5 |
| `Services/Icons/WindowsIconPlatform.cs` | 0 | 50 |
| `ViewModels/AddFilesViewModel.cs` | 20 | 20 |
| `ViewModels/ApplicationViewModel.cs` | 57 | 62 |
| `ViewModels/BackupCardViewModel.cs` | 38 | 38 |
| `ViewModels/DeletionPrompt.cs` | 3 | 12 |
| `ViewModels/DisplayFormat.cs` | 8 | 9 |
| `ViewModels/FileListViewModel.cs` | 67 | 67 |
| `ViewModels/FileRowViewModel.cs` | 31 | 31 |
| `ViewModels/HistoryViewModel.cs` | 52 | 52 |
| `ViewModels/ImportStatus.cs` | 11 | 11 |
| `ViewModels/ItemCommand.cs` | 4 | 6 |
| `ViewModels/IUserInteraction.cs` | 1 | 1 |
| `ViewModels/MainViewModel.cs` | 87 | 127 |
| `ViewModels/MainViewModel.CustomFiles.cs` | 7 | 55 |
| `ViewModels/MainViewModel.Transfer.cs` | 9 | 70 |
| `ViewModels/ObservableObject.cs` | 5 | 5 |
| `ViewModels/RelayCommand.cs` | 9 | 9 |
| `Views/AddFilesDialog.xaml` | 0 | 2 |
| `Views/AddFilesDialog.xaml.cs` | 0 | 30 |
| `Views/BackupCard.xaml` | 0 | 1 |
| `Views/BackupCard.xaml.cs` | 0 | 9 |
| `Views/Dialogs/Prompt.cs` | 0 | 133 |
| `Views/MainWindow.Actions.cs` | 0 | 24 |
| `Views/MainWindow.Applications.cs` | 0 | 44 |
| `Views/MainWindow.Controls.cs` | 0 | 19 |
| `Views/MainWindow.CustomFiles.cs` | 0 | 11 |
| `Views/MainWindow.Files.cs` | 0 | 26 |
| `Views/MainWindow.xaml` | 0 | 1 |
| `Views/MainWindow.xaml.cs` | 0 | 43 |
| `Views/NestedScrollViewer.cs` | 0 | 3 |
| `Views/SearchBox.xaml` | 0 | 3 |
| `Views/SearchBox.xaml.cs` | 0 | 14 |
| `Views/ViewFactory.cs` | 0 | 3 |
