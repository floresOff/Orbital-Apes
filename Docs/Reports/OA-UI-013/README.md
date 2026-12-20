# OA-UI-013 · монограмма Orbital Apes

21 декабря 2026 · продолжение [OA-FX-003, PR #61](https://github.com/floresOff/Orbital-Apes/pull/61). [Отдельно посмотреть изменения оформления](https://github.com/floresOff/Orbital-Apes/compare/d912e62a924a4258a266cb41098932ed8bf62e17...feature/oa-ui-013).

Владелец передал белую монограмму из OA-Monogram-03. Цель — использовать один оригинал в главном меню, общей навигации и для будущей маркировки кабины. Критерии — точное совпадение исходного файла, правильный силуэт в обоих размерах, прежняя область нажатия и сохранение действующего стиля OA-UI-010.

![Меню](MonogramHome.jpg)

| Космодром | Цех | Полёт |
|---|---|---|
| ![Венец](MonogramCampus.jpg) | ![Сборка](MonogramWorkshop.jpg) | ![Стартовая](MonogramFlight.jpg) |

## Подключение

- Исходный PNG владельца сохранён без преобразования в `Assets/OrbitalApesUI010/Brand/Monogram03.png`. Размер 2048 × 2048, 61 147 байт. SHA-256 исходника и файла в дереве совпадают — `c884e8a5b240742ef29f2d23258b8e9521eeebd6f9374d94a697417ea0f1d4ab`.
- Ссылка в `OrbitalApesUI.asset` изменена только в позиции 0. Ключ `Brand/OrbitalApes` сохранён. Предыдущий исходник набора остаётся на диске для сравнения. Спрайт импортирован в 1024 × 1024, Full Rect, Trilinear, 11 уровней уменьшения. Форма печатного знака в малом размере остаётся читаемой.
- В `InterfaceShell` и `OaControls` используются соответственно квадрат 164 × 164 и 48 × 48 единиц холста. Учитываются прозрачные поля PNG. В обоих случаях установлен `preserveAspect`, белый цвет изображения и `raycastTarget = false`. Команды заголовка и фоновый вид Селены не менялись.
- Область применения — внутриигровой интерфейс. Настройки значка приложения для Windows и изображение на ещё не выпущенном корпусе в эту проверку не входят.

## Проверки

Unity 6000.5.9f1, URP 17.5, Windows на i5-12500H, RTX 4050 Laptop. Снимки Game View 1920 × 1080. На каждом из четырёх экранов проверены фактическая ссылка на спрайт, размеры прямоугольника, цвет и прозрачность для событий. Внутри видимых областей 177 проверок центра кнопок без промахов. Ещё девять контролов расположены за маской прокрутки каталога и исключены из этой выборки.

Целевые наборы Unity Editor. **PlayMode 5/5**. [Результаты по каждому тесту](Checks.json). PlayMode запускался последовательно, с лимитом 10 FPS и отключённым звуком. Длительности ниже взяты из XML. Это время прогонов, без оценки производительности Player. Полный набор проекта и Windows Player в этой итерации не запускались.

| Режим | Фильтр | Прошли | с |
| --- | --- | ---: | ---: |
| PlayMode | Новый знак на шапке, поиск, кнопки и значки ступеней | 3 | 15.522 |
| PlayMode | Кабина, полёт, обзор, сворачивание и возврат | 2 | 13.107 |

После последовательной проверки в редакторе нет новых ошибок или предупреждений. Play Mode остановлен, сцена Aurelis не помечена изменённой.

Визуальная оценка до и после в пределах знака по шкале 1–5. Палитра 4→5, единообразие 4→5, свет и плановость 4→4, силуэт 3→5, ясность функции 4→4, обратная связь кнопок 4→4. Оценка субъективна, в основной интерфейс управления изменения не вносились.

### Основание проверки

- Документы проекта, `AGENTS.md`, `Docs/UI/OrbitalApesDesignSystem.md`, `Docs/UI/FlightReference.md` и исходники цеха, очереди, управления в полёте и оптических приборов.
- Unity skill — `craft-game-floors` (art-direction, game-shell, game-feel, visual-scorecard), `create-ui` (ugui-skill, ui-visual-design, ugui-scrollview-setup), `unity-cli` (common-workflows, integration-advanced). Unity Pipeline — scripts, editor-lifecycle-and-observability, runtime, wait, capture, build-and-compilation, assets-and-files.
- Документация установленного uGUI — UICanvas, HOWTO-UIMultiResolution, script-CanvasScaler, UIBasicLayout, class-RectTransform, EventSystem, InputModules, script-GraphicRaycaster, TextMeshPro/index, class-Canvas, class-CanvasGroup, SupportedEvents, script-ScrollRect и script-RectMask2D. Для фоновых проверок учтены [Application.runInBackground](https://docs.unity3d.com/6000.5/Documentation/ScriptReference/Application-runInBackground.html) и [Time.timeScale](https://docs.unity3d.com/6000.5/Documentation/ScriptReference/Time-timeScale.html).
- При подключении монограммы дополнительно учтены [построение спрайта](https://docs.unity3d.com/6000.5/Documentation/ScriptReference/TextureImporterSettings-spriteMeshType.html) и [сохранение изменённого ассета](https://docs.unity3d.com/6000.5/Documentation/ScriptReference/AssetDatabase.SaveAssetIfDirty.html).
