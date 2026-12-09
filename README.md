# DoH Configurator

Slayer NSK. Программа для Windows: проверка обходных DNS и включение DNS-over-HTTPS в браузере или в системе.

## Скачать

[DoHConfigurator.exe](https://github.com/SlayerSS/DoH-Configurator/releases/latest/download/DoHConfigurator.exe) — версия 1.0.

Файл в репозитории: [DoHConfigurator.exe](./DoHConfigurator.exe)

## Возможности

- Свои списки DNS для Gemini, NotebookLM, ChatGPT, Claude, Grok, Copilot, Perplexity, DeepSeek, Mistral, Midjourney, Suno, Discord, YouTube и Instagram. Свой сервис добавляется отдельно.
- Проверка по слоям: порты, ответ DNS, TLS и открытие сайта. На рабочей карточке виден регион прокси. Проверку и поиск можно остановить.
- Поиск по встроенному списку обходных DNS. Рабочие адреса добавляются в список выбранного сервиса.
- Применение к Chrome, Edge и Яндекс.Браузеру через политики реестра.
- Применение к Windows. В этом режиме политики браузеров снимаются, чтобы не спорить с системным DNS.
- Для Opera достаточно скопировать адрес DoH: своей политики у него нет.

## Требования

- Windows 10 или 11. Системный DoH включается на Windows 11.
- .NET Framework 4.8
- Права администратора только при применении и сбросе DNS

## Сборка

```bat
msbuild DoHConfigurator.csproj /p:Configuration=Release
```

Готовый файл: `bin\Release\DoHConfigurator.exe`
