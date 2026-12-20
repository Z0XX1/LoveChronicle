# Сервер календаря LoveChronicle

Здесь находится небольшой HTTP API для Unity-календаря. Данные хранятся в PostgreSQL, а пароль базы и административный ключ остаются только на сервере и не попадают в APK.

## Локальный запуск

1. Скопировать `.env.example` в `.env` и заменить оба секрета.
2. В этой папке выполнить `docker compose up --build -d`.
3. Проверить `http://127.0.0.1:5078/health`.

Unity Scene настроена на `http://127.0.0.1:5078` для проверки в Editor. Телефон не сможет обратиться к компьютеру через `127.0.0.1`: для физического устройства понадобится доступный ему HTTPS-адрес. Перед сборкой APK его нужно указать в `CalendarRoot > CalendarController > Api Base Url`.

## Изменение числа администратором

Пример для PowerShell:

```powershell
$headers = @{ 'X-Admin-Key' = 'ваш-секретный-ключ' }
$body = @{ remainingDays = 300; note = 'Ручная корректировка' } | ConvertTo-Json
Invoke-RestMethod -Method Put -Uri 'http://127.0.0.1:5078/api/v1/admin/calendar/wife' -Headers $headers -ContentType 'application/json' -Body $body
```

Unity забирает новое значение при запуске, возвращении в приложение, после ежедневной отметки и каждые 30 минут. Офлайн-отметки отправляются как идемпотентные события: повторная доставка одного события или вторая отметка за ту же локальную дату не уменьшит число повторно.

## DeviceID и белый список

При первом запуске загрузочный экран отправляет хешированный идентификатор в `POST /api/v1/devices/check`. Сервер создаёт или обновляет запись в `device_registry`, но по умолчанию не блокирует неизвестные устройства.

Посмотреть ожидающие назначения можно запросом:

```sql
SELECT device_id, requested_profile_id, assigned_profile_id, is_enabled, last_seen_at
FROM device_registry
ORDER BY last_seen_at DESC;
```

Назначение устройства любимой:

```powershell
$headers = @{ 'X-Admin-Key' = 'ваш-секретный-ключ' }
$body = @{ profileId = 'wife'; isEnabled = $true; note = 'Телефон любимой' } | ConvertTo-Json
Invoke-RestMethod -Method Put -Uri 'http://127.0.0.1:5078/api/v1/admin/devices/device_ID_ИЗ_БАЗЫ' -Headers $headers -ContentType 'application/json' -Body $body
```

Для своего устройства используется тот же запрос с `profileId = 'admin'`. Когда оба ID назначены и проверены, установите `LOVECHRONICLE_ENFORCE_DEVICE_ACCESS=true`. После этого endpoint синхронизации календаря принимает только включённое устройство, назначенное запрошенному профилю. В загрузочной сцене одновременно включается `Enforce Device Authorization`, чтобы неизвестное устройство не переходило дальше проверки.

## Состояние пасхалок

Все пасхалки хранятся в общей таблице по паре `profile_id + secret_id`. Например, качели используют идентификатор `secretSwing`. Офлайн-открытия отправляются как отдельные события с UUID, поэтому повторная доставка безопасна.

Администратор может явно включить или выключить секрет:

```powershell
$headers = @{ 'X-Admin-Key' = 'ваш-секретный-ключ' }
$body = @{ isUnlocked = $true; note = 'Открыто вручную' } | ConvertTo-Json
Invoke-RestMethod -Method Put -Uri 'http://127.0.0.1:5078/api/v1/admin/secrets/wife/secretSwing' -Headers $headers -ContentType 'application/json' -Body $body
```

При следующей синхронизации клиент применит серверное состояние без обновления APK.

## Размещение на хостинге

- Опубликовать `LoveChronicle.Api` за HTTPS.
- Передать строку подключения PostgreSQL через `LOVECHRONICLE_DB`.
- Задать длинный случайный `LOVECHRONICLE_ADMIN_KEY`.
- Не открывать PostgreSQL напрямую мобильному клиенту или интернету.
- Настроить регулярные резервные копии базы.
