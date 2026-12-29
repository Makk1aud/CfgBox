# Перенос настроек игр в Windows

CfgBox показывает только найденные файлы. Указанные пути сверены с документацией и отчётами игроков. Набор файлов зависит от версии игры и от того, какие настройки менял игрок.

| Игра | Где искать | Что переносится | Источники |
| --- | --- | --- | --- |
| Apex Legends | `Saved Games/Respawn/Apex`, `steamapps/common/Apex Legends/cfg` | `local/settings.cfg`, `local/videoconfig.txt`, `profile/profile.cfg`, `autoexec.cfg` | [PCGamingWiki](https://www.pcgamingwiki.com/wiki/Apex_Legends) |
| Counter-Strike 2 | `730/local/cfg`, `game/csgo/cfg` | Бинды и настройки слотов, `cs2_machine_convars.vcfg`, `cs2_video.txt`, `autoexec.cfg` | [Обзор файлов](https://tradeit.gg/blog/cs2-config/) |
| Deadlock | `1422450/remote`, `1422450/local/cfg`, `game/citadel` | `cfg/citadelkeys_personal.lst`, `user_keys.vcfg`, `user_convars.vcfg`, видео и параметры ПК, `cfg/autoexec.cfg`, VPK из `addons` и вложенных папок | [Бинды](https://forums.playdeadlock.com/threads/input-bug.32370/), [параметры ПК](https://forums.playdeadlock.com/threads/unable-to-access-public-builds-error-failed-getting-hero-builds.170043/), [моды](https://deadlockforge.net/wiki/start/installing-mods/) |
| Dota 2 | `570/remote`, `570/local/cfg`, `game/dota/cfg` | `cfg/dotakeys_personal.lst`, `user_keys.vcfg`, `user_convars.vcfg`, `machine_convars.vcfg`, `video.txt`, `autoexec.cfg` | [Бинды](https://steamcommunity.com/sharedfiles/filedetails/?id=2873921508), [параметры ПК](https://github.com/ValveSoftware/Dota2-Gameplay/issues/15607), [видео и запуск](https://dota2-tools.com/blog/dota-2-settings-reset/) |
| VALORANT | `%LOCALAPPDATA%/VALORANT/Saved/Config/<профиль>` → `Windows` или `WindowsClient` | `GameUserSettings.ini`, `RiotUserSettings.ini` | [Riot Games](https://support.riotgames.com/en-us/riot/performance/reset-configuration-files), [структура профиля](https://filepathgeek.com/posts/valorant-settings-location/) |
| Fortnite | `%LOCALAPPDATA%/FortniteGame/Saved/Config/WindowsClient` | `GameUserSettings.ini` | [Epic Games](https://www.epicgames.com/help/c-34254770/c-38015632/fortnite-a22311370) |
| PUBG | `%LOCALAPPDATA%/TslGame/Saved/Config/WindowsNoEditor` | `GameUserSettings.ini`, `Engine.ini`, `Input.ini`, `Scalability.ini` | [Основной файл](https://pubgsettings.com/gameusersettings-location/), [другие INI](https://pubg1337.ru/guide/polnaja-optimizacija-pubg/) |
| Rocket League | `Документы/My Games/Rocket League/TAGame/Config` | `TAInput.ini`, `TASystemSettings.ini`, `TAGame.ini` | [Epic Games](https://www.epicgames.com/help/c-37599050/c-42869540/que-hago-si-rocket-league-no-guarda-mi-configuracion-a14545782), [TAGame.ini](https://steamcommunity.com/app/252950/discussions/0/2727382174625365647/) |
| Overwatch 2 | `Документы/Overwatch/Settings` | `Settings_v0.ini` | [Форум Blizzard](https://us.forums.blizzard.com/en/overwatch/t/high-precision-mouse-input-broken-temp-solution/1035838) |
| Rainbow Six Siege | `Документы/My Games/Rainbow Six - Siege/<профиль>` | `GameSettings.ini` | [Ubisoft](https://www.ubisoft.com/en-us/help/rainbow-six-siege/purchases-and-rewards/article/changing-your-data-centre-manually-in-rainbow-six-siege-pc/000060594) |

Пути с числовым идентификатором игры отсчитываются от `Steam/userdata/<аккаунт>/`. Пути с `game/` начинаются в папке установленной игры в библиотеке Steam. Для восстановления настроек аккаунта войдите в Steam с тем же идентификатором и запустите игру хотя бы один раз.

Перед импортом закройте игру. Файлы графики и параметры ПК можно пропустить при смене оборудования. Облачная синхронизация игры может перезаписать локальные изменения. В Deadlock CfgBox копирует VPK, а подключение модов через `gameinfo.gi` остаётся отдельным шагом.
