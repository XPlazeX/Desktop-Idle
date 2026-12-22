# Прототип прозрачного desktop-окна Unity

Добавлен отладочный захват цветов **за окном Player**: сетка квадратов 4×4–16×16 и нижняя панель переключения. Настройка и проверка: [DesktopColorGrid.md](DesktopColorGrid.md). В Editor доступно только расположение сетки; захват проверяется в Windows-сборке.

Пиксельарт в текущей сцене: уже подключены контроллер окна/камеры и временные кнопки ×1–×3 для `Sponge_1`, 512×512, PPU 64, запас 1.5. Окно квадратное, ограничено короткой стороной монитора; выбранный целый масштаб сохраняется, слишком большой арт обрезается. Изменение размера проходит через `TransparentWindowController` с восстановлением прозрачности и окна без рамки. Настройка, размеры и проверка: [PixelArtWindow.md](PixelArtWindow.md). Ниже описан исходный тест прозрачности; его команда Reset пересоздаёт сцену и удаляет добавленный пиксельарт/UI.

Только Windows Standalone x86_64. Новый `TransparentWindowController.cs` использует C# P/Invoke к системным `user32.dll` и `dwmapi.dll`. Win32-код исключён из Editor через `UNITY_STANDALONE_WIN && !UNITY_EDITOR`. Сторонние пакеты и native plugins не добавлены; `Debug.cs` и существующие игровые сцены не использованы и не изменены.

Основной эксперимент — `DwmAlpha`: `DwmExtendFrameIntoClientArea` с отрицательными margins и Camera Clear Color `(0,0,0,0)`. Это не гарантия настоящей alpha transparency: камера, URP и механизм показа Windows должны сохранить совместимый alpha-канал. Возвращённый `S_OK` подтверждает вызов DWM, но не корректное смешивание пикселей с рабочим столом. [Microsoft: DwmExtendFrameIntoClientArea](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmextendframeintoclientarea).

## Исходный проект

Проверены `ProjectVersion.txt`, `manifest.json`, Graphics/Quality/Player Settings и URP assets:

| Параметр | Исходное значение |
| --- | --- |
| Unity | 6000.6.4f1 |
| Render pipeline | URP 17.6.0, 2D Renderer |
| Graphics Settings default pipeline | Не задан |
| Quality Settings pipeline | Все 6 уровней переопределены `Assets/Settings/UniversalRP.asset` |
| Standalone Quality | Ultra |
| Color Space | Linear |
| Window | Fullscreen Window, 1920×1080; Default Is Native Resolution включён |
| Run In Background | Выключен |
| Graphics APIs | Автоматический выбор; конкретный API нужно смотреть в Player.log |
| Use DXGI Flip Model Swapchain | Включён |
| URP HDR / MSAA | HDR включён; MSAA = 1, то есть выключен |
| URP Alpha Processing | `m_AllowPostProcessAlphaOutput = 0` |
| HDR display support / Use HDR display | Выключены |
| Unity Splash Screen | Включён |

Отсутствие pipeline в Graphics Settings **не означает Built-in**: Quality overrides включают URP. Камеры существующих сцен не менялись; их настройки не являются настройками теста.

## Unity Player Settings

Запустить `Tools → Transparent Window → Configure Minimal Windows Player Settings`.
Команда явно **сохраняет** следующие изменения в проекте; их также применяет команда Build:

- Resolution and Presentation: Windowed, 800×600, Default Is Native Resolution OFF, Resizable Window OFF, Allow Fullscreen Switch OFF.
- Run In Background ON, Visible In Background ON. Игра продолжает обновляться после Alt+Tab.
- Auto Graphics API for Windows OFF; в списке только Direct3D11.
- Color Space = Gamma для первого SDR-теста: преобразование уже premultiplied RGB из Linear в sRGB может дать светлый ореол. Linear и корректную композицию цвета проверять отдельно позже.
- Use DXGI Flip Model Swapchain OFF; Allow HDR Display Support OFF; Use HDR Display OFF.
- Splash Screen OFF, чтобы непрозрачный splash не мешал стартовому тесту.
- Все Quality levels: Anti Aliasing Disabled. URP assets каждого override: HDR OFF, MSAA Disabled, Alpha Processing ON.

**DX11 + Flip Model OFF обязательны для этого DWM-эксперимента.** Unity документирует несовместимость flip model с прозрачностью через `DwmExtendFrameIntoClientArea`; DX12 всегда использует flip model. Это необходимая настройка, но она сама по себе не доказывает fractional alpha. [Unity: PlayerSettings.useFlipModelSwapchain](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/PlayerSettings-useFlipModelSwapchain.html).

## Camera и тестовая сцена

Открыть `Assets/TransparentWindowTest/TransparentWindowTest.unity`.
При необходимости восстановить её: `Tools → Transparent Window → Create or Reset Test Scene` — пересоздаёт только тестовую сцену и её тестовые texture/material assets.

- Camera: Orthographic, Size 3, Solid Color, прозрачный **чёрный** RGBA `(0,0,0,0)`, HDR OFF, MSAA OFF, URP Post Processing OFF, Antialiasing None, без RenderTexture/stack/Volume.
- Один SpriteRenderer: непрозрачное чёрное ядро, непрозрачная белая полоса, белое кольцо с alpha 0.5 и мягкий внешний край.
- Один ParticleSystem: полупрозрачные частицы с плавным исчезновением; используется ParticleSystemRenderer.
- Отдельный Screen Space Overlay Canvas: небольшой UI Image с alpha 0.35 и Text. Большая часть окна полностью пустая.
- Тестовый unlit shader пишет premultiplied RGB и использует `Blend One OneMinusSrcAlpha`, сохраняя source-over alpha. Материалы включены в сцену, чтобы shader попадал в build. UI shader предназначен для этого простого теста без Mask/RectMask2D.

На объекте `Transparent Window Controller`: Target Camera = Main Camera, Always On Top ON, Transparent Background ON, Transparency Mode = DwmAlpha. `ApplySettings()` применяется после изменения параметров из кода; компонент также отслеживает изменения своих bool/режима во время выполнения.

## Build

1. Сохранить тестовую сцену. Выбрать Windows, Architecture x86_64 в Build Profiles.
2. Запустить `Tools → Transparent Window → Build Windows x86_64 Test`.
3. Получится `Builds/TransparentWindowPrototype/TransparentWindowPrototype.exe`. Запускать exe вместе с созданной папкой `_Data` и остальными файлами сборки.

Build использует только тестовую сцену, не меняя общий список Editor Build Settings. При этом Unity по-прежнему компилирует все C# scripts проекта; старый `Debug.cs` не прикреплён к тестовой сцене и не используется прототипом.
Без GUI доступны `-executeMethod DesktopWindowPrototype.Editor.TransparentWindowPrototype.GenerateScene` и `.BuildWindows`. Не запускать второй Editor на уже открытом проекте.

## Test

1. Подложить под окно контрастное изображение или приложение со светлыми и тёмными полосами. Пустые области должны показывать его без непрозрачного прямоугольника.
2. **Чёрное ядро с alpha 1 должно закрывать фон.** Если оно исчезает вместе с фоном, виден цветовой cutout, а настоящая alpha не подтверждена.
3. **Белое кольцо с alpha 0.5 должно смешиваться с обеими полосами**, меняя вид при перемещении подложки. Непрозрачное серое кольцо или тёмный ореол означает потерю/неправильное смешивание alpha. Мягкие края, fading particles и UI alpha тоже должны смешиваться с подложкой.
4. Проверить отсутствие рамки/title bar; Alt+Tab не останавливает particles. Always On Top ON держит окно над обычными приложениями; OFF допускает перекрытие другим окном. Окно остаётся обычным top-level desktop-окном.
5. Проверить Windows scaling 100%, 125%, 150%, перенос за UI Drag Handle между мониторами с разным DPI, включая монитор слева от основного. Прототип не выполняет привязку к рабочей области монитора.
6. Проверить `Player.log` на ошибки HWND/Win32/DWM и выбранный graphics API. `S_OK` и успешная сборка не заменяют визуальные проверки пунктов 1–3. Закрытие окна: Alt+F4.

Последние изменения UI/перетаскивания проверяются компилятором C# с библиотеками Unity, без запуска Unity или сборки Player. Визуальные проверки alpha и перетаскивания выполнить вручную в своём Windows build.

## Интерактивный UI и перетаскивание

У `Image`, на котором находится `Button`, включить **Raycast Target**. Изначально тестовые Image/Text были декоративными, поэтому у них этот флаг был выключен: добавление Button само его не включает. В сохранённой тестовой сцене флаг Image кнопки исправлен; в уже открытой сцене проверить его в Inspector. У текста флаг можно оставить выключенным. Canvas должен иметь GraphicRaycaster, а сцена — EventSystem + InputSystemUIInputModule с назначенными Point/LeftClick actions. В этой сцене они уже присутствуют.

`Button → Transition = Color Tint` меняет цвет Target Graphic при наведении/нажатии. `On Click` — отдельный список обработчиков: пока он пуст, нажатие не выполняет действия игры.

Для отдельной полоски перетаскивания: `Tools → Transparent Window → Add Drag Handle To Current Scene`. Команда добавляет UI в текущую сцену через Undo, не пересоздаёт её и не запускает build. Затем сохранить сцену самостоятельно.

Вручную: создать небольшой UI Image/Panel, включить Raycast Target, добавить `WindowDragHandle` и назначить `Window Controller` на объект с `TransparentWindowController`. Расположить панель отдельно от кнопок. Для начала движения удерживать левую кнопку мыши и сдвинуть её дальше EventSystem Drag Threshold.

Перетаскивается настоящий HWND, а не RectTransform Canvas. Начало приходит от локального UI; координаты курсора считываются только во время этого жеста, глобальных input hooks нет. Движение прекращается после отпускания кнопки, потери фокуса или отключения handle. Native перемещение работает только в Windows Player; в Editor окно не двигается. Проверить перенос на другой монитор, отпускание мыши за пределами handle и непрерывную анимацию particles во время движения.

## Если DWM не сохраняет alpha

Сначала проверить DX11, Flip Model OFF, alpha камеры, отсутствие HDR/MSAA/post effects и все Quality pipeline overrides. URP может потерять alpha в промежуточных/final passes; Built-in убирает часть этих проходов, но переход на него не гарантирует совместимость Windows presentation. Тест намеренно остаётся на текущем URP.

Минимальный явный fallback: у контроллера выбрать `Transparency Mode = ColorKey`, оставить Transparent Background ON и Color Key = magenta `(1,0,1)`, сохранить сцену и пересобрать. Из кода: выставить режим и вызвать `ApplySettings()`. Автоматического перехода на ColorKey нет.
Fallback использует `WS_EX_LAYERED` и `SetLayeredWindowAttributes(..., LWA_COLORKEY)`; камера очищается непрозрачной magenta. Совпадающие RGB исчезают бинарно. Полупрозрачные edges/particles/UI предварительно смешиваются с magenta и оставляют цветную кайму: это не рабочий путь для будущих glow и мягкой alpha.

Per-pixel click-through и `WS_EX_TRANSPARENT` не реализованы. У ColorKey есть неизбежная особенность Windows: color-keyed пиксели пропускают mouse messages даже без `WS_EX_TRANSPARENT`; это штатный hit testing layered window, а не добавленная система input. [Microsoft: Layered Windows](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features#layered-windows).

Если black-core/half-ring тест не проходит, для гарантированной per-pixel alpha следующий отдельный шаг — RenderTexture → premultiplied ARGB bitmap → `UpdateLayeredWindow`, либо явная composition swapchain через DirectComposition. C# P/Invoke возможен, но первый путь требует GPU→CPU копирования каждого кадра, второй — доступа к графическому устройству Unity. Это выходит за минимальный прототип и пока не реализовано.

## Возможные проблемы

- **DX12 / flip model:** этот DWM-путь не подходит; начинать с DX11 legacy BitBlt.
- **URP / Built-in:** проверить alpha каждого intermediate/final pass. Quality override может незаметно выбрать другой pipeline asset.
- **HDR / post-processing / MSAA:** формат без alpha, очистка alpha и resolve могут испортить результат. В прототипе выключены; будущие эффекты добавлять по одному с повторением black-core/half-ring теста.
- **Camera alpha:** RGB black и alpha 0 нужны вместе; alpha 0 у цветного clear может оставить видимый оттенок. Camera alpha не делает HWND автоматически прозрачным.
- **Color Space:** исходный проект Linear, baseline использует Gamma. Для Linear может потребоваться unpremultiply → sRGB encode → premultiply перед выводом в desktop compositor; проверять отдельно от факта наличия alpha.
- **Windows scaling / DPI:** Unity resolution и физические Windows pixels могут различаться; после снятия рамки фактическая client area может отличаться от 800×600. Сопоставление координат ввода здесь не реализовано.
- **Несколько мониторов:** разные DPI/HDR/драйверы и отрицательные desktop coordinates требуют отдельной проверки. Позицию/размер окно сохраняет, адаптацию к монитору не выполняет.

Win32 extended styles изменяются в одном месте контроллера. Позднее там можно добавить отдельный `SetClickThrough(bool)` без переписывания поиска HWND и DWM-настройки. Игровые механики, сохранения и глобальный input отсутствуют.
