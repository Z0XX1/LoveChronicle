# Архитектура

## Стек и структура

Unity `6000.3.22f1`, Universal 2D / URP, uGUI, TextMesh Pro, Input System 1.20.0. Android ARM64, IL2CPP, HybridCLR 9.2.1. Разработка на Windows. Сервер ASP.NET Core (.NET 10), Npgsql 10.0.3 и PostgreSQL 17. Бинарные ассеты хранятся через Git LFS.

| Путь относительно корня | Назначение |
| --- | --- |
| `Assets/ArtSource/` | Авторские PNG, спрайт-листы, шрифты, музыка и звуки. |
| `Assets/_Game/Scenes/` | Четыре рабочие сцены Unity. |
| `Assets/_Game/Scripts/Calendar/`, `Diary/`, `Weather/`, `Audio/` | Доменные механики, локальные хранилища, представление. |
| `Assets/_Game/Scripts/UI/` | Навигация, настройки, достижения, визуальная новелла, админ-панель. |
| `Assets/_Game/Scripts/Loading/` | Загрузчик, мини-игра первого запуска, стабильные общие сервисы в `Shared/`. |
| `Assets/_Game/Content/` | `GameAudio.prefab`, `AchievementIcons.asset`, ресурсы, загружаемые из игрового пакета. |
| `Assets/_Game/Settings/` | Игровые шейдеры, материалы и TMP-ресурсы. |
| `Assets/_Game/Editor/` | Вспомогательные настройки сцен, нарезка ассетов, инструменты проверки и публикации. |
| `Assets/Settings/`, `ProjectSettings/`, `Packages/` | URP, параметры Android, Build Settings и зависимости. |
| `Server/LoveChronicle.Api/` | HTTP API, SQL и модели данных. |
| `Server/Updates/`, `Assets/StreamingAssets/GameUpdate/`, `Library/HybridCLR/` | Локальные генерируемые артефакты системы обновлений. Подробнее в [updates.md](updates.md). |

## Сцены и поток выполнения

| Сцена | Ориентация, референс Canvas | Назначение |
| --- | --- | --- |
| `Loading` | Портрет, 1080×2340 | Первый запуск, идентификация, загрузка обновлений и Main. |
| `Main` | Портрет, 1080×2340 | Календарь, погода, меню, дневник как соседняя UI-страница. |
| `Dialogue` | Альбомная, 2340×1080 | Магазинчик свинки, диалог и ответы. |
| `Admin` | Портрет, 1080×2340 | Управление профилем игрока, сценариями и достижениями. |

`LoadingScreenController` → проверка API/DeviceID → `GameUpdateLoader` → синхронизация достижений → активация Main. В Build Settings включена только Loading, остальные сцены входят в AssetBundles. В Editor сцены открываются через `EditorSceneManager`. Переходы делайте через `SceneTransition`, который использует `GameUpdateLoader.LoadSceneAsync`, удерживает чёрную завесу, меняет ориентацию и регулирует звук.

Две asmdef: `LoveChronicle.Bootstrap` (вся папка Loading) содержит `DeviceIdentity`, `GameServer`, `GameAudioSettings`, `GameFrameRate`, `SafeAreaFitter` и загрузчик. `LoveChronicle.Game` содержит остальную игровую логику и зависит от Bootstrap. Ссылки из Bootstrap на игровой код проходят через Reflection (синхронизация достижений) и загрузку сцен/ресурсов. Подробности совместимости в [updates.md](updates.md).

## Данные и взаимодействия

- `DeviceIdentity` выбирает профиль и идентификатор устройства. `CalendarLocalStore` и `DiaryLocalStore` хранят JSON по профилю в `Application.persistentDataPath`. PlayerPrefs используется для настроек, локальных достижений, кэша диалогов, идентификации и флагов загрузки.
- `GameDayClock` используется календарём и дневником. `CalendarController` ведёт синхронизацию календаря и вступления. `DiaryController` синхронизирует отдельные записи и название. `WeatherController` периодически запускает `RemoteGameProgress.Sync` и `AchievementProgress.Synchronize`.
- `RemoteGameProgress` содержит серверные настройки окружения, сценарии и прохождения. `WeatherController` рассчитывает конечную погоду и передаёт её `GameAudioController`. Дневник управляет видимостью главной страницы через `LeftPageSlider`.
- События календаря, дневника, диалогов и погоды поступают в `AchievementProgress`. Уведомления выдаёт `AchievementNotification`. Backend хранит и проверяет доступные ему факты. Админ-панель работает через те же серверные данные с отдельной авторизацией.

Для запуска локального API используйте [Server/README.md](../Server/README.md). Рабочий адрес редактора — `127.0.0.1:5078`, текущий LAN-адрес для Development Build записан в Loading и Main. Его необходимо проверять после смены сети.
