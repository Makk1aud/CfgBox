# Перенос настроек редакторов в Windows

Пути в таблице указаны относительно `%APPDATA%`. CfgBox ищет только существующие файлы. Ссылки ведут на документацию разработчиков.

| Приложение | Стандартная папка | Что добавлено |
| --- | --- | --- |
| [Rider](https://www.jetbrains.com/help/rider/Directories_Used_by_the_IDE_to_Store_Settings_Caches_Plugins_and_Logs.html) | `JetBrains\Rider{version}` | Типы файлов и профили инспекций |
| [IntelliJ IDEA](https://www.jetbrains.com/help/idea/directories-used-by-the-ide-to-store-settings-caches-plugins-and-logs.html) | `JetBrains\IntelliJIdea{version}` | Типы файлов и профили инспекций |
| [WebStorm](https://www.jetbrains.com/help/webstorm/directories-used-by-the-ide-to-store-settings-caches-plugins-and-logs.html) | `JetBrains\WebStorm{version}` | Типы файлов и профили инспекций |
| [PhpStorm](https://www.jetbrains.com/help/phpstorm/directories-used-by-the-ide-to-store-settings-caches-plugins-and-logs.html) | `JetBrains\PhpStorm{version}` | Типы файлов и профили инспекций |
| [PyCharm](https://www.jetbrains.com/help/pycharm/directories-used-by-the-ide-to-store-settings-caches-plugins-and-logs.html) | `JetBrains\PyCharm{version}` | [Типы файлов и профили инспекций](https://www.jetbrains.com/help/pycharm/project-and-ide-settings.html) |
| [CLion](https://www.jetbrains.com/help/clion/directories-used-by-the-ide-to-store-settings-caches-plugins-and-logs.html) | `JetBrains\CLion{version}` | Типы файлов и профили инспекций |
| [Notepad++](https://github.com/notepad-plus-plus/npp-usermanual/blob/master/content/docs/config-files.md) | `Notepad++` | Правила списка функций `functionList\*.xml` и настройка панели инструментов `toolbarButtonsConf.xml` |
| [Sublime Text](https://www.sublimetext.com/docs/revert.html) | `Sublime Text\Packages\User` | [Схемы подсветки](https://www.sublimetext.com/docs/color_schemes.html) `*.sublime-color-scheme` и `*.tmTheme`, [темы](https://www.sublimetext.com/docs/themes.html) `*.sublime-theme` |

Для IDE JetBrains добавлены `filetypes\*.xml` и `inspection\*.xml` в профиле каждой версии. Например, `Rider2025.3` и `Rider2026.1` остаются отдельными профилями. Проектные настройки из `.idea` в эти правила не входят.

Правила рассчитаны на стандартную установку. Для переносимых сборок и переопределённых каталогов нужные файлы можно добавить вручную. Темы могут зависеть от изображений и пакетов, которые нужно установить отдельно.

Также проверяются [Community-версии JetBrains](https://support.jetbrains.com/hc/en-us/articles/40501921617938-Directories-used-by-the-IDE-to-store-settings-caches-plugins-and-logs) в `IdeaIC{version}` и `PyCharmCE{version}`, а также [Sublime Text 3](https://www.sublimetext.com/docs/revert.html) в `%APPDATA%\Sublime Text 3\Packages\User`.

Перед импортом закройте редактор, чтобы при выходе он не перезаписал восстановленные файлы. Используйте доверенные архивы. Например, в `shortcuts.xml` Notepad++ могут храниться команды и макросы.
