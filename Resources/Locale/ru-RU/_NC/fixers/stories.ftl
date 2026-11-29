# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

## Сюжетный блок окна фиксера

nc-story-offer-header = Сюжет: {$story} — глава {$number}
nc-story-offer-choice = Выбор: {$choice}

## Сюжетные сообщения

nc-story-chapter-done = {$story}: глава пройдена. За следующим шагом — к фиксеру: {$fixers}.
nc-story-chapter-done-wait = {$story}: глава пройдена. Заляг на дно — тебе дадут знать, когда будет следующий шаг.
nc-story-chapter-ready = {$story}: следующий шаг готов. Фиксер: {$fixers}.
nc-story-chapter-retry = {$story}: не вышло. Глава ещё открыта — пробуй снова.
nc-story-chapter-failed-branch = {$story}: не вышло, и история повернула в другую сторону.
nc-story-ended = {$story}: всё кончено. Эта история для тебя закрыта.
nc-story-completed = {$story}: история завершена.

## Команда ncstory

cmd-ncstory-desc = Показывает или меняет прогресс сюжетов текущего персонажа игрока.
cmd-ncstory-help = Использование: ncstory <игрок> | ncstory <игрок> set <сюжет> <глава> | ncstory <игрок> reset <сюжет> | ncstory <игрок> flag <имя> [off]
cmd-ncstory-error-args = Использование: ncstory <игрок> | set <сюжет> <глава> | reset <сюжет> | flag <имя> [off]
cmd-ncstory-error-no-character = {$username} не играет за персонажа.
cmd-ncstory-error-not-loaded = Сюжеты персонажа {$username} не загружены.
cmd-ncstory-error-failed = Изменение не применено: неизвестный сюжет или глава, либо сюжеты не загружены.
cmd-ncstory-arg-user = <игрок>
cmd-ncstory-arg-story = <сюжет>
cmd-ncstory-arg-chapter = <глава>
