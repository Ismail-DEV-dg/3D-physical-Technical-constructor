# Покрытие каталога API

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
