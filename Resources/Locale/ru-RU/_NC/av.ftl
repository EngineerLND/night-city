# SPDX-FileCopyrightText: 2026 Astro
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

ent-NCAVLifter = подъёмный вентилятор АВи
    .desc = Мощный канальный вентилятор, удерживающий АВи в воздухе.
ent-NCAVLifterDebug = подъёмный вентилятор АВи
    .suffix = DEBUG
    .desc = Отладочный подъёмный вентилятор с автономным питанием.
ent-NCAVPilotConsole = консоль пилота АВи
    .desc = Автономная полётная консоль для управления АВи.
ent-NCAVHolographicProjector = голографический проектор АВи
    .desc = Голографический проектор, позволяющий транслировать информацию на землю прямо с АВи.

nc-av-console-title = Полётная консоль АВи
nc-av-console-mode-flight = ПОЛЁТ
nc-av-console-mode-navigation = НАВИГАЦИЯ
nc-av-console-header = NIGHT CITY AERODYNE // ПОЛЁТНЫЕ ДАННЫЕ
nc-av-console-channel = ШИНА АВИОНИКИ 01
nc-av-console-altitude = МЕЖУРОВНЕВАЯ ВЫСОТА
nc-av-console-altitude-value = { $height } УР.
nc-av-console-vertical-speed = ВЕРТИКАЛЬНАЯ СКОРОСТЬ
nc-av-console-vertical-speed-value = { $speed } УР./С
nc-av-console-lift = ЗАПАС ТЯГИ
nc-av-console-lift-value = { $available } / { $required } кН
nc-av-console-controls = PAGE UP НАБОР // PAGE DOWN СНИЖЕНИЕ
nc-av-console-status-grounded = НА ЗЕМЛЕ
nc-av-console-status-hovering = СТАБИЛЬНОЕ ВИСЕНИЕ
nc-av-console-status-ascending = НАБОР ВЫСОТЫ
nc-av-console-status-descending = СНИЖЕНИЕ
nc-av-console-status-lift-critical = КРИТИЧЕСКАЯ ТЯГА
nc-av-console-status-landing-blocked = ПОСАДКА ЗАБЛОКИРОВАНА
nc-av-console-warning-insufficient-lift = ВНИМАНИЕ // ТЯГА НИЖЕ ВЕСА КОРПУСА
nc-av-console-warning-landing-blocked = ВНИМАНИЕ // ПОВЕРХНОСТЬ ИЛИ ПРЕПЯТСТВИЕ МЕШАЕТ ПОСАДКЕ

nc-av-shutters-denied = Створки этого АВи для вас не открываются.
ent-NCAVHullBase = АВи
    .desc = Аэродин. Боковые створки открываются для его экипажа.
ent-NCAVHullTraumaTeam = АВи Trauma Team
    .desc = { ent-NCAVHullBase.desc }
ent-NCAVHullMilitech = АВи Милитеха
    .desc = { ent-NCAVHullBase.desc }
ent-NCAVHullCivilian = гражданский АВи
    .desc = { ent-NCAVHullBase.desc }
ent-NCAVTraumaTeam = АВи Trauma Team
    .suffix = спавнер
    .desc = Ставит здесь готовый АВи Trauma Team носом туда, куда повёрнут спавнер.
ent-NCAVMilitech = АВи Милитеха
    .suffix = спавнер
    .desc = Ставит здесь готовый АВи Милитеха носом туда, куда повёрнут спавнер.
ent-NCAVCivilian = гражданский АВи
    .suffix = спавнер
    .desc = Ставит здесь готовый гражданский АВи носом туда, куда повёрнут спавнер.

nc-av-console-fuel = ТОПЛИВО
nc-av-console-fans = ПОДЪЁМНЫЕ ВЕНТИЛЯТОРЫ
nc-av-console-avionics = АВИОНИКА
nc-av-console-percent = { $value }%
nc-av-console-fans-value = { $working }/{ $total } · { $value }%
ent-NCAVFuelTank = топливный бак АВи
    .desc = Подъёмные вентиляторы сжигают его CHOOH₂ в полёте. Долейте топливо, чтобы заправиться; пуль бак не любит.

nc-av-cannon-mode-level = Пушка: огонь по своему уровню.
nc-av-cannon-mode-below = Пушка: обзор и огонь по уровню ниже.
nc-av-cannon-mode-above = Пушка: обзор и огонь по уровню выше.
nc-av-cannon-busy = За пушкой уже кто-то сидит.
nc-av-cannon-denied = Пульт стрелка вас не принимает.
nc-av-cannon-hands-full = Освободите руку, чтобы взять управление пушкой.
nc-av-cannon-taken = Вы взяли управление пушкой ({ $ammo } снарядов). Включите боевой режим, чтобы стрелять; используйте управление в руке, чтобы смотреть и бить по уровню ниже или выше.
nc-av-cannon-full = Пушка уже заряжена.
nc-av-cannon-reloaded = Пушка заряжена: { $ammo } снарядов.
nc-av-cannon-empty = Пушка пуста.
nc-av-cannon-too-close = Слишком близко к AV: снаряд попадёт в наш же корпус.
nc-av-cannon-examine = В пушке [color=yellow]{ $ammo }[/color] из { $max } снарядов.
ent-NCAVGunnerConsoleBase = пульт стрелка АВи
    .desc = Управляет 30-мм носовой пушкой АВи. Сядьте и возьмите управление; используйте его в руке, чтобы бить по уровню ниже.
ent-NCAVGunnerConsoleTraumaTeam = { ent-NCAVGunnerConsoleBase }
    .suffix = Trauma Team
    .desc = { ent-NCAVGunnerConsoleBase.desc }
ent-NCAVGunnerConsoleMilitech = { ent-NCAVGunnerConsoleBase }
    .suffix = Милитех
    .desc = { ent-NCAVGunnerConsoleBase.desc }
ent-NCAVCannonControls = управление пушкой
    .desc = Рукоять и спуск носовой пушки АВи. Используйте в руке, чтобы смотреть и целиться в свой уровень, уровень ниже или уровень выше.
ent-NCAVCannonTracer = 30-мм снаряд
ent-NCAVCannonAmmoBox = ящик 30-мм снарядов
    .desc = Полная лента для носовой пушки АВи. Заряжается через пульт стрелка.
ent-NCAVFuelTankEmpty = { ent-NCAVFuelTank }
    .suffix = Пустой
    .desc = { ent-NCAVFuelTank.desc }
ent-NCAVLifterFlatpack = упакованный подъёмный вентилятор АВи
    .desc = Запасной подъёмный вентилятор для АВи. Распакуйте его на свободной клетке кабины.
ent-NCAVFuelTankFlatpack = упакованный топливный бак АВи
    .desc = Пустой запасной топливный бак для АВи. Распакуйте его в кабине и залейте CHOOH₂.
ent-NCAVPilotConsoleFlatpack = упакованная консоль пилота АВи
    .desc = Запасная консоль пилота с бортовым компьютером для АВи.
ent-NCAVGunnerConsoleTraumaTeamFlatpack = упакованный пульт стрелка АВи Trauma Team
    .desc = Запасной пульт стрелка для носовой пушки АВи Trauma Team.
ent-NCAVGunnerConsoleMilitechFlatpack = упакованный пульт стрелка АВи Милитеха
    .desc = Запасной пульт стрелка для носовой пушки АВи Милитеха.

ent-NCAVEmpEmitter = противоАВи ЭМИ-установка
    .desc = Переносной излучатель, выжигающий электронику АВи. Закрепите гаечным ключом, вставьте массивную батарею и включите: установка сама бьёт по любому АВи, пролетающему в радиусе действия.
ent-NCAVEmpBattery = массивная ЭМИ-батарея
    .desc = Тяжёлый блок конденсаторов для противоАВи ЭМИ-установки. Один импульс разряжает его полностью.
ent-NCAVEmpBatterySpent = разряженная ЭМИ-батарея
    .desc = Обгоревший блок конденсаторов, опустошённый ЭМИ-импульсом. Годится только на лом.

nc-av-emp-battery-slot = ЭМИ-батарея
nc-av-emp-battery-whitelist-fail = В установку подходит только массивная ЭМИ-батарея.
nc-av-emp-armed = Установка взведена и следит за небом.
nc-av-emp-disarmed = Установка выключена.
nc-av-emp-not-anchored = Сначала закрепите установку.
nc-av-emp-examine-off = Она [color=gray]выключена[/color].
nc-av-emp-examine-armed = Она [color=lime]взведена[/color]: бьёт по любому АВи в радиусе действия.
nc-av-emp-examine-charging = Она [color=red]заряжает импульс[/color]!
nc-av-emp-examine-no-battery = Она взведена, но [color=orange]без батареи[/color].
nc-av-emp-examine-not-anchored = Чтобы она работала, её нужно закрепить гаечным ключом.
