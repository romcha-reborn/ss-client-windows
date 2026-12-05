# Сторонние компоненты и сведения об изменениях

## Происхождение

Этот репозиторий — изменённая версия [shadowsocks/shadowsocks-windows](https://github.com/shadowsocks/shadowsocks-windows).

- исходный коммит: `891d971` (тег `4.4.1.0`, 26 июля 2021);
- изменения внесены в декабре 2026 года;
- характер изменений: ребрендинг, переработка главного меню и окна плагинов, сокращение локализаций;
  подробный перечень — в [CHANGELOG.md](CHANGELOG.md), полный дифф — в
  [`patches/0003-windows-branding-and-ui.patch`](patches/0003-windows-branding-and-ui.patch).

Уведомление об изменениях и дате дано в соответствии с GPLv3, раздел 5(a).

## Лицензия проекта

GNU General Public License, версия 3 — [LICENSE](LICENSE).
Производная работа в целом распространяется под GPLv3 (раздел 5(c)).

## Компоненты, входящие в сборку

| Компонент | Лицензия | Примечание |
|---|---|---|
| GlobalHotKey 1.1.0 | GPLv3 | <https://github.com/kirmir/GlobalHotKey> |
| libsscrypto | GPLv2 | <https://github.com/shadowsocks/libsscrypto>, отдельная DLL, загружается через P/Invoke |
| Privoxy | GPLv2 | <https://www.privoxy.org>, отдельный процесс |
| ReactiveUI, ReactiveUI.WPF, ReactiveUI.Validation, ReactiveUI.Fody, ReactiveUI.Events.WPF | MIT | © .NET Foundation and Contributors |
| Splat | MIT | © .NET Foundation and Contributors |
| DynamicData | MIT | © Roland Pheasant |
| System.Reactive | MIT | © .NET Foundation and Contributors |
| Newtonsoft.Json | MIT | © James Newton-King |
| CommandLineParser | MIT | © Giacomo Stelluti Scala & Contributors |
| Fody, Costura.Fody, Caseless.Fody, Pharmacist.Common | MIT | © Simon Cropp и участники |
| MdXaml | MIT | |
| AvalonEdit | MIT | © AvalonEdit contributors |
| NLog | BSD-3-Clause | © NLog contributors |
| Google.Protobuf | BSD-3-Clause | © Google LLC |
| ZXing.Net | Apache-2.0 | © ZXing.Net contributors |
| WPFLocalizeExtension, XAMLMarkupExtensions | MS-PL | © Bernhard Millauer и участники, см. ниже |

Тексты лицензий пакетов лежат в каталоге `packages/` после `nuget restore` и в самих пакетах на nuget.org.

### О MS-PL

`WPFLocalizeExtension` и `XAMLMarkupExtensions` распространяются под Microsoft Public License.
Free Software Foundation классифицирует MS-PL как несовместимую с GNU GPL
(<https://www.gnu.org/licenses/license-list.html#ms-pl>). Так же устроен и апстрим: эта зависимость
унаследована, а не добавлена в форке. Компоненты используются для локализации пяти WPF-окон;
их можно заменить на встроенный механизм `I18N`, после чего лицензионная картина станет однородной.

## Отсутствие гарантий

Программа распространяется в надежде, что она будет полезной, но БЕЗ КАКИХ-ЛИБО ГАРАНТИЙ, в том числе
без подразумеваемых гарантий ТОВАРНОЙ ПРИГОДНОСТИ или ПРИГОДНОСТИ ДЛЯ КОНКРЕТНОЙ ЦЕЛИ.
Полные условия — в тексте GPLv3, разделы 15–16.
