# Покрытие каталога API

## Пакеты Uno и Nano

| Пакет | Объявления Uno | Объявления Nano | Записи после объединения перегрузок и профилей |
|---|---:|---:|---:|
| Arduino AVR Boards 1.8.8 | 1 122 | 1 125 | 970 |
| avr-libc 2.0.0, ATmega328P | 1 434 | 1 434 | 1 421 |
| Servo 1.3.0 | 27 | 27 | 26 |
| Stepper 1.1.3 | 8 | 8 | 6 |
| LiquidCrystal 1.0.7 | 55 | 55 | 52 |
| SD 1.3.0 | 41 | 41 | 32 |
| Ethernet 2.0.2 | 103 | 103 | 84 |

Отдельный пакет справочника Arduino содержит 261 ссылку на статьи закреплённой версии. Совпавшие символы получают ссылку на раздел справочника. Сигнатуры продолжают браться из заголовков активной платы.

Числа отражают записи в дереве libclang для активной конфигурации каждой платы. Независимая сверка полноты всех публичных заголовков ещё не проведена. HID для микроконтроллеров с нативным USB в этих профилях недоступен. Контакты A6 и A7 отфильтрованы на Uno как физически недоступные. Перечень входных файлов и повторяемая команда описаны вместе с [генератором](../tools/ApiCatalogGenerator/README.md).

## Ядро ESP32 DevKit

Профиль использует Arduino-ESP32 4.0.0. Это самая свежая версия в стабильном индексе Espressif на 28 ноября 2026 года. Arduino IDE предлагает её после добавления стабильного индекса в менеджер плат. Выбор сделан для `esp32:esp32:esp32` с SDK на основе ESP-IDF 6.1.1. [Стабильный индекс Espressif](https://espressif.github.io/arduino-esp32/package_esp32_index.json).

| Пакет | Извлечённые объявления до устранения повторов между единицами трансляции | Записи каталога |
|---|---:|---:|
| Arduino-ESP32 4.0.0 | 11 188 | 4 697 |

Пакет включает интерфейсы ядра, HAL, WiFi и сеть, Preferences, часы Arduino, LEDC, UART, Wire, SPI, хранилища и библиотеки из [манифеста](../tools/ApiCatalogGenerator/esp32-sources.json). В карточках отмечены проверенные изменения ADC и BLE против 3.3.13. Например, `analogReadMilliVolts` сменил возвращаемый тип на `int32_t`. Профиль классического ESP32 не включает нативный USB и BLE 5.0. Полное сравнение всех объявлений ядра 3.x с 4.0 ещё не проведено. [Руководство Espressif по переходу с 3.x на 4.0](https://docs.espressif.com/projects/arduino-esp32/en/latest/migration_guides/3.x_to_4.0.html).

## Пилот разбора заголовков

Контрольный скетч ESP32 DevKit проверен штатным компилятором Xtensa GCC 15.2.0 из пакета платы Arduino-ESP32 4.0.0. Ту же единицу трансляции разобрал ESP-Clang `esp-21.1.3_20260408` для `xtensa-esp-elf` с `-mcpu=esp32`. Использованы реальные заголовки платы, стандартной библиотеки и ESP-IDF 6.1.1, конфигурация DIO и профиль `esp32:esp32:esp32`. [Ядро Arduino-ESP32 4.0.0](https://github.com/espressif/arduino-esp32/releases/tag/4.0.0), [манифест инструментов ESP-IDF 6.1.1](https://github.com/espressif/esp-idf/blob/v6.1.1/tools/tools.json).

| Заголовки в единице трансляции | Извлечённые объявления и определения макросов | Контрольные имена |
|---|---:|---|
| `Arduino.h`, `esp32-hal-gpio.h` | 138 | `pinMode`, `digitalWrite` |
| `WiFi.h`, `WiFiAP.h`, `WiFiGeneric.h`, `WiFiSTA.h`, `WiFiScan.h`, `WiFiType.h` | 227 | `WiFiClass`, `WiFi`, `WiFiSTAClass::begin`, `WiFiGenericClass::mode` |
| `FreeRTOS.h`, `task.h`, `queue.h` | 402 | `xTaskCreate`, `xTaskCreatePinnedToCore`, `vTaskDelay`, `xQueueCreate`, `xQueueGenericCreate`, `xQueueSend`, `xQueueReceive` |
| `esp_idf_version.h` | 6 | `ESP_IDF_VERSION`, `ESP_IDF_VERSION_MAJOR`, `ESP_IDF_VERSION_MINOR`, `ESP_IDF_VERSION_PATCH` |
| `HardwareSerial.h` | 100 | `HardwareSerial`, `HardwareSerial::begin`, `Serial`, `Serial0` |
| `Wire.h` | 35 | `TwoWire`, `TwoWire::begin`, `Wire` |
| **Всего** | **908** | **Все контрольные имена найдены** |

Количество учитывает повторные объявления по месту в исходном файле и определения макросов в указанных заголовках. Оценка полноты каталога потребует отдельного сравнения с публичным API каждого пакета.

Ошибок разбора ESP32 было 0. Два предупреждения относятся к неиспользуемому при разборе флагу `-mlongcalls` и размеру пустой структуры из транзитивного заголовка `esp_eth_mac_esp.h` в C и C++. `Serial3` и последующие UART выключены проверками `SOC_UART_NUM` для этого чипа. Ветка с `USBSerial` выключена параметром `ARDUINO_USB_CDC_ON_BOOT=0`. `WiFiMulti.h` подключается отдельно и в контрольной единице трансляции отсутствовал.

Архив компилятора и архив библиотек взяты из официального релиза Espressif для Windows x64. Их SHA-256 совпали с манифестом ESP-IDF 6.1.1 и контрольными суммами активов GitHub. Релиз не содержит отдельной подписи для архивов. Windows сообщает `NotSigned` для `clang.exe` и `libclang.dll`, а GitHub показывает тег и коммит без подтверждённой подписи. [Релиз ESP-Clang](https://github.com/espressif/llvm-project/releases/tag/esp-21.1.3_20260408).

На Uno и Nano Arduino CLI 1.6.0 собрал скетч с пакетом `arduino:avr@1.8.8`. Официальный libclang 23.1.6 извлёк соответственно 1 315 и 1 316 записей из проверяемых заголовков, включая `DDRB`, `PORTB`, `ISR`, `TIMER1_COMPA_vect`, `PROGMEM` и `pgm_read_byte`. На Nano также обнаружены `A6` и `A7`. В обоих скетчах libclang сохранил `pilotFlashData` с типом `const uint8_t[2]` и `__vector_11` с сигнатурой `void ()`, полученную из `ISR(TIMER1_COMPA_vect)`. `avr-nm` подтвердил наличие двухбайтового объекта и обработчика в обеих сборках ELF. Диагностика каждого разбора содержала семь предупреждений об атрибуте `__progmem__`, одно об `externally_visible` и 0 ошибок.
