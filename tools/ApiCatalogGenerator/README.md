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
