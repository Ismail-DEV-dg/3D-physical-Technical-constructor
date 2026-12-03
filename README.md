<p align="center">
  <img src="assets/branding/logo-horizontal.png" width="460" alt="Circuit Editor">
</p>


# Circuit Editor

Десктопный редактор электрических схем для Arduino Uno, Nano и ESP32 с общим макетом в 2D и 3D, редактором скетчей и учебной симуляцией. Версия **1.0.1**.

[![Лицензия MIT](docs/images/mit-badge.svg)](LICENSE)

[Скачать Circuit Editor 1.0.1](https://github.com/Ismail-DEV-dg/3D-physical-Technical-constructor/releases/tag/v1.0.1) · [Что нового](docs/release-notes.md)

## Галерея

| Заставка при запуске | Два LCD в одном скетче |
| --- | --- |
| [![Северное сияние, звёзды и логотип Circuit Editor](docs/images/startup-aurora.png)](docs/images/startup-aurora.png) | [![Два дисплея с разным текстом и адресами I²C](docs/images/dual-lcd.png)](docs/images/dual-lcd.png) |

| Макет Uno с внешним светодиодом | Условная схема того же проекта |
| --- | --- |
| [![Arduino Uno, резистор и светодиод в макете](docs/images/uno-mockup.jpg)](docs/images/uno-mockup.jpg) | [![Условные обозначения Uno, резистора и светодиода](docs/images/uno-schematic.jpg)](docs/images/uno-schematic.jpg) |

| 3D-вид макета | Конструктор 7400 |
| --- | --- |
| [![Uno, корпуса и перемычки в 3D](docs/images/uno-3d.jpg)](docs/images/uno-3d.jpg) | [![Распиновка и корпус 7400](docs/images/chip-7400.jpg)](docs/images/chip-7400.jpg) |

[Редактор Arduino с подсветкой скетча Blink](docs/images/uno-code.jpg) · [Симуляция Blink](docs/images/uno-running.png) · [Учебные примеры](docs/images/samples-menu.png)

[Разветвитель](docs/images/splitter-outputs.png) · [Редактирование горячих клавиш](docs/images/shortcut-edit.png) · [Встроенное руководство](docs/images/about-guide.png)

## Что умеет

- Монтаж с макетной платой, прямыми или плавными перемычками и 28 штатными компонентами. В фотопалитре есть поиск, а при установке подсвечиваются отверстия под выводы. Разветвитель соединяет 2–8 выходов общей шиной.
- Условная схема с общей электрической моделью и независимым размещением символов.
- ERC, статический DC-расчёт и калькулятор номиналов.
- Редактор скетчей AvalonEdit с автодополнением Uno, Nano и ESP32 DevKit, карточками API, подсказками параметров, сниппетами, поиском и редактированием строк.
- Учебное выполнение скетчей, встроенные сценарии и ручное управление выводами. Скетч может обращаться к нескольким поддерживаемым дисплеям и другим устройствам по их адресу или контактам.
- Мультиметр, осциллограф, логический анализатор и виртуальный Serial.
- Редактор цифровых DIP-микросхем с 12 шаблонами, таблицами, графами и испытательным стендом.
- Монтаж, прокладка перемычек и работа с наложенными проводами в «Макете» и 3D. Контакты подсвечиваются под курсором, а подписи можно перемещать, растягивать и перекрашивать.
- Камера 3D приближает к указателю. Есть вид сверху, спереди и изометрия, измерение расстояний и переключение слоёв.
- Панель быстрого доступа настраивается перетаскиванием. В библиотеке 34 учебных проекта, включая парктроник, часы с временем компьютера и примеры с зуммером.
- Подсказки в строке состояния, раздел «Рабочие сценарии» и переназначаемые сочетания для монтажа, камеры и редактора кода.
- Проекты `.circ`, Undo/Redo, автовосстановление и экспорт PNG, OBJ (3D), SVG, CSV и `.ino`.

## Установка

1. Откройте [страницу версии 1.0.1](https://github.com/Ismail-DEV-dg/3D-physical-Technical-constructor/releases/tag/v1.0.1), скачайте `setup.exe` и пройдите мастер. При отсутствии .NET Desktop Runtime 8 x64 мастер предложит установить его офлайн.
2. Если SmartScreen показывает предупреждение, проверьте источник файла. Для доверенного файла выберите **Подробнее → Выполнить в любом случае**. Установщик приложения не подписан сертификатом.
3. Запустите Circuit Editor и выберите **Справка → Учебные примеры → Uno · мигающий светодиод**. Откройте **Код**, чтобы увидеть `setup()` и `loop()`. Нажмите **Запустить**. Чтобы проверить готовый сценарий отдельно, остановите код и выберите **Макет → Параметры симуляции → Старт схемы**.

Первый проект описан в **Справка → Документация → Первые шаги**. Если вы уже работали с редакторами схем, откройте **Рабочие сценарии**. Для переназначения клавиш дважды щёлкните по текущему сочетанию в **Справка → Горячие клавиши**.

**Переносимый вариант** — `CircuitEditor-win-x64.zip`. Распакуйте архив целиком и откройте `CircuitEditor.App.exe`. Среда .NET входит в архив.

Требуется Windows 10 x64 (1607 или новее) либо Windows 11 x64. Для работы с открытой фотопалитрой и диагностикой рекомендованы экран 1920×1080, 8 ГБ ОЗУ и аппаратное ускорение WPF. Предусмотрите около 500 МБ для распаковки и рабочих файлов.

### Сборка из исходников

Используйте .NET 8 SDK, указанный в [global.json](global.json), и запустите команды из корня решения.

```powershell
dotnet build CircuitEditor.sln
dotnet run --project CircuitEditor.App
```

Команды сборки установщика и ZIP, порядок загрузки в GitHub Releases описаны в [RELEASE.md](RELEASE.md).

## Архитектура

- **App** принимает команды WPF, связывает представления и ViewModel через DI.
- **Core** хранит общую электрическую модель, два размещения, историю и форматы документов.
- **Core** строит netlist, проверяет ERC, рассчитывает DC и формирует секции скетча.
- **Simulation** работает со снимком проекта на виртуальных часах и публикует сигналы для UI.
- **Infrastructure** читает каталоги и выполняет миграции и файловые операции через репозитории.
- **Tests** проверяет эти слои и раскладку настоящего WPF-интерфейса.

[Архитектура и потоки данных](docs/architecture.md)

[![Зависимости пяти проектов](docs/uml/images/00-projects.svg)](docs/uml/generated/00-projects.mmd)

## Диаграммы

| Диаграмма | Что показывает |
| --- | --- |
| [![Зависимости проектов](docs/uml/images/00-projects.png)](docs/uml/generated/00-projects.mmd) | **Зависимости проектов** — связи `ProjectReference` пяти проектов. |
| [![Классы модели проекта](docs/uml/images/01-project-model.png)](docs/uml/generated/01-project-model.mmd) | **Ядро модели** — проект, компоненты, контакты, размещения и электрические узлы. |
| [![Диаграмма последовательности шага симуляции](docs/uml/images/sequence-simulation.png)](docs/uml/sequence-simulation.mmd) | **Шаг симуляции** — от виртуальных часов до снимка состояния для интерфейса. |
| [![Варианты использования редактора](docs/uml/images/use-cases.png)](docs/uml/use-cases.mmd) | **Варианты использования** — действия от монтажа и проверки до симуляции и экспорта. |
| [![Диаграмма состояний сеанса](docs/uml/images/state-simulation.png)](docs/uml/state-simulation.mmd) | **Состояния сеанса** — запуск, пауза, шаг, остановка и ошибка. |
| [![Классы приложения для редактирования 3D](docs/uml/images/3d-app-02.png)](docs/uml/generated/3d-app-02.mmd) | **Редактирование в 3D** — подбор и подсветка контактов, камера, взаимодействие со сценой. |
| [![Последовательность подсветки контакта в 3D](docs/uml/images/sequence-3d-contact.png)](docs/uml/sequence-3d-contact.mmd) | **Контакт в 3D** — выбор видимого гнезда, подсветка и описание вывода. |

<details>
<summary>Состояния симуляции в Mermaid</summary>

```mermaid
stateDiagram-v2
    [*] --> Idle
    state "Остановлен" as Idle
    state "Работает" as Running
    state "Пауза" as Paused
    state "Ошибка сеанса" as Halted
    Idle --> Running: Старт схемы или скетча
    Running --> Paused: Пауза
    Paused --> Paused: Шаг
    Paused --> Running: Продолжить
    Running --> Halted: Диагностика остановки
    Paused --> Halted: Ошибка шага
    Running --> Idle: Стоп
    Paused --> Idle: Стоп
    Halted --> Idle: Сброс
```

</details>

[Полное оглавление, превью и регенерация UML](docs/uml/README.md)

## Стек и структура решения

C# 12, .NET 8, WPF, CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection, AvalonEdit, System.Text.Json и xUnit.

| Путь | Назначение |
| --- | --- |
| [CircuitEditor.App](CircuitEditor.App/CircuitEditor.App.csproj) | WPF, ViewModel, темы и регистрация зависимостей |
| [CircuitEditor.Core](CircuitEditor.Core/CircuitEditor.Core.csproj) | Электрическая модель, проверки, расчёты и анализ скетчей |
| [CircuitEditor.Infrastructure](CircuitEditor.Infrastructure/CircuitEditor.Infrastructure.csproj) | Каталоги, репозитории и миграции |
| [CircuitEditor.Simulation](CircuitEditor.Simulation/CircuitEditor.Simulation.csproj) | События, GPIO, сценарии, поведения и приборы |
| [CircuitEditor.Tests](CircuitEditor.Tests/CircuitEditor.Tests.csproj) | Автоматические проверки |
| [Samples](Samples/index.json) | 34 учебных проекта для всех 28 штатных деталей и макетной платы. В меню доступен поиск по названию урока и детали |
| [tools/UmlGenerator](tools/UmlGenerator/UmlGenerator.csproj) | Отдельный генератор Mermaid по исходникам |

## Тесты

Последняя Release-проверка — **701 из 701 теста**. Сборка завершилась без ошибок и предупреждений.

```powershell
dotnet test CircuitEditor.sln -c Release
```

[Покрытие тестов и проверка диаграмм](docs/testing.md)

## Ограничения

Учебный запуск охватывает только поддерживаемое подмножество Arduino. Аналоговая динамика RC/LC и точное моделирование аппаратных протоколов отсутствуют. В проекте одна breadboard. Конструктор рассчитан на цифровые DIP без C#-скриптов. [Полный список ограничений](docs/limitations.md)

## Документация

- [Руководство для начинающих](docs/user-guide.md) и [каталог из 34 учебных проектов](Samples/index.json)
- [Архитектура](docs/architecture.md), [UML](docs/uml/README.md) и [фирменный стиль](docs/branding.md)
- [Форматы .circ и .chip](docs/file-formats.md)
- [Модель симуляции](docs/simulation-model.md) и [производительность](docs/stage-10-performance.md)
- [Электрические расчёты](docs/stage5.md), [редактор скетчей](docs/code-editor.md) и [конструктор DIP](docs/stage-8-chips.md)
- [Сценарий защиты и вопросы комиссии](docs/defense.md)
- [Подготовка архива](RELEASE.md), [описание релиза 1.0.1](docs/release-notes.md) и [итоговый аудит](docs/stage-10-audit.md)

## Лицензия

Copyright © 2026 Abduselimov Ismail. Проект и оригинальный логотип распространяются по [MIT](LICENSE) · [Лицензии зависимостей](THIRD-PARTY-NOTICES.md)
