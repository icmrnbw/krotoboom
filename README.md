# Кротобум (Krotoboom)

Пошаговая артиллерия для телефона в духе Worms: две команды кротов, 39 видов оружия и инструментов, земля и постройки, которые честно рушатся по законам физики. Оформление: мрачный комикс.

- Движок: Unity 6000.3.30f1 (Unity 6.3 LTS), 2D URP, IL2CPP, Burst
- Платформа: Android 8.0 и новее, ARM64, альбомная ориентация, пакет `com.krotoboom.game`
- Режимы: кампания из 16 дней, свободный бой на любой из 16 местностей против компьютера или вдвоём на одном телефоне
- Банда игрока: монеты за бои, звания, имена и шапки трёх красных кротов; всё лежит только на телефоне, шапки меняют только вид (`Core/Gang.cs`, `Game/Gang.cs`, `Game/Menu.Gang.cs`)
- Интернет не нужен, данные не собираются

## Где что лежит

| Папка | Что там |
|---|---|
| `Assets/Scripts/Core` | Правила игры без единого класса Unity: мир, оружие, жидкости (кислота, нефть) и пена, крюк-кошка и хождение по её тросу, бочки под ударом дубины, опасности мест, карты кампании, компьютерный противник, киборг, движения и разговоры кротов. Шаг мира 1/60 с |
| `Assets/Scripts/Game` | Всё, что видно и слышно: блоки и земля, кроты, эффекты, погода и ночь, интерфейс, меню, звук. `BlockPhysics` водит блоки в Box2D |
| `Assets/Resources` | Рисунки, звуки, шрифт, шейдеры. Рисунки и звуки сделаны скриптами из `Tools`, руками их не правят |
| `Assets/Icon` | Значок игры и заставка |
| `Assets/Editor` | Настройки проекта, сборка, правила импорта |
| `Assets/Tests` | Проверки правил (EditMode) и игры целиком (PlayMode) |
| `Tools/art`, `Tools/audio` | Скрипты, которые рисуют картинки и пишут музыку и звуки |

## Сборка

    unity run . -- -nographics -buildTarget Android -executeMethod Krotoboom.EditorTools.BuildScript.BuildAndroidApk

`BuildAndroidBundle` делает `.aab` для Google Play, `BuildAndroidBoth` оба файла сразу, `BuildLinux` версию для компьютера, собранную как телефонная (для неё добавьте на время пакеты `com.unity.sdk.linux-x86_64` и `com.unity.toolchain.linux-x86_64-linux` 1.1.1). С ключом `-force-vulkan` она рисует тем же способом, что телефоны; на машине без видеокарты нужны ещё `-force-device-index 0` и пакет `mesa-vulkan-drivers`.
Куда сложить: переменная `KROTO_OUTPUT`. Подпись: `KROTO_KEYSTORE`, `KROTO_KEYSTORE_PASS`, `KROTO_KEY_ALIAS`, `KROTO_KEY_PASS` (без них ключ отладочный).
Версия и её номер стоят в `Assets/Editor/ProjectSetup.cs`; номер (`VersionCode`) растёт с каждой сборкой, которая куда-то уходит.

## Проверки

    unity test . --mode EditMode                                     # правила, оружие, физика, жидкости, все 16 дней; компьютер доигрывает каждый день до конца
    unity test . --mode PlayMode --filter Krotoboom.Tests.MatchSmokeTest   # короткий бой в настоящей игре, прощание павших, пожар ждёт хода, плакаты падают со стен, цифры урона не налезают друг на друга, после содомёта в лапах снова оружие
    unity test . --mode PlayMode --filter Krotoboom.Tests.FingersTest      # пальцы на сенсорном экране: ходьба с прыжком, щипок, рогатка, неподвижный прицел, удар по врагу на каждой местности, киборг в два нажатия, значок ящика у края экрана, крюк и дорога по его тросу, удар дубиной по бочке, касания куда попало
    unity test . --mode PlayMode --filter Krotoboom.Tests.PaceTests        # на слабом телефоне картинка становится чуть проще, на сильном остаётся полной

- `KROTO_DAYS=1+2+3` и фильтр `Krotoboom.Tests.CampaignTest`: компьютер проходит эти дни за обе команды в настоящей игре, от заставки до итогов; в отчёте скорость по частям кадра; `KROTO_CRATE=1` присылает в первом же раунде ящик с киборгом.
- `KROTO_SHOTS=<папка> KROTO_SCENES=<сцены>` и фильтр `Krotoboom.Tests.PictureTest`: снимки экранов. Сцены через запятую: `menu, start, aim, boom, sky, weapons, ui, days, page, shapes, new, late, night, bye, strike, edges, wet, high, nuke, iron, talk, hook, paws, bat, posters, numbers, postcards, store, gang`; у многих есть уточнение после двоеточия, например `wet:oil5+oil11` или `shapes:1920x1440`; для сцены `store` размер задаёт `KROTO_SIZE` (например, `1920x1440`), картинки для магазина доделывает `Tools/art/store.py`, картинки дней `Tools/art/panels.py`.
- Сцена `nuke:f<день>` пишет фильм о взрыве самой большой бомбы, а `Tools/art/flashes.py` проверяет, что в нём не больше трёх вспышек в секунду: так безопасно для людей со светочувствительной эпилепсией.
- `KROTO_FIGHTS=<боёв>` (ещё `KROTO_WHO`, `KROTO_FROM`, `KROTO_CRATE`) и фильтр `DaysTests.HowHardADayIs`: насколько труден каждый день для новичка и для опытного игрока, и что меняет ящик с киборгом.
- `KROTO_FIRST=<попыток>` (ещё `KROTO_NERVE` от 0 до 2) и фильтр `DaysTests.WhatItsFirstTurnCosts`: сколько здоровья отнимает первый ход компьютера в свободном бою.

## Онлайн-службы

В `Assets/LiveOps`, `Assets/PlayerAuthentication` и `Assets/PlayerSave` лежит заготовка для служб Unity (вход, удалённые настройки, облачные сохранения). Игра ею не пользуется, поэтому она выключена и не попадает в сборку.
Чтобы включить: вернуть в `Packages/manifest.json` пакеты `com.unity.services.authentication` 3.9.1, `com.unity.remote-config` 4.3.1, `com.unity.services.cloudsave` 3.4.2 и добавить символ `KROTO_ONLINE` в настройках проекта. Разрешение на интернет тогда надо вернуть в `ProjectSetup.cs` (`AndroidTouches.NoInternet`).

## Чужое в игре

- Шрифт Rubik, © The Rubik Project Authors, SIL Open Font License 1.1 (`Assets/Resources/Fonts/OFL-Rubik.txt`)
- Инструменты музыки: звуковой банк FluidR3 GM, © Frank Wen, лицензия MIT

Всё остальное (рисунки, звуки, мелодии, код) сделано для этой игры.
