# OrbitalApesUI · аудит поставки

## Действующая поставка OA-UI-010-Unity

В [OrbitalApesUI010](../../Assets/OrbitalApesUI010) перенесено 360 спрайтов, включая 23 из OA-UI-010-Icons-Extra, с исходными GUID, у 67 заданы поля растяжения. Шрифты Golos Text и лицензии совпадают с уже подключёнными. Сохраняются настоящие снимки миров, модели из цеха, вращаемый горизонт и 16 ссылок на навигационные маркеры и оправу. [Карта источников](Kit010.json) фиксирует цвета, расположение основных групп и размеры принятых файлов. Игровая сборка использует сериализованные ссылки в OaKit.

## Архив первоначального аудита

Корень всех путей — `Assets/OrbitalApesUI/`. 414 файлов и 450 вложенных .meta. На входе 11 страниц 1920 × 1080, 80 фрагментов, 289 спрайтов, 4 OTF. Layouts.json задаёт слои, размеры, девятисегментные рамки и начертания. Widgets.json задаёт границы блоков. OaUiBuilder.cs — редакторский сборщик uGUI, готовых префабов, UXML и USS нет. Папки Screens, Overlays, Concepts и Widgets содержат эталоны. В игру из Backgrounds входит только отдельный фон меню. SVG с системным стеком шрифтов — ранние концепты. Оформление следует финальным PNG и JSON. Все связи слоёв со спрайтами и размеры PNG проверены при аудите.

Шрифты поставлены с SIL OFL 1.1 для Golos Text и Unbounded. Названия файлов OA500–900 сохраняются. Уведомления Lucide и Feather сохранены с иконками. Для фонов, героя и авторского оформления отдельного договора в папке нет. Они предоставлены владельцем для этой игры, перед внешней дистрибуцией нужно подтвердить цепочку прав. Полные тексты в Licenses.

| Путь и имя | Формат | Байты | Пиксели | Назначение | Экраны | Статус |
|---|---|---:|---|---|---|---|
| Editor/Layouts.json | json | 406955 | — | Сборка макетов | Все | Источник |
| Editor/OaUiBuilder.cs | cs | 9412 | — | Сборка макетов | Все | Источник |
| Editor/Widgets.json | json | 12408 | — | Сборка макетов | Все | Источник |
| Examples/Backgrounds/01-Ascent.jpg | jpg | 140644 | 1920×1080 | Backgrounds | 01 | Эталон |
| Examples/Backgrounds/02-Orbit.jpg | jpg | 480942 | 1920×1080 | Backgrounds | 02 | Эталон |
| Examples/Backgrounds/03-Return.jpg | jpg | 17250 | 960×540 | Backgrounds | 03 | Эталон |
| Examples/Backgrounds/04-Menu.png | png | 1849577 | 1536×864 | Backgrounds | 04 | В игре |
| Examples/Backgrounds/05-Venets.png | png | 2727748 | 1536×864 | Backgrounds | 05 | Эталон |
| Examples/Backgrounds/06-Assembly.png | png | 1902348 | 1536×864 | Backgrounds | 06 | Эталон |
| Examples/Backgrounds/07-Space.jpg | jpg | 348277 | 1920×1080 | Backgrounds | 07 | Эталон |
| Examples/Concepts/01-Flight-RU.png | png | 202035 | 1920×1080 | Concepts | 01 | Эталон |
| Examples/Concepts/01-Flight-RU.svg | svg | 67605 | 1920×1080 | Concepts | 01 | Эталон |
| Examples/Concepts/02-Compact-RU.png | png | 148754 | 1920×1080 | Concepts | 02 | Эталон |
| Examples/Concepts/02-Compact-RU.svg | svg | 61843 | 1920×1080 | Concepts | 02 | Эталон |
| Examples/Concepts/03-Orbit-RU.png | png | 251910 | 1920×1080 | Concepts | 03 | Эталон |
| Examples/Concepts/03-Orbit-RU.svg | svg | 81333 | 1920×1080 | Concepts | 03 | Эталон |
| Examples/Overlays/01-Ascent.png | png | 137794 | 1920×1080 | Overlays | 01 | Эталон |
| Examples/Overlays/02-Orbit.png | png | 138476 | 1920×1080 | Overlays | 02 | Эталон |
| Examples/Overlays/03-Return.png | png | 117731 | 1920×1080 | Overlays | 03 | Эталон |
| Examples/Overlays/04-Menu.png | png | 51491 | 1920×1080 | Overlays | 04 | Эталон |
| Examples/Overlays/05-Venets.png | png | 75501 | 1920×1080 | Overlays | 05 | Эталон |
| Examples/Overlays/06-Assembly.png | png | 179063 | 1920×1080 | Overlays | 06 | Эталон |
| Examples/Overlays/07-Aurelis.png | png | 406948 | 1920×1080 | Overlays | 07 | Эталон |
| Examples/Overlays/08-Elyria.png | png | 466347 | 1920×1080 | Overlays | 08 | Эталон |
| Examples/Overlays/09-Kronos.png | png | 507915 | 1920×1080 | Overlays | 09 | Эталон |
| Examples/Overlays/10-BodyTree.png | png | 457699 | 1920×1080 | Overlays | 10 | Эталон |
| Examples/Overlays/11-MapLayers.png | png | 414514 | 1920×1080 | Overlays | 11 | Эталон |
| Examples/Screens/01-Ascent.png | png | 645684 | 1920×1080 | Screens | 01 | Эталон |
| Examples/Screens/02-Orbit.png | png | 1911967 | 1920×1080 | Screens | 02 | Эталон |
| Examples/Screens/03-Return.png | png | 418384 | 1920×1080 | Screens | 03 | Эталон |
| Examples/Screens/04-Menu.png | png | 3756153 | 1920×1080 | Screens | 04 | Эталон |
| Examples/Screens/05-Venets.png | png | 5416035 | 1920×1080 | Screens | 05 | Эталон |
| Examples/Screens/06-Assembly.png | png | 3123506 | 1920×1080 | Screens | 06 | Эталон |
| Examples/Screens/07-Aurelis.png | png | 1432959 | 1920×1080 | Screens | 07 | Эталон |
| Examples/Screens/08-Elyria.png | png | 1482768 | 1920×1080 | Screens | 08 | Эталон |
| Examples/Screens/09-Kronos.png | png | 1453307 | 1920×1080 | Screens | 09 | Эталон |
| Examples/Screens/10-BodyTree.png | png | 1367512 | 1920×1080 | Screens | 10 | Эталон |
| Examples/Screens/11-MapLayers.png | png | 1433425 | 1920×1080 | Screens | 11 | Эталон |
| Examples/Widgets/01-Ascent/Altimeter.png | png | 10938 | 654×92 | Widgets | 01 | Эталон |
| Examples/Widgets/01-Ascent/Decouple.png | png | 3399 | 332×62 | Widgets | 01 | Эталон |
| Examples/Widgets/01-Ascent/DeltaV.png | png | 3487 | 332×40 | Widgets | 01 | Эталон |
| Examples/Widgets/01-Ascent/FlightClock.png | png | 5663 | 418×64 | Widgets | 01 | Эталон |
| Examples/Widgets/01-Ascent/Navigation.png | png | 49377 | 414×212 | Widgets | 01 | Эталон |
| Examples/Widgets/01-Ascent/Pilot.png | png | 6441 | 256×68 | Widgets | 01 | Эталон |
| Examples/Widgets/01-Ascent/Recovery.png | png | 3013 | 332×48 | Widgets | 01 | Эталон |
| Examples/Widgets/01-Ascent/StageActive.png | png | 11693 | 332×184 | Widgets | 01 | Эталон |
| Examples/Widgets/01-Ascent/StageNext.png | png | 4367 | 332×54 | Widgets | 01 | Эталон |
| Examples/Widgets/01-Ascent/Status.png | png | 3249 | 302×56 | Widgets | 01 | Эталон |
| Examples/Widgets/02-Orbit/Altimeter.png | png | 11635 | 654×92 | Widgets | 02 | Эталон |
| Examples/Widgets/02-Orbit/DeltaV.png | png | 3250 | 332×40 | Widgets | 02 | Эталон |
| Examples/Widgets/02-Orbit/FlightClock.png | png | 5591 | 418×64 | Widgets | 02 | Эталон |
| Examples/Widgets/02-Orbit/Maneuver.png | png | 6790 | 418×76 | Widgets | 02 | Эталон |
| Examples/Widgets/02-Orbit/Navigation.png | png | 47203 | 414×212 | Widgets | 02 | Эталон |
| Examples/Widgets/02-Orbit/OrbitInfo.png | png | 9024 | 302×158 | Widgets | 02 | Эталон |
| Examples/Widgets/02-Orbit/Pilot.png | png | 6851 | 256×68 | Widgets | 02 | Эталон |
| Examples/Widgets/02-Orbit/Recovery.png | png | 3013 | 332×48 | Widgets | 02 | Эталон |
| Examples/Widgets/02-Orbit/StageActive.png | png | 11909 | 332×184 | Widgets | 02 | Эталон |
| Examples/Widgets/02-Orbit/Status.png | png | 3166 | 302×56 | Widgets | 02 | Эталон |
| Examples/Widgets/03-Return/Altimeter.png | png | 10394 | 654×92 | Widgets | 03 | Эталон |
| Examples/Widgets/03-Return/Descent.png | png | 11113 | 332×163 | Widgets | 03 | Эталон |
| Examples/Widgets/03-Return/FlightClock.png | png | 5568 | 418×64 | Widgets | 03 | Эталон |
| Examples/Widgets/03-Return/Navigation.png | png | 46424 | 414×212 | Widgets | 03 | Эталон |
| Examples/Widgets/03-Return/Pilot.png | png | 6511 | 256×68 | Widgets | 03 | Эталон |
| Examples/Widgets/03-Return/Status.png | png | 3101 | 302×56 | Widgets | 03 | Эталон |
| Examples/Widgets/03-Return/TimeLimit.png | png | 4292 | 346×44 | Widgets | 03 | Эталон |
| Examples/Widgets/04-Menu/Continue.png | png | 6963 | 500×104 | Widgets | 04 | Эталон |
| Examples/Widgets/04-Menu/Locale.png | png | 2963 | 228×55 | Widgets | 04 | Эталон |
| Examples/Widgets/04-Menu/Logo.png | png | 11369 | 488×270 | Widgets | 04 | Эталон |
| Examples/Widgets/04-Menu/Menu.png | png | 14134 | 500×274 | Widgets | 04 | Эталон |
| Examples/Widgets/05-Venets/Building.png | png | 10791 | 600×104 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/Hangar.png | png | 2430 | 127×82 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/LocalTime.png | png | 4503 | 342×58 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/MapMenu.png | png | 2886 | 255×60 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/Mission.png | png | 10308 | 386×152 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/MissionControl.png | png | 3785 | 238×82 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/Pad.png | png | 4113 | 262×84 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/Research.png | png | 3192 | 209×82 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/SpaceCenter.png | png | 6686 | 306×68 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/VAB.png | png | 4599 | 360×82 | Widgets | 05 | Эталон |
| Examples/Widgets/05-Venets/View.png | png | 2283 | 182×56 | Widgets | 05 | Эталон |
| Examples/Widgets/06-Assembly/Blueprint.png | png | 5369 | 532×56 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Camera.png | png | 4793 | 460×56 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Centers.png | png | 4343 | 376×62 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Checks.png | png | 6902 | 376×79 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Dimension.png | png | 3450 | 88×858 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Launch.png | png | 5162 | 376×68 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Part1.png | png | 4404 | 326×66 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Part2.png | png | 3813 | 326×66 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Part3.png | png | 3974 | 325×50 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Part4.png | png | 6554 | 357×74 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Part5.png | png | 4323 | 326×66 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Part6.png | png | 4191 | 326×66 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Part7.png | png | 3516 | 325×50 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Parts.png | png | 45007 | 385×812 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Selection.png | png | 4886 | 424×75 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Stage0.png | png | 2223 | 332×49 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Stage1.png | png | 3302 | 318×30 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Stage2.png | png | 9378 | 348×130 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Stages.png | png | 24065 | 376×431 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Stats.png | png | 19577 | 376×305 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Symmetry.png | png | 6164 | 385×103 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/Tools.png | png | 3440 | 62×364 | Widgets | 06 | Эталон |
| Examples/Widgets/06-Assembly/VAB.png | png | 7533 | 385×68 | Widgets | 06 | Эталон |
| Examples/Widgets/07-Aurelis/BodyInfo.png | png | 45254 | 340×559 | Widgets | 07 | Эталон |
| Examples/Widgets/07-Aurelis/Breadcrumb.png | png | 4246 | 326×72 | Widgets | 07 | Эталон |
| Examples/Widgets/07-Aurelis/Exit.png | png | 2874 | 218×62 | Widgets | 07 | Эталон |
| Examples/Widgets/07-Aurelis/Hints.png | png | 6080 | 546×61 | Widgets | 07 | Эталон |
| Examples/Widgets/07-Aurelis/MapView.png | png | 2194 | 286×62 | Widgets | 07 | Эталон |
| Examples/Widgets/07-Aurelis/SystemTime.png | png | 5396 | 345×69 | Widgets | 07 | Эталон |
| Examples/Widgets/07-Aurelis/Zoom.png | png | 4733 | 382×63 | Widgets | 07 | Эталон |
| Examples/Widgets/08-Elyria/BodyInfo.png | png | 32955 | 340×436 | Widgets | 08 | Эталон |
| Examples/Widgets/08-Elyria/Breadcrumb.png | png | 4715 | 366×72 | Widgets | 08 | Эталон |
| Examples/Widgets/09-Kronos/BodyInfo.png | png | 42007 | 340×559 | Widgets | 09 | Эталон |
| Examples/Widgets/09-Kronos/Breadcrumb.png | png | 4695 | 366×72 | Widgets | 09 | Эталон |
| Examples/Widgets/10-BodyTree/BodyTree.png | png | 51625 | 340×772 | Widgets | 10 | Эталон |
| Examples/Widgets/10-BodyTree/Breadcrumb.png | png | 4246 | 326×72 | Widgets | 10 | Эталон |
| Examples/Widgets/11-MapLayers/Breadcrumb.png | png | 4246 | 326×72 | Widgets | 11 | Эталон |
| Examples/Widgets/11-MapLayers/Layers.png | png | 8818 | 340×213 | Widgets | 11 | Эталон |
| Fonts/OA500.otf | otf | 95732 | — | Шрифт | Все | В игре |
| Fonts/OA600.otf | otf | 96328 | — | Шрифт | Все | В игре |
| Fonts/OA700.otf | otf | 96360 | — | Шрифт | Все | В игре |
| Fonts/OA900.otf | otf | 182708 | — | Шрифт | Все | В игре |
| Licenses/golos-text.txt | txt | 4392 | — | Условия поставки | Все | Приложено |
| Licenses/Lucide.txt | txt | 3208 | — | Условия поставки | Все | Приложено |
| Licenses/unbounded.txt | txt | 4390 | — | Условия поставки | Все | Приложено |
| Sprites/Basics/White.png | png | 93 | 8×8 | White | 01, 02, 03, 04, 05, 06, 07, 08, 09, 10, 11 | Резерв |
| Sprites/Bodies/aurelis.png | png | 159460 | 590×590 | Аурелис | 07, 10, 11 | Заменено кадром Unity |
| Sprites/Bodies/cryona.png | png | 121811 | 315×315 | Криона | 10 | Заменено кадром Unity |
| Sprites/Bodies/elyria.png | png | 1076096 | 820×820 | Элирия | 07, 08, 10, 11 | Заменено кадром Unity |
| Sprites/Bodies/entar.png | png | 129406 | 315×315 | Энтар | 09, 10 | Заменено кадром Unity |
| Sprites/Bodies/ignis.png | png | 131095 | 315×315 | Игнис | 07, 10, 11 | Заменено кадром Unity |
| Sprites/Bodies/kronos.png | png | 703338 | 988×988 | Кронос | 07, 09, 10, 11 | Заменено кадром Unity |
| Sprites/Bodies/mira.png | png | 149828 | 315×315 | Мира | 09, 10 | Заменено кадром Unity |
| Sprites/Bodies/nerea.png | png | 130274 | 315×315 | Нерея | 07, 10, 11 | Заменено кадром Unity |
| Sprites/Bodies/nox.png | png | 123678 | 315×315 | Нокс | 07, 10, 11 | Заменено кадром Unity |
| Sprites/Bodies/phobris.png | png | 133496 | 315×315 | Фобрис | 07, 08, 10 | Заменено кадром Unity |
| Sprites/Bodies/pyros.png | png | 140594 | 315×315 | Пирос | 10 | Заменено кадром Unity |
| Sprites/Bodies/rubis.png | png | 139496 | 315×315 | Рубис | 07, 10, 11 | Заменено кадром Unity |
| Sprites/Bodies/selena.png | png | 112083 | 315×315 | Селена | 07, 08, 10 | Заменено кадром Unity |
| Sprites/Bodies/titanor.png | png | 620925 | 650×650 | Титанор | 07, 10, 11 | Заменено кадром Unity |
| Sprites/Bodies/vespera.png | png | 148561 | 315×315 | Веспера | 07, 10, 11 | Заменено кадром Unity |
| Sprites/Brand/OrbitalApes.png | png | 29549 | 1040×456 | OrbitalApes | Набор | Резерв |
| Sprites/Buttons/Primary-167x60-r16.png | png | 2207 | 334×120 | Выбранное здание | 05 | В библиотеке |
| Sprites/Buttons/Primary-240x52-r15.png | png | 2305 | 480×104 | Подготовка к запуску | 06 | В библиотеке |
| Sprites/Buttons/Primary-300x51-r14.png | png | 2564 | 600×102 | Действия · Элирия | 07, 08, 09 | В библиотеке |
| Sprites/Buttons/Primary-332x62-r17.png | png | 3107 | 664×124 | Отделение и запуск | 01 | В библиотеке |
| Sprites/Buttons/Primary-500x104-r23.png | png | 6363 | 1000×208 | Продолжить программу | 04 | В библиотеке |
| Sprites/Buttons/State-Default.png | png | 1871 | 320×104 | State-Default | Набор | В библиотеке |
| Sprites/Buttons/State-Disabled.png | png | 1799 | 320×104 | State-Disabled | Набор | В библиотеке |
| Sprites/Buttons/State-Hover.png | png | 1859 | 320×104 | State-Hover | Набор | В библиотеке |
| Sprites/Buttons/State-Pressed.png | png | 1857 | 320×104 | State-Pressed | Набор | В библиотеке |
| Sprites/Buttons/State-Secondary.png | png | 1819 | 320×104 | State-Secondary | Набор | В библиотеке |
| Sprites/Buttons/State-Selected.png | png | 1804 | 320×104 | State-Selected | Набор | В библиотеке |
| Sprites/Characters/Pilot.png | png | 20941 | 300×300 | Пилот | 01, 02, 03 | В библиотеке |
| Sprites/Controls/46464F-181x6-r3.png | png | 353 | 362×12 | Без тяги | 02 | В библиотеке |
| Sprites/Controls/5757C9-29x29-r9.png | png | 668 | 58×58 | Номер | 01, 02 | В библиотеке |
| Sprites/Controls/Active-46x44-r13.png | png | 1016 | 92×88 | Вид карты | 10, 11 | В библиотеке |
| Sprites/Controls/Active-50x28-r14.png | png | 964 | 100×56 | Слои карты | 11 | В библиотеке |
| Sprites/Controls/Active-67x33-r10.png | png | 893 | 134×66 | SAS | 01, 02 | В библиотеке |
| Sprites/Controls/Cell-164x42-r12.png | png | 1589 | 328×84 | Инструменты сборки | 06 | В библиотеке |
| Sprites/Controls/Cell-167x42-r12.png | png | 1618 | 334×84 | Инструменты сборки | 06 | В библиотеке |
| Sprites/Controls/Cell-29x26-r7.png | png | 564 | 58×52 | Карта и пауза | 05, 06 | В библиотеке |
| Sprites/Controls/Cell-30x30-r8.png | png | 664 | 60×60 | Ступень 0 | 06 | В библиотеке |
| Sprites/Controls/Cell-338x42-r12.png | png | 2183 | 676×84 | Проверка конструкции | 06 | В библиотеке |
| Sprites/Controls/Cell-346x48-r13.png | png | 2397 | 692×96 | Каталог деталей | 06 | В библиотеке |
| Sprites/Controls/Cell-46x46-r15.png | png | 1145 | 92×92 | Космодром «Венец» | 05, 06 | В библиотеке |
| Sprites/Controls/Cell-48x46-r12.png | png | 1022 | 96×92 | Каталог деталей | 06 | В библиотеке |
| Sprites/Controls/Cell-50x50-r13.png | png | 1125 | 100×100 | Деталь 1 | 06 | В библиотеке |
| Sprites/Controls/Cell-76x38-r12.png | png | 1132 | 152×76 | Местное время | 05 | В библиотеке |
| Sprites/Controls/Control-33x33-r10.png | png | 752 | 66×66 | Режим | 01, 02 | В библиотеке |
| Sprites/Controls/Control-34x34-r11.png | png | 800 | 68×68 | Ориентир | 01, 02, 03 | В библиотеке |
| Sprites/Controls/Control-67x33-r10.png | png | 904 | 134×66 | RCS | 01, 02 | В библиотеке |
| Sprites/Controls/Highlight-314x42-r12.png | png | 2085 | 628×84 | Дерево тел | 10 | В библиотеке |
| Sprites/Controls/Highlight-72x72-r18.png | png | 1843 | 144×144 | Выбранное здание | 05 | В библиотеке |
| Sprites/Controls/Key-144x54-r14.png | png | 1824 | 288×108 | Спутники · Элирия | 07, 09 | В библиотеке |
| Sprites/Controls/Key-24x26-r7.png | png | 548 | 48×52 | Действия · Элирия | 07, 08, 09 | В библиотеке |
| Sprites/Controls/Key-28x26-r7.png | png | 556 | 56×52 | Клавиша | 01, 02, 03 | В библиотеке |
| Sprites/Controls/Key-28x28-r8.png | png | 645 | 56×56 | Номер | 01, 02 | В библиотеке |
| Sprites/Controls/Key-29x26-r7.png | png | 556 | 58×52 | Выход из карты | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Controls/Key-32x32-r10.png | png | 742 | 64×64 | Медленнее | 01, 02, 03 | В библиотеке |
| Sprites/Controls/Key-45x45-r15.png | png | 1129 | 90×90 | Время системы | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Controls/Key-56x26-r7.png | png | 666 | 112×52 | Подсказки | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Controls/Object-112x38-r14-71EDD6-1.25.png | png | 2126 | 224×76 | Подпись · Элирия | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Controls/Outline-104x75-r12-B0B0FF-2.png | png | 1748 | 208×150 | Выбранный узел | 06 | В библиотеке |
| Sprites/Controls/Part-357x74-r16-9191FF-1.5.png | png | 4569 | 714×148 | Деталь 4 | 06 | В библиотеке |
| Sprites/Controls/PrimaryKey-28x26-r7.png | png | 586 | 56×52 | Действия · Элирия | 07, 08, 09 | В библиотеке |
| Sprites/Controls/Reference-34x34-r11.png | png | 805 | 68×68 | Ориентир | 01, 02, 03 | В библиотеке |
| Sprites/Controls/Selected-30x30-r8.png | png | 643 | 60×60 | Ступень 2 | 06 | В библиотеке |
| Sprites/Controls/Selected-46x46-r13.png | png | 1056 | 92×92 | Правка | 06 | В библиотеке |
| Sprites/Controls/Selected-48x46-r12.png | png | 1016 | 96×92 | Каталог деталей | 06 | В библиотеке |
| Sprites/Controls/Selected-50x50-r13.png | png | 1127 | 100×100 | Деталь 4 | 06 | В библиотеке |
| Sprites/Controls/Stage-348x130-r16-9191FF-1.5.png | png | 6241 | 696×260 | Ступень 2 | 06 | В библиотеке |
| Sprites/Controls/Switch-Off.png | png | 1506 | 100×56 | Switch-Off | Набор | В библиотеке |
| Sprites/Controls/Switch-On.png | png | 1474 | 100×56 | Switch-On | Набор | В библиотеке |
| Sprites/Controls/Waypoint-360x48-r17-CACBFF-1.5.png | png | 3759 | 720×96 | Цех вертикальной сборки | 05 | В библиотеке |
| Sprites/Icons/Common/ArrowLeft.png | png | 403 | 96×96 | ArrowLeft | 06, 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/ArrowUpFromDot.png | png | 745 | 96×96 | ArrowUpFromDot | 06 | В библиотеке |
| Sprites/Icons/Common/Check.png | png | 429 | 96×96 | Check | 06 | В библиотеке |
| Sprites/Icons/Common/ChevronDown.png | png | 385 | 96×96 | ChevronDown | 04, 05, 06, 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/ChevronLeft.png | png | 362 | 96×96 | ChevronLeft | 06 | В библиотеке |
| Sprites/Icons/Common/ChevronRight-Bold.png | png | 407 | 96×96 | ChevronRight | 04, 05 | В библиотеке |
| Sprites/Icons/Common/ChevronRight.png | png | 366 | 96×96 | ChevronRight | 04, 05, 06, 08, 09 | В библиотеке |
| Sprites/Icons/Common/CircleCheck.png | png | 1891 | 96×96 | CircleCheck | 06 | В библиотеке |
| Sprites/Icons/Common/CircleDashed.png | png | 1447 | 96×96 | CircleDashed | 05 | В библиотеке |
| Sprites/Icons/Common/Copy.png | png | 954 | 96×96 | Copy | 06 | В библиотеке |
| Sprites/Icons/Common/Crosshair.png | png | 1860 | 96×96 | Crosshair | 06, 07, 08, 09 | В библиотеке |
| Sprites/Icons/Common/Cylinder.png | png | 1299 | 96×96 | Cylinder | 06 | В библиотеке |
| Sprites/Icons/Common/Flame.png | png | 1743 | 96×96 | Flame | 06 | В библиотеке |
| Sprites/Icons/Common/FlaskConical.png | png | 1226 | 96×96 | FlaskConical | 05 | В библиотеке |
| Sprites/Icons/Common/FolderOpen.png | png | 1254 | 96×96 | FolderOpen | 04, 06 | В библиотеке |
| Sprites/Icons/Common/Globe.png | png | 2475 | 96×96 | Globe | 04 | В библиотеке |
| Sprites/Icons/Common/Globe2.png | png | 2332 | 96×96 | Globe2 | 06 | В библиотеке |
| Sprites/Icons/Common/GripVertical.png | png | 443 | 96×96 | GripVertical | 06 | В библиотеке |
| Sprites/Icons/Common/House.png | png | 1128 | 96×96 | House | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/Layers.png | png | 1600 | 96×96 | Layers | 11 | В библиотеке |
| Sprites/Icons/Common/LayoutGrid.png | png | 645 | 96×96 | LayoutGrid | 06 | В библиотеке |
| Sprites/Icons/Common/ListTree.png | png | 599 | 96×96 | ListTree | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/LocateFixed.png | png | 1788 | 96×96 | LocateFixed | 07, 08, 09 | В библиотеке |
| Sprites/Icons/Common/LogOut.png | png | 731 | 96×96 | LogOut | 04 | В библиотеке |
| Sprites/Icons/Common/Magnet.png | png | 1612 | 96×96 | Magnet | 06 | В библиотеке |
| Sprites/Icons/Common/Map.png | png | 1005 | 96×96 | Map | 05 | В библиотеке |
| Sprites/Icons/Common/Menu.png | png | 256 | 96×96 | Menu | 05 | В библиотеке |
| Sprites/Icons/Common/Minus.png | png | 198 | 96×96 | Minus | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/Mouse.png | png | 1454 | 96×96 | Mouse | 06, 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/MousePointer2.png | png | 1449 | 96×96 | MousePointer2 | 06, 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/Move.png | png | 797 | 96×96 | Move | 06 | В библиотеке |
| Sprites/Icons/Common/Orbit.png | png | 2243 | 96×96 | Orbit | 05, 06, 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/Pause.png | png | 666 | 96×96 | Pause | 05, 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/Pencil.png | png | 1165 | 96×96 | Pencil | 06 | В библиотеке |
| Sprites/Icons/Common/Plane.png | png | 1874 | 96×96 | Plane | 05 | В библиотеке |
| Sprites/Icons/Common/Play-Bold.png | png | 1103 | 96×96 | Play | 04 | В библиотеке |
| Sprites/Icons/Common/Plus.png | png | 348 | 96×96 | Plus | 04, 06, 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/RadioTower.png | png | 2341 | 96×96 | RadioTower | 05 | В библиотеке |
| Sprites/Icons/Common/Redo2.png | png | 863 | 96×96 | Redo2 | 06 | В библиотеке |
| Sprites/Icons/Common/Rocket.png | png | 2064 | 96×96 | Rocket | 05, 06 | В библиотеке |
| Sprites/Icons/Common/Rotate3D.png | png | 2073 | 96×96 | Rotate3D | 06 | В библиотеке |
| Sprites/Icons/Common/Save.png | png | 993 | 96×96 | Save | 06 | В библиотеке |
| Sprites/Icons/Common/Scan.png | png | 705 | 96×96 | Scan | 06, 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/ScanFace.png | png | 1029 | 96×96 | ScanFace | 06 | В библиотеке |
| Sprites/Icons/Common/Search.png | png | 1494 | 96×96 | Search | 06 | В библиотеке |
| Sprites/Icons/Common/Settings.png | png | 2422 | 96×96 | Settings | 04 | В библиотеке |
| Sprites/Icons/Common/SlidersHorizontal.png | png | 533 | 96×96 | SlidersHorizontal | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Common/Sun.png | png | 1248 | 96×96 | Sun | 05 | В библиотеке |
| Sprites/Icons/Common/Tags.png | png | 1236 | 96×96 | Tags | 05 | В библиотеке |
| Sprites/Icons/Common/Target.png | png | 2745 | 96×96 | Target | 05 | В библиотеке |
| Sprites/Icons/Common/Umbrella.png | png | 1338 | 96×96 | Umbrella | 06 | В библиотеке |
| Sprites/Icons/Common/Undo2.png | png | 853 | 96×96 | Undo2 | 06 | В библиотеке |
| Sprites/Icons/Common/Unplug.png | png | 1170 | 96×96 | Unplug | 06 | В библиотеке |
| Sprites/Icons/Common/UsersRound.png | png | 2039 | 96×96 | UsersRound | 06 | В библиотеке |
| Sprites/Icons/Common/Volume2.png | png | 1353 | 96×96 | Volume2 | 04 | В библиотеке |
| Sprites/Icons/Common/Warehouse.png | png | 1062 | 96×96 | Warehouse | 05 | В библиотеке |
| Sprites/Icons/Common/Wind.png | png | 1007 | 96×96 | Wind | 06 | В библиотеке |
| Sprites/Icons/Common/X.png | png | 499 | 96×96 | X | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Icons/Flight/AntiNormal.png | png | 1135 | 96×96 | AntiNormal | Набор | В библиотеке |
| Sprites/Icons/Flight/Battery.png | png | 447 | 96×96 | Battery | 01, 02, 03 | В библиотеке |
| Sprites/Icons/Flight/Brakes.png | png | 2169 | 96×96 | Brakes | Набор | В библиотеке |
| Sprites/Icons/Flight/Camera.png | png | 1419 | 96×96 | Camera | Набор | В библиотеке |
| Sprites/Icons/Flight/Clock.png | png | 1780 | 96×96 | Clock | 01, 02, 03 | В библиотеке |
| Sprites/Icons/Flight/Decouple.png | png | 384 | 96×96 | Decouple | 01 | В библиотеке |
| Sprites/Icons/Flight/Descend.png | png | 567 | 96×96 | Descend | 03 | В библиотеке |
| Sprites/Icons/Flight/Engine.png | png | 757 | 96×96 | Engine | 01, 02 | В библиотеке |
| Sprites/Icons/Flight/Expand.png | png | 364 | 96×96 | Expand | 01, 02, 03 | В библиотеке |
| Sprites/Icons/Flight/LandingGear.png | png | 1046 | 96×96 | LandingGear | Набор | В библиотеке |
| Sprites/Icons/Flight/Light.png | png | 1373 | 96×96 | Light | Набор | В библиотеке |
| Sprites/Icons/Flight/Lock.png | png | 848 | 96×96 | Lock | Набор | В библиотеке |
| Sprites/Icons/Flight/Maneuver.png | png | 648 | 96×96 | Maneuver | 02 | В библиотеке |
| Sprites/Icons/Flight/Map.png | png | 909 | 96×96 | Map | 01, 02, 03 | В библиотеке |
| Sprites/Icons/Flight/Menu.png | png | 263 | 96×96 | Menu | 01, 02, 03 | В библиотеке |
| Sprites/Icons/Flight/Minus.png | png | 200 | 96×96 | Minus | Набор | В библиотеке |
| Sprites/Icons/Flight/Next.png | png | 366 | 96×96 | Next | 01, 02 | В библиотеке |
| Sprites/Icons/Flight/Normal.png | png | 917 | 96×96 | Normal | Набор | В библиотеке |
| Sprites/Icons/Flight/Orbit.png | png | 2164 | 96×96 | Orbit | 02 | В библиотеке |
| Sprites/Icons/Flight/Parachute.png | png | 2190 | 96×96 | Parachute | 01, 02, 03 | В библиотеке |
| Sprites/Icons/Flight/Parts.png | png | 664 | 96×96 | Parts | Набор | В библиотеке |
| Sprites/Icons/Flight/Pause.png | png | 535 | 96×96 | Pause | Набор | В библиотеке |
| Sprites/Icons/Flight/Plus.png | png | 374 | 96×96 | Plus | Набор | В библиотеке |
| Sprites/Icons/Flight/Prograde.png | png | 1394 | 96×96 | Prograde | Набор | В библиотеке |
| Sprites/Icons/Flight/RadialIn.png | png | 1774 | 96×96 | RadialIn | Набор | В библиотеке |
| Sprites/Icons/Flight/RadialOut.png | png | 1477 | 96×96 | RadialOut | Набор | В библиотеке |
| Sprites/Icons/Flight/Retrograde.png | png | 1530 | 96×96 | Retrograde | Набор | В библиотеке |
| Sprites/Icons/Flight/Rise.png | png | 584 | 96×96 | Rise | 01, 02, 03 | В библиотеке |
| Sprites/Icons/Flight/Science.png | png | 796 | 96×96 | Science | Набор | В библиотеке |
| Sprites/Icons/Flight/SeaLevel.png | png | 879 | 96×96 | SeaLevel | 01, 02, 03 | В библиотеке |
| Sprites/Icons/Flight/Signal.png | png | 1957 | 96×96 | Signal | 01, 02, 03 | В библиотеке |
| Sprites/Icons/Flight/Speed.png | png | 1587 | 96×96 | Speed | Набор | В библиотеке |
| Sprites/Icons/Flight/Target.png | png | 1521 | 96×96 | Target | 01, 02 | В библиотеке |
| Sprites/Icons/Flight/Terrain.png | png | 1245 | 96×96 | Terrain | 01, 02, 03 | В библиотеке |
| Sprites/Markers/AntiNormal.png | png | 2210 | 120×120 | AntiNormal | Набор | В библиотеке |
| Sprites/Markers/Location-Active.png | png | 1500 | 64×160 | Location-Active | Набор | В библиотеке |
| Sprites/Markers/Location-Idle.png | png | 1543 | 64×160 | Location-Idle | Набор | В библиотеке |
| Sprites/Markers/Maneuver.png | png | 1227 | 120×120 | Maneuver | Набор | В библиотеке |
| Sprites/Markers/Normal.png | png | 2013 | 120×120 | Normal | Набор | В библиотеке |
| Sprites/Markers/Prograde.png | png | 3442 | 120×120 | Prograde | Набор | В библиотеке |
| Sprites/Markers/RadialIn.png | png | 3881 | 120×120 | RadialIn | Набор | В библиотеке |
| Sprites/Markers/RadialOut.png | png | 3570 | 120×120 | RadialOut | Набор | В библиотеке |
| Sprites/Markers/Retrograde.png | png | 3253 | 120×120 | Retrograde | Набор | В библиотеке |
| Sprites/Markers/Target.png | png | 3434 | 120×120 | Target | Набор | В библиотеке |
| Sprites/Meters/46464F-6.2x6-r1.png | png | 156 | 12×12 | Сегмент 19 | 01 | Резерв |
| Sprites/Meters/46464F-6x9-r1.5.png | png | 164 | 12×18 | Ячейка 13 | 01, 02 | Резерв |
| Sprites/Meters/46464F-8x4-r1.png | png | 141 | 16×8 | Шаг | 01, 02, 03 | Резерв |
| Sprites/Meters/9191FF-6.2x6-r1.png | png | 153 | 12×12 | Сегмент 1 | 01 | Резерв |
| Sprites/Meters/9191FF-8x4-r1.png | png | 142 | 16×8 | Шаг | 01, 02, 03 | Резерв |
| Sprites/Meters/A6A6FF-4x17-r1.png | png | 153 | 8×34 | Пауза | 01, 02, 03 | Резерв |
| Sprites/Meters/Fuel-Fill.png | png | 973 | 636×36 | Fuel-Fill | Набор | Резерв |
| Sprites/Meters/Fuel-Mask.png | png | 993 | 636×36 | Fuel-Mask | Набор | Резерв |
| Sprites/Meters/Fuel-Track.png | png | 961 | 636×36 | Fuel-Track | Набор | Резерв |
| Sprites/Meters/Primary-6x8-r1.png | png | 147 | 12×16 | Ступень 2 | 06 | Резерв |
| Sprites/Meters/Primary-6x9-r1.5.png | png | 170 | 12×18 | Ячейка 1 | 01, 02 | Резерв |
| Sprites/Meters/Stage-Fill.png | png | 3304 | 680×32 | Stage-Fill | Набор | Резерв |
| Sprites/Meters/Stage-Mask.png | png | 2670 | 680×32 | Stage-Mask | Набор | Резерв |
| Sprites/Meters/Stage-Track.png | png | 3181 | 680×32 | Stage-Track | Набор | Резерв |
| Sprites/Meters/Throttle-Fill.png | png | 1402 | 724×24 | Throttle-Fill | Набор | Резерв |
| Sprites/Meters/Throttle-Mask.png | png | 1231 | 724×24 | Throttle-Mask | Набор | Резерв |
| Sprites/Meters/Throttle-Track.png | png | 1450 | 724×24 | Throttle-Track | Набор | Резерв |
| Sprites/Meters/Time-Fill.png | png | 701 | 212×16 | Time-Fill | Набор | Резерв |
| Sprites/Meters/Time-Mask.png | png | 599 | 212×16 | Time-Mask | Набор | Резерв |
| Sprites/Meters/Time-Track.png | png | 730 | 212×16 | Time-Track | Набор | Резерв |
| Sprites/Navball/Base.png | png | 35329 | 552×552 | Base | 01, 02, 03 | В библиотеке |
| Sprites/Navball/Complete-Ascent.png | png | 192902 | 552×552 | Complete-Ascent | Набор | Резерв |
| Sprites/Navball/Complete-Level.png | png | 166975 | 552×552 | Complete-Level | Набор | Резерв |
| Sprites/Navball/Complete-Vertical.png | png | 186020 | 552×552 | Complete-Vertical | Набор | Резерв |
| Sprites/Navball/Glass.png | png | 36558 | 552×552 | Glass | 01, 02, 03 | В библиотеке |
| Sprites/Navball/Grid-Ascent.png | png | 34503 | 552×552 | Grid-Ascent | 01 | Резерв |
| Sprites/Navball/Grid-Level.png | png | 27292 | 552×552 | Grid-Level | 02 | Резерв |
| Sprites/Navball/Grid-Vertical.png | png | 33690 | 552×552 | Grid-Vertical | 03 | Резерв |
| Sprites/Navball/Horizon-Ascent.png | png | 24451 | 552×552 | Horizon-Ascent | 01 | Резерв |
| Sprites/Navball/Horizon-Level.png | png | 15221 | 552×552 | Horizon-Level | 02 | Резерв |
| Sprites/Navball/Horizon-Vertical.png | png | 20676 | 552×552 | Horizon-Vertical | 03 | Резерв |
| Sprites/Navball/Pitch-Ascent.png | png | 9074 | 552×552 | Pitch-Ascent | 01 | Резерв |
| Sprites/Navball/Pitch-Level.png | png | 1992 | 552×552 | Pitch-Level | 02 | Резерв |
| Sprites/Navball/Pitch-Vertical.png | png | 9218 | 552×552 | Pitch-Vertical | 03 | Резерв |
| Sprites/Navball/Pointer.png | png | 1456 | 552×552 | Pointer | 01, 02, 03 | В библиотеке |
| Sprites/Navball/Prograde.png | png | 4215 | 552×552 | Prograde | 01, 02 | Резерв |
| Sprites/Navball/Reticle.png | png | 3951 | 552×552 | Reticle | 01, 02, 03 | В библиотеке |
| Sprites/Navball/Ticks.png | png | 7073 | 552×552 | Ticks | 01, 02, 03 | В библиотеке |
| Sprites/Navball/Trim.png | png | 10851 | 552×552 | Trim | 01, 02, 03 | В библиотеке |
| Sprites/Orbits/07-Aurelis-01.png | png | 5060 | 322×195 | Орбита · Игнис | 07, 10, 11 | Резерв |
| Sprites/Orbits/07-Aurelis-02.png | png | 7577 | 485×267 | Орбита · Веспера | 07, 10, 11 | Резерв |
| Sprites/Orbits/07-Aurelis-03.png | png | 11751 | 665×354 | Орбита · Элирия | 07, 10, 11 | Резерв |
| Sprites/Orbits/07-Aurelis-04.png | png | 11464 | 665×354 | Орбита · Элирия | 07, 10, 11 | Резерв |
| Sprites/Orbits/07-Aurelis-05.png | png | 945 | 49×115 | Орбита · Элирия | 07, 10, 11 | Резерв |
| Sprites/Orbits/07-Aurelis-06.png | png | 14027 | 833×458 | Орбита · Рубис | 07, 10, 11 | Резерв |
| Sprites/Orbits/07-Aurelis-07.png | png | 16846 | 1003×527 | Орбита · Титанор | 07, 10, 11 | Резерв |
| Sprites/Orbits/07-Aurelis-08.png | png | 19951 | 1170×600 | Орбита · Кронос | 07, 10, 11 | Резерв |
| Sprites/Orbits/07-Aurelis-09.png | png | 23714 | 1334×715 | Орбита · Нерея | 07, 10, 11 | Резерв |
| Sprites/Orbits/07-Aurelis-10.png | png | 22604 | 1495×584 | Орбита · Нокс | 07, 10, 11 | Резерв |
| Sprites/Orbits/08-Elyria-01.png | png | 13385 | 671×456 | Орбита · Фобрис | 08 | Резерв |
| Sprites/Orbits/08-Elyria-02.png | png | 28295 | 1321×778 | Орбита · Селена | 08 | Резерв |
| Sprites/Orbits/08-Elyria-03.png | png | 27647 | 1321×778 | Орбита · Селена | 08 | Резерв |
| Sprites/Orbits/08-Elyria-04.png | png | 2890 | 203×247 | Орбита · Селена | 08 | Резерв |
| Sprites/Orbits/09-Kronos-01.png | png | 14451 | 779×463 | Орбита · Энтар | 09 | Резерв |
| Sprites/Orbits/09-Kronos-02.png | png | 29098 | 1398×844 | Орбита · Мира | 09 | Резерв |
| Sprites/Panels/Panel-127x48-r17-747481-1.png | png | 2543 | 254×96 | Ангар | 05 | Резерв |
| Sprites/Panels/Panel-182x56-r17-747481-1.png | png | 3044 | 364×112 | Вид космодрома | 05 | Резерв |
| Sprites/Panels/Panel-209x48-r17-747481-1.png | png | 3029 | 418×96 | Научный центр | 05 | Резерв |
| Sprites/Panels/Panel-218x62-r20-717180-1.png | png | 3807 | 436×124 | Выход из карты | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Panels/Panel-228x55-r18-747481-1.png | png | 3406 | 456×110 | Язык и звук | 04 | В библиотеке |
| Sprites/Panels/Panel-238x48-r17-747481-1.png | png | 3161 | 476×96 | Центр управления | 05 | Резерв |
| Sprites/Panels/Panel-255x60-r19-747481-1.png | png | 3919 | 510×120 | Карта и пауза | 05 | Резерв |
| Sprites/Panels/Panel-256x68-r34-747481-1.png | png | 5645 | 512×136 | Миссия / Пилот | 01, 02, 03 | В библиотеке |
| Sprites/Panels/Panel-257x58-r15-B0B0FF-1.png | png | 3399 | 514×116 | Выбранный узел | 06 | Резерв |
| Sprites/Panels/Panel-262x48-r17-747481-1.png | png | 3315 | 524×96 | Стартовая площадка | 05 | Резерв |
| Sprites/Panels/Panel-286x62-r20-717180-1.png | png | 4193 | 572×124 | Вид карты | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Panels/Panel-302x158-r18-747481-1.png | png | 7128 | 604×316 | Прогноз орбиты | 02 | В библиотеке |
| Sprites/Panels/Panel-302x56-r18-747481-1.png | png | 3912 | 604×112 | Системы / Карта и меню | 01, 02, 03 | В библиотеке |
| Sprites/Panels/Panel-306x68-r23-747481-1.png | png | 4861 | 612×136 | Космодром «Венец» | 05 | Резерв |
| Sprites/Panels/Panel-326x72-Dock-r32-717180-1.png | png | 4349 | 652×144 | Навигация | 07, 10, 11 | В библиотеке |
| Sprites/Panels/Panel-332x163-r20-747481-1.png | png | 8047 | 664×326 | Спуск капсулы | 03 | Резерв |
| Sprites/Panels/Panel-332x184-r20-9191FF-1.5.png | png | 8698 | 664×368 | Активная ступень | 01, 02 | В библиотеке |
| Sprites/Panels/Panel-332x40-r13-747481-1.png | png | 2927 | 664×80 | Суммарный запас | 01, 02 | В библиотеке |
| Sprites/Panels/Panel-332x48-r15-747481-1.png | png | 3494 | 664×96 | Ступени / Возврат | 01, 02 | В библиотеке |
| Sprites/Panels/Panel-332x54-r15-747481-1.png | png | 3701 | 664×108 | Следующая ступень | 01 | В библиотеке |
| Sprites/Panels/Panel-340x213-r24-717180-1.png | png | 10028 | 680×426 | Слои карты | 11 | В библиотеке |
| Sprites/Panels/Panel-340x436-r24-717180-1.png | png | 17191 | 680×872 | Карточка · Селена | 08 | В библиотеке |
| Sprites/Panels/Panel-340x559-r24-717180-1.png | png | 21098 | 680×1118 | Карточка · Элирия | 07, 09 | В библиотеке |
| Sprites/Panels/Panel-340x772-r24-717180-1.png | png | 27916 | 680×1544 | Дерево тел | 10 | В библиотеке |
| Sprites/Panels/Panel-342x58-r22-747481-1.png | png | 4557 | 684×116 | Местное время | 05 | Резерв |
| Sprites/Panels/Panel-345x69-r22-717180-1.png | png | 4916 | 690×138 | Время системы | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Panels/Panel-346x44-r15-747481-1.png | png | 3353 | 692×88 | Ограничение времени | 03 | Резерв |
| Sprites/Panels/Panel-366x72-Dock-r32-717180-1.png | png | 4585 | 732×144 | Навигация | 08, 09 | В библиотеке |
| Sprites/Panels/Panel-376x305-r23-747481-1.png | png | 13702 | 752×610 | Проверка конструкции | 06 | Резерв |
| Sprites/Panels/Panel-376x431-r24-747481-1.png | png | 18388 | 752×862 | Порядок ступеней | 06 | Резерв |
| Sprites/Panels/Panel-376x62-r19-747481-1.png | png | 4651 | 752×124 | Отображение центров | 06 | Резерв |
| Sprites/Panels/Panel-376x68-r21-747481-1.png | png | 5100 | 752×136 | Подготовка к запуску | 06 | Резерв |
| Sprites/Panels/Panel-376x79-r20-747481-1.png | png | 5380 | 752×158 | Допуск к старту | 06 | Резерв |
| Sprites/Panels/Panel-382x63-r20-717180-1.png | png | 4756 | 764×126 | Масштаб | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Panels/Panel-385x103-r23-747481-1.png | png | 6517 | 770×206 | Инструменты сборки | 06 | Резерв |
| Sprites/Panels/Panel-385x68-r23-747481-1.png | png | 5283 | 770×136 | Цех вертикальной сборки | 06 | Резерв |
| Sprites/Panels/Panel-385x812-r24-747481-1.png | png | 31211 | 770×1624 | Каталог деталей | 06 | Резерв |
| Sprites/Panels/Panel-386x152-r23-747481-1.png | png | 8351 | 772×304 | Миссия | 05 | Резерв |
| Sprites/Panels/Panel-414x212-r28-747481-1.png | png | 11486 | 828×424 | Пилотирование | 01, 02, 03 | В библиотеке |
| Sprites/Panels/Panel-418x64-r32-747481-1.png | png | 6343 | 836×128 | Время / Часы полёта | 01, 02, 03 | В библиотеке |
| Sprites/Panels/Panel-418x76-r19-747481-1.png | png | 5391 | 836×152 | Орбитальный манёвр | 02 | В библиотеке |
| Sprites/Panels/Panel-460x56-r18-747481-1.png | png | 4671 | 920×112 | Управление камерой | 06 | Резерв |
| Sprites/Panels/Panel-500x274-r24-747481-1.png | png | 15567 | 1000×548 | Меню программы | 04 | В библиотеке |
| Sprites/Panels/Panel-532x56-r18-747481-1.png | png | 4911 | 1064×112 | Чертёж | 06 | Резерв |
| Sprites/Panels/Panel-546x61-r20-717180-1.png | png | 5489 | 1092×122 | Подсказки | 07, 08, 09, 10, 11 | В библиотеке |
| Sprites/Panels/Panel-600x104-r24-747481-1.png | png | 8730 | 1200×208 | Выбранное здание | 05 | Резерв |
| Sprites/Panels/Panel-62x364-r19-747481-1.png | png | 5724 | 124×728 | Правка | 06 | Резерв |
| Sprites/Panels/Panel-654x92-Dock-r34-747481-1.png | png | 7685 | 1308×184 | Высотомер  /  Элирия | 01, 02, 03 | В библиотеке |
| Sprites/Panels/Panel-88x40-r12-747481-1.png | png | 1727 | 176×80 | Габарит аппарата | 06 | Резерв |
| Sprites/Rings/71EDD6-4.2x4.2-r2.1.png | png | 192 | 8×8 | Орбита · Элирия | 07, 08, 10, 11 | Резерв |
| Sprites/Rings/71EDD6-5.8x5.8-r2.9.png | png | 227 | 12×12 | Орбита · Элирия | 07, 08, 10, 11 | Резерв |
| Sprites/Rings/71EDD6-7.4x7.4-r3.7.png | png | 286 | 15×15 | Орбита · Элирия | 07, 08, 10, 11 | Резерв |
| Sprites/Rings/FAFAFF-10x10-r5.png | png | 307 | 20×20 | Выбранный узел | 06 | Резерв |
| Sprites/Rings/FAFAFF-14x14-r7.png | png | 429 | 28×28 | Центр управления | 05 | Резерв |
| Sprites/Rings/FAFAFF-20x20-r10.png | png | 567 | 40×40 | Слои карты | 11 | Резерв |
| Sprites/Rings/Key-40x40-r20.png | png | 1300 | 80×80 | Пауза | 01, 02, 03 | Резерв |
| Sprites/Rings/Outline-108x108-r54-71EDD6-1.8.png | png | 6124 | 216×216 | Тело · Селена | 08 | Резерв |
| Sprites/Rings/Outline-118x118-r59-347879-1.png | png | 6374 | 236×236 | Тело · Селена | 08 | Резерв |
| Sprites/Rings/Outline-70x70-r35-71EDD6-1.8.png | png | 3746 | 140×140 | Тело · Элирия | 07, 10, 11 | Резерв |
| Sprites/Rings/Outline-80x80-r40-347879-1.png | png | 4098 | 160×160 | Тело · Элирия | 07, 10, 11 | Резерв |
| Sprites/Rings/Panel-8x8-r4.png | png | 286 | 16×16 | Центр управления | 05 | Резерв |
| Sprites/Rings/Selected-8x8-r4.png | png | 291 | 16×16 | Цех вертикальной сборки | 05 | Резерв |
