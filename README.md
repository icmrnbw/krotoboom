# Кротобум (Krotoboom)

Пошаговая артиллерия для телефона в духе Worms: две команды кротов, 36 видов оружия и инструментов, земля и постройки, которые честно рушатся по законам физики. Оформление: мрачный комикс.

- Движок: Unity 6000.3.30f1 (Unity 6.3 LTS), 2D URP, IL2CPP, Burst
- Платформа: Android 8.0 и новее, ARM64, альбомная ориентация, пакет `com.krotoboom.game`
- Режимы: кампания из 15 дней, свободный бой на любой из 15 местностей против компьютера или вдвоём на одном телефоне
- Интернет не нужен, данные не собираются

## Где что лежит

| Папка | Что там |
|---|---|
| `Assets/Scripts/Core` | Правила игры без единого класса Unity: мир, оружие, кислота и пена, опасности мест, карты кампании, компьютерный противник, движения кротов. Шаг мира 1/60 с |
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

    unity test . --mode EditMode                                     # правила, оружие, физика, все 15 дней; компьютер доигрывает каждый день до конца
    unity test . --mode PlayMode --filter Krotoboom.Tests.MatchSmokeTest   # короткий бой в настоящей игре, прощание павших, пожар ждёт хода, плакаты падают со стен, цифры урона не налезают друг на друга, после содомёта в лапах снова оружие
    unity test . --mode PlayMode --filter Krotoboom.Tests.FingersTest      # пальцы на сенсорном экране: ходьба с прыжком, щипок, рогатка, неподвижный прицел, удар по врагу на каждой местности, касания куда попало
    unity test . --mode PlayMode --filter Krotoboom.Tests.PaceTests        # на слабом телефоне картинка становится чуть проще, на сильном остаётся полной

- `KROTO_DAYS=1+2+3` и фильтр `Krotoboom.Tests.CampaignTest`: компьютер проходит эти дни за обе команды в настоящей игре, от заставки до итогов; в отчёте скорость по частям кадра.
- `KROTO_SHOTS=<папка> KROTO_SCENES=<сцены>` и фильтр `Krotoboom.Tests.PictureTest`: снимки экранов. Сцены: `menu, start, aim, boom, sky, weapons, ui, days, page, shapes, new, late, night, bye, strike, posters, numbers, postcards, store`; для сцены `store` размер задаёт `KROTO_SIZE` (например, `1920x1440`), картинки для магазина доделывает `Tools/art/store.py`.

## Онлайн-службы

В `Assets/LiveOps`, `Assets/PlayerAuthentication` и `Assets/PlayerSave` лежит заготовка для служб Unity (вход, удалённые настройки, облачные сохранения). Игра ею не пользуется, поэтому она выключена и не попадает в сборку.
Чтобы включить: вернуть в `Packages/manifest.json` пакеты `com.unity.services.authentication` 3.9.1, `com.unity.remote-config` 4.3.1, `com.unity.services.cloudsave` 3.4.2 и добавить символ `KROTO_ONLINE` в настройках проекта. Разрешение на интернет тогда надо вернуть в `ProjectSetup.cs` (`AndroidTouches.NoInternet`).

## Чужое в игре

- Шрифт Rubik, © The Rubik Project Authors, SIL Open Font License 1.1 (`Assets/Resources/Fonts/OFL-Rubik.txt`)
- Инструменты музыки: звуковой банк FluidR3 GM, © Frank Wen, лицензия MIT

Всё остальное (рисунки, звуки, мелодии, код) сделано для этой игры.
