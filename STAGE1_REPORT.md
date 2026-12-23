# LoveChronicle — отчёт по этапу 1

> Исторический отчёт. Текущую структуру и готовность проекта см. в [docs/architecture.md](docs/architecture.md) и [docs/status.md](docs/status.md).

## 1. Версия Unity

- Unity Editor: `6000.3.22f1` (`1c726e1fb402`).
- Проект сохранён на исходном Universal 2D / URP; Render Pipeline и версия Unity не менялись.

## 2. Package/compile errors

До настройки проект имел две известные несовместимости пакетов:

- `com.unity.collab-proxy`: неоднозначная ссылка `ObjectInfo` между `Codice.CM.Common.ObjectInfo` и `UnityEditor.ObjectInfo`;
- `com.unity.inputsystem`: обращение к отсутствующему `BuildTarget.ReservedCFE`.

Исходники в `Library/PackageCache` не редактировались. После разрешения пакетов и добавления Stage 1 scripts Unity завершил C#-сборку сообщением `Tundra build success`. В итоговом чистом Play Mode Console показала 0 errors и 0 warnings.

## 3. Пакеты

- `com.unity.collab-proxy` удалён из `Packages/manifest.json`; проект остаётся на обычном Git.
- `com.unity.inputsystem`: `1.20.0`.
- `com.unity.2d.aseprite`: `3.0.2`.
- `com.unity.render-pipelines.universal`: запись manifest `17.0.3`, Render Pipeline не менялся.

Перезапуск Unity для package resolution сейчас не требуется: пакеты уже разрешены, проект скомпилирован.

## 4. PNG в Assets/ArtSource

| Имя | Размер | Aspect ratio W/H | Предполагаемое назначение |
| --- | ---: | ---: | --- |
| `BACKGROUND_summerFINALE.png` | 390 × 843 | 0.462633 | Полноэкранный вертикальный летний pixel-art background |
| `logoFINALE.png` | 498 × 195 | 2.553846 | Прозрачный pixel-art логотип в верхней части экрана |

Исходные PNG не изменялись.

## 5. Выбранный background

- Выбран `Assets/ArtSource/BACKGROUND_summerFINALE.png`.
- Размер: 390 × 843 px.
- Это единственный кандидат; имя, вертикальная композиция и aspect ratio однозначно соответствуют фону для Samsung A34.

## 6. Import settings background

- Texture Type: Sprite (2D and UI).
- Существующий Sprite Mode `Multiple` сохранён.
- Filter Mode: Point (no filter).
- Generate Mip Maps: Off.
- Default Compression: None.
- Android override: RGBA32, Compression None.

Для `logoFINALE.png` применены те же pixel-art настройки импорта: Sprite (2D and UI), Point (no filter), mipmaps Off, Compression None и Android RGBA32 без компрессии. Прозрачность исходного PNG сохранена.

## 7. Canvas

- Render Mode: Screen Space - Overlay.
- UI Scale Mode: Scale With Screen Size.
- Reference Resolution: 1080 × 2340.
- Screen Match Mode: Match Width Or Height.
- Match: 0 (Width).
- `Background` — первый child Canvas и находится вне Safe Area.
- `AspectRatioFitter` использует `Envelope Parent` и aspect ratio `390 / 843`, поэтому фон заполняет экран без непропорционального растяжения; небольшое обрезание краёв допустимо.
- `SafeAreaRoot` — пустой stretch `RectTransform` с `SafeAreaFitter`, который применяет `Screen.safeArea` во время выполнения.
- `Logo` — первый child `SafeAreaRoot`, привязан к верхнему центру, имеет ширину 880 px при reference resolution 1080 × 2340, сохраняет исходные пропорции и отступает на 72 px от верхней границы Safe Area.

## 8. Player Orientation и Android

- Default Orientation: Portrait.
- Auto Rotation не используется, потому что выбрана фиксированная ориентация Portrait.
- Landscape orientation не используется.
- Active Build Target: Android.
- В установленном Editor найдены Android Build Support, SDK, NDK и OpenJDK.
- Keystore/signing не менялись.

## 9. Main Scene

Создана и добавлена первой и единственной enabled-сценой в Build Settings:

`Assets/_Game/Scenes/Main.unity`

Иерархия:

```text
Main
├── Main Camera
├── Canvas
│   ├── Background
│   └── SafeAreaRoot
│       └── Logo
└── EventSystem
```

`EventSystem` оставлен без input module: на этом этапе нет интерактивности, а legacy `StandaloneInputModule` конфликтовал с активным новым Input System в Play Mode.

Идемпотентная повторная настройка доступна через `Tools/LoveChronicle/Выполнить настройку этапа 1` и не создаёт второй Canvas, Background, Logo или EventSystem.

## 10. Как проверить Samsung Galaxy A34

Preset Fixed Resolution `A34 1080x2340` создан и выбран в Game View. Play Mode на этом точном разрешении проверен: виден весь нижний тёмно-зелёный край фона, остаётся небо сверху, а логотип расположен по центру верхней части экрана, полностью виден и не пересекает крону дерева. Чёрных полос и искажения нет.

## 11. Как проверить POCO X5 5G

1. Через `+` добавить Fixed Resolution `POCO X5 — 1080 × 2400`.
2. Выбрать её и запустить Play Mode.
3. Ожидается полное покрытие экрана с небольшим симметричным crop по ширине, без искажения и чёрных полос.

## 12. Что реально проверено и какие ручные шаги остались

Проверено:

- Main Scene открывается в Unity;
- C# compilation завершилась успешно;
- Play Mode запускается;
- в Game View `A34 1080x2340` виден статичный пользовательский фон без чёрных полос, с сохранённым низом и небом сверху;
- логотип `logoFINALE.png` корректно отображается поверх фона, сохраняет прозрачность и положение внутри Safe Area;
- Console чистая: 0 errors, 0 warnings в итоговом Play Mode;
- Canvas/Scaler, sprite link, AspectRatioFitter, SafeAreaFitter, Portrait и Android target сохранены;
- Android SDK, NDK и OpenJDK присутствуют.

Осталось вручную:

- добавить Game View preset POCO через публичный интерфейс `Game View +` и проверить высоту 1080 × 2400;
- при необходимости собрать APK и проверить его на физических Samsung A34 и POCO X5 5G.

APK не собирался и на физические устройства не устанавливался.

## 13. Сознательно не реализовано

Не реализовывались календарь, счётчик дней, кнопки, достижения, свинка, качели, интерактивность, анимации, Animator, Input Actions, мини-игры, магазин, инвентарь, диалоги, погода, backend, базы данных, авторизация, Addressables, HybridCLR, save system и сервисная архитектура.
