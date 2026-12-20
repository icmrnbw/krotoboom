# Кротобум (Krotoboom)

Мобильная пошаговая артиллерия в духе Worms: команды кротов, разрушаемая карта, много взрывов.

- Движок: Unity 6000.3.30f1 (Unity 6.3 LTS), 2D URP
- Платформа: Android (первая), пакет `com.krotoboom.game`
- Сборки: Unity Build Automation (облако)

## Настройки Android

`Assets/Editor/ProjectSetup.cs` выставляет пакет, IL2CPP, ARM64, minSdk 26 и альбомную ориентацию.
Запуск без окна: `unity run . -- -nographics -executeMethod Krotoboom.EditorTools.ProjectSetup.ConfigureAndroid -buildTarget Android`
