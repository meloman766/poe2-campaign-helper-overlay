# CampaignHelperOverlay — PoE2

[![release](https://img.shields.io/github/v/release/meloman766/poe2-campaign-helper-overlay?label=release)](https://github.com/meloman766/poe2-campaign-helper-overlay/releases/latest)
[![downloads](https://img.shields.io/github/downloads/meloman766/poe2-campaign-helper-overlay/total?label=downloads)](https://github.com/meloman766/poe2-campaign-helper-overlay/releases)
[![platform](https://img.shields.io/badge/platform-Windows%2010%2F11-blue)](#)

## ➡ [Скачать последнюю версию](https://github.com/meloman766/poe2-campaign-helper-overlay/releases/latest) ⬅

Архив `CampaignHelperOverlay-vX.Y.Z-win-x64.zip`: распаковать и запустить `CampaignHelperOverlay.exe`. .NET ставить не нужно.

Самостоятельный оверлей для Path of Exile 2: **бонусы актов 1–4**, **острова акта 4**, **уровень персонажа относительно локации**, **счётчик смертей** и **кнопка regex** для поиска у вендора.

Запускается одним `.exe`. **Память игры не читается вообще** — всё берётся из `Client.txt`:

| Что | Откуда в логе |
|---|---|
| зона и её уровень | `Generating level 46 area "G4_3_1"` |
| уровень персонажа | `: Solo_TestB (Disciple of Varashta) is now level 51` |
| смерти | `: Solo_TestB has been slain.` |
| бонусы | `: <ник> has received +10% to [Resistances|Cold Resistance].` |
| острова акта 4 | id зоны из того же `Generating level` |

## Скриншоты

Окно бонусов и панель островов акта 4:

![Окно бонусов](docs/screenshots/window.png)
![Острова](docs/screenshots/islands.png)

Настройки (ПКМ по иконке в трее или `Ctrl+Alt+S`):

![Настройки](docs/screenshots/settings.png)
## Запуск

1. Скачать архив из релиза, распаковать в любую папку.
2. Запустить `CampaignHelperOverlay.exe` (игру можно запускать в любом порядке).
2. Оверлей сам найдёт `Client.txt` рядом с игрой или в типовых папках Steam.
3. `Ctrl+Alt+H` — показать/скрыть, `Ctrl+Alt+Q` — закрыть. В трее меню: показать/скрыть, скопировать regex, выход. Крестик `x` есть и в самом окне, рядом со скрепкой.

## Окно

```
Бонусы - Акт 2                              [_] [pin]
1/4  всего 9/20
                          Уровень: 28 (-4)
                            смерти: 20   [regex]
────────────────────────────────────────────────────
[x] +2 WSP Keth
[ ] +1 слот чарма + выбор Valley of the Titans
...
[сброс акта]
```

- Галочки ставятся сами из лога; вручную можно ставить и снимать.
- Локация и босс — в тултипе при наведении.
- `Уровень: 28 (-4)` — персонаж на 4 уровня ниже локации: от `-3` и выше зелёный, `-4` оранжевый, от `-5` красный.
- `pin` — закрепление: остаются активны только прищепка и `regex`, окно не двигается.
- `_` — свернуть окно до заголовка.

В акте 4 справа появляется панель островов:

```
Острова 3/8                      [_]
1. [x] Kedge Bay
2. [x] Whakapanu Island
...
```

Отметка ставится при входе на остров. В интерлюдиях панель скрывается, а вместо списка бонусов выводится `(В 1.0 интерлюдии не будет)`.

## Настройки

Правый клик по иконке в трее -> «Настройки» (или `Ctrl+Alt+S`). Там всё то же, что было в окне настроек плагина:

- показывать кнопку regex, что писать в строке (бонус / локация / босс);
- шрифт окна и FPS;
- путь к `Client.txt`;
- галочки классов, редкостей, модификаторов, spirit (любой или порог), резистов, скорости бега, уровней;
- лимит символов, OR/AND, свой текст;
- кнопка «Обновить смерти (/deaths)».

Изменения применяются сразу, файл `config\settings.json` перезаписывается сам.

## Кнопка regex

Собирает строку поиска из настроек (классы, редкости, модификаторы, spirit, резисты, скорость бега, уровни), копирует в буфер, шлёт `Ctrl+F` и печатает её в поле поиска вендора или стеша. Генератор — порт вендорской страницы [poe2.re](https://github.com/veiset/poe2.re).

## Файлы

```
config\settings.json                     настройки и прогресс
config\logs\campaignhelperoverlay.log    диагностика
config\crash.log                         если приложение упало
```

## Сборка

```
dotnet build -c Release
dotnet publish -c Release -o dist        # single-file exe, self-contained
dotnet run --project tests\RegexChecks.csproj -c Release   # проверки
```

## Нагрузка

Оверлей ограничен 30 кадрами в секунду (`Fps` в `config\settings.json`, 10–144). На 30 fps он занимает около **2,5% одного ядра** и ~175 МБ памяти. Поиск лога при закрытой игре — раз в 2 секунды, а не каждый кадр.

## Ограничения

- Только акты 1–4; интерлюдии не отслеживаются.
- Состояние берётся из лога, поэтому «в игре или в меню» оверлей не различает — он просто висит поверх.
- Ввод (Ctrl+F и печать) — синтетический, через `SendInput`; это единственное взаимодействие с системой, к памяти игры отношения не имеет.
