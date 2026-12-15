# Windows-клиент: сборка и устройство

Клиент — форк [shadowsocks/shadowsocks-windows](https://github.com/shadowsocks/shadowsocks-windows)
на .NET Framework 4.8. Это WinForms + WPF-приложение, собирается **только под x86**:
32-битная `libsscrypto.dll` лежит в `shadowsocks-csharp/Data/libsscrypto.dll.gz` и распаковывается при старте.

База — коммит `891d971` (тег `4.4.1.0`, 26 июля 2021). Апстрим с тех пор не менялся.

## Требования

| Компонент | Версия | Зачем |
|---|---|---|
| Visual Studio 2019/2022 **или** VS Build Tools | workload «.NET desktop build tools» | MSBuild и WPF-таргеты |
| Targeting pack .NET Framework 4.8 | входит в тот же workload | `TargetFrameworkVersion v4.8` |
| nuget.exe | скачивает скрипт сборки | восстановление `packages.config` |

Без этого набора собрать нельзя: MSBuild из состава .NET Framework не содержит компилятор C# 6+,
а проект использует интерполяцию строк.

Установка Build Tools:

```powershell
winget install Microsoft.VisualStudio.2022.BuildTools --override "--quiet --add Microsoft.VisualStudio.Workload.ManagedDesktopBuildTools --includeRecommended"
```

## Сборка

```powershell
powershell -ExecutionPolicy Bypass -File tools\build-windows.ps1
```

Скрипт:

1. находит MSBuild через `vswhere`, с запасным поиском по каталогам Visual Studio;
2. при необходимости скачивает `nuget.exe` в `tools/bin` и делает `nuget restore`;
3. **чистит `shadowsocks-csharp\bin\x86\Release`** — иначе после изменения списка локализаций
   в пакет попадают устаревшие спутниковые сборки;
4. собирает `Release|x86`;
5. пакует `dist\ss-client-<версия>-win-x86.zip` (exe + папки локализации) и печатает SHA256.

Если в `shadowsocks-csharp/Data/` лежит `ck-client.exe`, он добавляется в пакет.

Флаг `-SkipRestore` пропускает восстановление пакетов, если они уже на месте.

### Исходники для релиза

```powershell
powershell -ExecutionPolicy Bypass -File tools\make-source-release.ps1
```

Скрипт делает `dist\ss-client-<версия>-source.zip` из текущего коммита. Этот архив нужно прикладывать
к релизу вместе с exe — этого требует GPLv3 (раздел 6, Corresponding Source).

## Устройство изменений

| Что | Файл |
|---|---|
| Меню | `shadowsocks-csharp/View/MenuViewController.cs`, метод `LoadMenu` |
| Окно плагинов | `shadowsocks-csharp/View/ConfigForm.cs` и `.Designer.cs` |
| Импорт QR/буфер | `MenuViewController.ImportConfigurationItem_Click` |
| Версия и брендинг | `Properties/AssemblyInfo.cs`, `Controller/Service/UpdateChecker.cs` |
| Строки интерфейса | `Data/i18n.csv`, `Localization/Strings.ru.resx`, `Strings.zh-Hans.resx` |

Главное меню после переработки:

```
● Отключен
  Сценарий настройки (PAC)
  Для всей системы
──────────────
  Серверы                      ›
  Импорт конфигурации (QR / буфер обмена)
──────────────
  Автозагрузка
  Помощь и администрирование   ›
──────────────
  Выход
```

Режимы прокси — плоский список радиокнопок в корне. Всё остальное (журнал, прямой прокси, Online Config,
общий доступ, горячие клавиши, `ss://`, настройки PAC, «О программе») — в подменю
«Помощь и администрирование». Подменю «Обновления» и пункт «Создать шаблон для перевода» удалены.
«Редактировать свои правила» открывает `user-rule.txt` в редакторе по умолчанию, а «О программе»
показывает локальное окно с версией и ссылками на основу и актуальную сборку.

## Плагины

Клиент поддерживает SIP003, поэтому плагин — отдельный процесс рядом с `Shadowsocks.exe`.
В окне серверов поле «Плагин» — выпадающий список:

| Пункт | Что подставляет |
|---|---|
| Нет | пустое значение |
| Cloak (ck-client.exe) | `ck-client.exe` |
| v2ray (v2ray-plugin.exe) | `v2ray-plugin.exe` |
| Xray (xray-plugin.exe) | `xray-plugin.exe` |
| Другой файл… | открывает выбор файла |

При выборе пресета открывается диалог выбора программы с подставленным именем: можно указать свой файл,
а при отмене останется ожидаемое имя. Если файл лежит рядом с `Shadowsocks.exe`, в конфиг пишется только
имя — пакет остаётся переносимым. Поле редактируемое, путь можно ввести вручную.

В конфиг (`plugin`) пишется имя файла или путь, а не подпись пункта списка: выбранный
«Cloak (ck-client.exe)» сохраняется как `ck-client.exe`. Старые значения-подписи исправляются
при открытии окна. Максимальная длина поля увеличена с 256 до 1024 символов.

### Cloak

```bash
git clone https://github.com/cbeuw/Cloak
cd Cloak
GOOS=windows GOARCH=386 go build -trimpath -ldflags "-s -w" -o ck-client.exe ./cmd/ck-client
```

Положить `ck-client.exe` рядом с `Shadowsocks.exe`, выбрать в поле «Плагин» пункт **Cloak** и заполнить
«Опции плагина» (`UID`, `PublicKey`, `ServerName`, `ProxyMethod`, `ProxyBook` и остальные параметры Cloak).

## Локализации

Остались три: английская (`Strings.resx` + колонка `en` в `i18n.csv`), русская (`Strings.ru.resx`, `ru-RU`)
и китайская упрощённая (`Strings.zh-Hans.resx`, `zh-CN`). Файлы `Strings.fr/ja/ko/zh-Hant.resx`
и соответствующие колонки удалены, ссылки в `.csproj` тоже.

Чтобы добавить язык, нужно вернуть `.resx`, добавить колонку в `i18n.csv` и запись
`<EmbeddedResource>` в проект.

## Иконка

```powershell
python tools/make-windows-icon.py <картинка.png>
```

Скрипт делает квадратный RGBA-холст, пишет `shadowsocks.ico` (16/24/32/48/64/128/256)
и `Resources/ssw128.png`.

### Цвета в трее

Заливка иконки больше не зависит от темы Windows: выключено — светло-серый (`255,190,190,190`),
PAC — ярко-салатовый (`255,130,220,70`), для всей системы — ярко-голубой (`255,30,155,255`).
Контраст держится на чёрной обводке, поэтому цвета читаются и на светлой, и на тёмной панели.

## Ограничения

- **Только x86.** Для x64 нужна пересборка `libsscrypto.dll` из
  [shadowsocks/libsscrypto](https://github.com/shadowsocks/libsscrypto).
- Апстрим заморожен с 2021 года: база geosite и набор шифров со временем устареют.
- Проверки обновлений в интерфейсе нет: подменю «Обновления» и автопроверка при запуске удалены.
  Класс `UpdateChecker` остался только источником строки версии.
