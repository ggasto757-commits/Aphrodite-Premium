# Aphrodite Premium 2.0 — Windows x64

Русскоязычная Windows-утилита с тёмным интерфейсом. GitHub Actions или `BUILD_WINDOWS.bat` собирает **один автономный EXE** и встраивает в него Intel PresentMon. На компьютере друга .NET и отдельная установка PresentMon не нужны.

## Получить EXE через GitHub
1. Создай репозиторий и загрузи все файлы проекта.
2. Открой **Actions** → **Build Aphrodite Premium portable EXE** → **Run workflow**.
3. После завершения скачай artifact `AphroditePremium-Windows-x64`.
4. Внутри будет `AphroditePremium.exe`. Его можно отправлять в Telegram как файл.
5. Для GitHub Release создай и отправь тег, например `v2.0.0`; workflow прикрепит EXE к релизу.

## Локальная сборка
На компьютере разработчика (только для сборки) нужны Windows и .NET 8 SDK. Запусти `BUILD_WINDOWS.bat`. На ПК конечного пользователя SDK не требуется.

## Что умеет
- CPU/RAM и свободное место системного диска — WMI/Windows.
- GPU engine utilization — если драйвер публикует стандартные GPU Performance Counters.
- Ping до 1.1.1.1 (это не ping до игрового сервера).
- FPS через встроенный Intel PresentMon: выбери EXE игры, запусти игру; FPS отображается после появления строк кадров в CSV.
- Выбор и завершение отмеченных пользовательских процессов; системные процессы исключены из списка-кандидатов.
- Очистка временных файлов, DNS cache, корзины.
- Game Boost: сохраняет текущий power plan GUID, включает Windows High Performance power plan и задаёт GameBar Auto Game Mode preference.
- Выбор EXE игры задаёт Windows per-app GPU preference `GpuPreference=2` (High performance), если система поддерживает настройку.
- Попытка восстановления предыдущего power plan и резервной копии GPU/GameBar настроек.

## Важные ограничения
- FPS зависит от игры, GPU, драйвера и способа презентации кадров. PresentMon может не видеть FPS в некоторых защищённых/особых режимах; тогда показывается N/A.
- GPU counters доступны не на всех драйверах.
- Ping измеряется до Cloudflare DNS 1.1.1.1, а не до сервера игры.
- High Performance увеличивает энергопотребление и нагрев; на некоторых системах не даёт прироста FPS.
- Программа не отключает Defender, Windows Update или критические службы.
- Закрытие приложения может привести к потере несохранённых данных.
- Настройки Windows/реестра могут быть ограничены политиками устройства.
- EXE не подписан сертификатом Authenticode, поэтому SmartScreen может показать предупреждение.

## PresentMon
PresentMon — отдельный open-source компонент Intel GameTechDev. Его бинарник скачивается из официального GitHub Release во время сборки и встраивается в EXE как ресурс. См. https://github.com/GameTechDev/PresentMon
