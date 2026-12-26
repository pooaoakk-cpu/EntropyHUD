<p align="center"><img src="assets/EntropyHUD-logo.png" width="96" alt="Entropy HUD logo"></p>
<h1 align="center">Entropy HUD</h1>
<p align="center"><b>A cosmic-horror combat log overlay for EVE Online</b></p>

## Screenshots / Скриншоты

**Expanded HUD / Большой HUD** — three separate damage feeds and pinned critical hits.

![Expanded HUD with three lanes](screenshots/expanded-demo.png)

**Compact HUD / Малый HUD** — one feed, space-saving layout.

![Compact HUD](screenshots/compact-demo.png)

Both screenshots were rendered from synthetic example events; no private gameplay data is included. / Оба скриншота сделаны на вымышленных событиях, без личных боевых данных.
## Download / Скачать

Windows 10/11, .NET Framework 4.x. Download the ZIP from **Releases**, extract it, and open **Entropy HUD.exe**. No installation or API account required. The executable is unsigned; verify the SHA-256 checksum in the release before running it.

Windows 10/11, .NET Framework 4.x. Скачайте ZIP из **Releases**, распакуйте и запустите **Entropy HUD.exe**. Установка и вход в аккаунт не нужны. EXE не подписан цифровой подписью; перед запуском сверяйте контрольную сумму SHA-256.

## Features / Возможности

* Three independent combat lanes: drones, ship damage dealt, damage received; compact one-lane mode.
* Three separate history scrollbars, last 20 events per lane, and a one-click return to the newest events.
* Critical-hit pinning (4 seconds for drones, 15 seconds for ship damage).
* Capacitor neutralization indicator, separate miss counters, combat timer and archive of the last three completed fights.
* Local text export; draggable, resizable, always-on-top window. Layout saved on close.
* Russian interface; supports recognized Russian and English combat-log formats. Other formats are not guaranteed.

## Возможности на русском

Entropy HUD — компактный боевой оверлей для EVE Online с мрачным космическим оформлением. Показывает события из журнала игры в реальном времени, не перекрывая основное окно.

* Три независимые ленты: урон дронов, нанесённый кораблём урон и полученный урон; есть компактный режим.
* Критические попадания выделяются отдельно: четыре секунды для дронов, пятнадцать для остальных.
* Прокрутка истории каждой ленты; кнопка возврата к свежим событиям.
* Таймер боя, счётчики промахов, предупреждения о нейтрализации накопителя.
* Архив последних трёх боёв с экспортом в текстовый файл.
* Локальная обработка журналов, без авторизации в EVE, телеметрии или передачи данных. Программа не управляет игровым клиентом.
* Размер окна и расположение можно менять. Они сохраняются при закрытии.

Поддерживаются распознаваемые русские и английские форматы боевого журнала. Индикатор нейтрализации показывает снятые гигаджоули, а не оставшийся запас энергии.
## Privacy / Конфиденциальность

The application only reads recent local EVE game logs from the current user's Documents/EVE/logs/Gamelogs folder. No telemetry, online service, account credentials, network requests, injection into the game, or game automation. Reports and layout are saved only locally. No live shield, armor, or capacitor balance is inferred.

## Build from source

On Windows, run Build.ps1 with the .NET Framework compiler installed. The script compiles a standalone WinForms executable with embedded artwork, then runs synthetic parser checks. Use PowerShell from the project directory:

    powershell -File .\Build.ps1

## Credits

Entropy HUD is an unofficial, free, noncommercial fan tool. It is not endorsed by CCP Games. Game imagery belongs to CCP hf.; see THIRD-PARTY-NOTICES.md. No third-party artwork is included under a blanket open-source license.