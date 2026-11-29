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

## Тестовый сюжет: Тихий шард

nc-story-quiet-shard-name = Тихий шард
nc-story-quiet-shard-desc = Джей хочет знать, что прячут Валентинос. И не она одна.
nc-story-quiet-shard-chapter-scout = Глава: Глаза на улице
nc-story-quiet-shard-chapter-shard = Глава: Шард
nc-story-quiet-shard-chapter-truce = Глава: Дар мира
nc-story-quiet-shard-chapter-launder = Глава: Чистые руки

nc-story-quiet-shard-scout = Глаза на улице
nc-story-quiet-shard-scout-desc = Джей: «Валентинос что-то двигают, и никто не знает что. Пройдись по их земле, три точки, посмотри и уходи. Без стрельбы — мне нужно, чтобы они были спокойны».
nc-story-quiet-shard-for-jay = Шард для Джей
nc-story-quiet-shard-for-jay-desc = Джей: «То, что ты видел, сходится. Свои книги они держат на терминале у себя. Взломай его и принеси мне шард. Этот шард купит нам перемирие».
nc-story-quiet-shard-for-insider = Шард для Инсайдера
nc-story-quiet-shard-for-insider-desc = Инсайдер: «Слышал, Джей послала тебя за шардом Валентинос. Я плачу больше и спрашиваю меньше. Принеси его мне — Джей знать не обязательно».
nc-story-quiet-shard-choice-jay = сделать, как просит Джей
nc-story-quiet-shard-choice-insider = продать шард Инсайдеру
nc-story-quiet-shard-truce = Дар мира
nc-story-quiet-shard-truce-desc = Джей: «Шард открыл дверь. Теперь отнеси мой подарок Валентинос и держи руки на виду. Одно неверное движение — и никакого перемирия».
nc-story-quiet-shard-launder = Чистые руки
nc-story-quiet-shard-launder-desc = Вэнс: «Деньги Инсайдера слишком горячие, чтобы лежать у тебя на счёте. Прогони их через мою подставную фирму, пока никто не спросил, откуда они».

nc-story-quiet-shard-ending-truce = Тихий шард: Валентинос приняли подарок Джей. На улице тихо — пока что, и благодаря тебе.
nc-story-quiet-shard-ending-war = Тихий шард: переговоры сорвались. Перемирия с Валентинос не будет.
nc-story-quiet-shard-ending-insider = Тихий шард: деньги чистые, Инсайдер доволен. Джей пока не знает. Пока.
nc-story-quiet-shard-ending-broke = Тихий шард: деньги так и не отмылись. Выплата Инсайдера пропала, а с ней и история.
