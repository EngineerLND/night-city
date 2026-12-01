# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

## Сюжетный блок окна фиксера

nc-story-offer-header = Сюжет: {$story} — глава {$number}
nc-story-offer-choice = Выбор: {$choice}

## Сюжетные сообщения

nc-story-chapter-done = {$story}: глава пройдена. За следующим шагом — к фиксеру: {$fixers}. Где его искать — в окне задания.
nc-story-chapter-done-wait = {$story}: глава пройдена. Заляг на дно — сколько ждать, видно в окне задания.
nc-story-chapter-ready = {$story}: следующий шаг готов. Фиксер: {$fixers}.
nc-story-chapter-retry = {$story}: не вышло. Глава ещё открыта — где пробовать снова, видно в окне задания.
nc-story-chapter-failed-branch = {$story}: не вышло, и история повернула в другую сторону.
nc-story-ended = {$story}: всё кончено. Эта история для тебя закрыта.
nc-story-completed = {$story}: история завершена.

## Команда ncstory

cmd-ncstory-desc = Показывает или меняет прогресс сюжетов в этом раунде у команды, в которой текущий персонаж игрока.
cmd-ncstory-help = Использование: ncstory <игрок> | ncstory <игрок> set <сюжет> <глава> | ncstory <игрок> reset <сюжет> | ncstory <игрок> flag <имя> [off]
cmd-ncstory-error-args = Использование: ncstory <игрок> | set <сюжет> <глава> | reset <сюжет> | flag <имя> [off]
cmd-ncstory-error-no-character = {$username} не играет за персонажа.
cmd-ncstory-error-not-loaded = Сюжеты персонажа {$username} не загружены.
cmd-ncstory-error-failed = Изменение не применено: неизвестный сюжет или глава, либо персонаж не в команде этого сюжета в этом раунде.
cmd-ncstory-arg-user = <игрок>
cmd-ncstory-arg-story = <сюжет>
cmd-ncstory-arg-chapter = <глава>

## Журнал сюжета в окне задания

nc-story-journal-story = Сюжет: {$story}
nc-story-journal-chapter = Глава {$number}: {$title}
nc-story-journal-chapter-untitled = Глава {$number}
nc-story-journal-working = Выполняй взятое задание — подробности ниже.
nc-story-journal-waiting = Заляг на дно. Следующий шаг ещё не готов — тебе дадут знать.
nc-story-journal-wait-time = Следующий шаг примерно через {$time}
nc-story-journal-call = Держи телефон под рукой: фиксер вот-вот позвонит со следующим делом.
nc-story-journal-call-busy = Фиксер позвонит со следующим делом, когда закончишь текущее.
nc-story-journal-meeting = Встреться с фиксером {$fixer}: {$place}.
nc-story-journal-choice = С тобой хотят поговорить несколько человек. Выслушай их и реши, как действовать дальше:
nc-story-journal-choice-option = • {$fixer}: {$place}.
nc-story-journal-busy = Сначала закончи текущий заказ или забери за него оплату.
nc-story-journal-off-duty = Эта история продолжится, только пока ты работаешь в {$employer}.
nc-story-journal-off-duty-unknown = той же организации
nc-story-journal-place = {$district}, {$building}, этаж {$floor}
nc-story-journal-place-unknown = где-то в городе

## Сюжетные сцены

nc-story-scene-title = Разговор
nc-story-scene-take = Взяться за дело
nc-story-scene-later = Не сейчас
nc-story-scene-next = Далее ▶
nc-story-scene-close = Закрыть
nc-story-scene-progress = {$line}/{$lines}
