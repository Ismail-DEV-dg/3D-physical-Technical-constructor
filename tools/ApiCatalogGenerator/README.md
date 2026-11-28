# Генератор каталога API

Утилита .NET 8 для Windows x64 читает публичные объявления через C API libclang. Для каждого профиля она использует флаги реальной платы. Сохраняет только справочные данные о символах, типах, параметрах и местах объявлений. Репозиторий приложения загружает готовые gzip-пакеты. Утилита и libclang работают отдельно от приложения.

## Пакеты Uno и Nano

- Arduino CLI 1.6.0 с изолированными настройками. Папки данных, загрузок и пользовательских библиотек должны находиться рядом с файлом конфигурации под именами data, downloads и user.
- LLVM/Clang 23.1.6 для Windows x64. Передайте путь к bin/libclang.dll и lib/clang/23. Установка в PATH не требуется.
- arduino:avr@1.8.8, Servo@1.3.0, Stepper@1.1.3, LiquidCrystal@1.0.7, SD@1.3.0, Ethernet@2.0.2. Arduino CLI должен сохранить исходные архивы в каталоге загрузок.

```powershell
$work = Join-Path $env:TEMP 'CircuitEditor-work/editor'
$parameters = @{
    WorkDirectory = $work
    ClangLibrary = Join-Path $work 'llvm/bin/libclang.dll'
    ClangResources = Join-Path $work 'llvm/lib/clang/23'
    ArduinoCli = Join-Path $work 'arduino-cli/arduino-cli.exe'
    CliConfig = Join-Path $work 'arduino-cli/arduino-cli.yaml'
    OutputDirectory = 'CircuitEditor.Infrastructure/Data/ApiCatalog'
}
./tools/ApiCatalogGenerator/Generate-Avr.ps1 @parameters
```

Скрипт сверяет архивы с avr-sources.json и получает конфигурацию Uno и Nano через базу команд компиляции. Любая ошибка разбора прерывает сборку пакета. Повторная генерация из тех же исходников и манифеста воспроизводит байты пакета. При смене версии обновите SHA-256, ссылки на заголовки, дату манифеста, тесты и [отчёт покрытия](../../docs/api-catalog-coverage.md).

## ESP32 DevKit и дополнительные библиотеки

Возьмите ядро Arduino-ESP32, SDK DevKit и штатный Xtensa GCC из [индекса платы Espressif](https://espressif.github.io/arduino-esp32/package_esp32_index.json). Версии и хеши указаны в `esp32-sources.json`. Из официального [релиза ESP-Clang](https://github.com/espressif/llvm-project/releases/tag/esp-21.1.3_20260408) для Windows x64 нужны `bin/libclang.dll` с соседними DLL и папка `lib/clang/21`. Передайте скрипту абсолютные пути к распакованным инструментам и архивам, а также папку вывода. Режимы `Core`, `FreeRTOS` и `Sdk` собираются отдельно.

Для сторонних библиотек распакуйте закреплённые архивы из Arduino Library Manager в отдельную папку и сохраните ZIP рядом. В `library-sources.json` перечислены заголовки, версии, архивы, источники, лицензии и зависимости. `Generate-Libraries.ps1` получает профиль AVR из `catalog-headers/arduino-avr.json` и профиль ESP32 из `esp32-catalog-Core/input.json` во временной папке генерации. Сводка по каждому запуску записывается в `library-catalog/results.json`. Проверьте результаты всех профилей перед обновлением пакетов.

Ядро и FreeRTOS размещаются в `CircuitEditor.Infrastructure/Data/ApiCatalog`. Дополнительные пакеты из [Packs](Packs) включаются по отдельности. После генерации обновите SHA-256 этих файлов в [манифесте приложения](../../CircuitEditor.Infrastructure/Data/optional-api-packs.json). Архив справочника Arduino обрабатывает `Generate-Reference.ps1`. Закреплённый снимок и ожидаемый SHA-256 указаны в скрипте.
