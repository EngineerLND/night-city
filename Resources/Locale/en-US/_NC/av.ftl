# SPDX-FileCopyrightText: 2026 Astro
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

ent-NCAVLifter = AV lift fan
    .desc = A high-output ducted fan that keeps an AV in the air.
ent-NCAVLifterDebug = AV lift fan
    .suffix = DEBUG
    .desc = A debug lift fan with unlimited local power.
ent-NCAVPilotConsole = AV pilot console
    .desc = An autonomous flight console for piloting an AV.

nc-av-console-title = AV Flight Console
nc-av-console-mode-flight = FLIGHT
nc-av-console-mode-navigation = NAV
nc-av-console-header = NIGHT CITY AERODYNE // FLIGHT DATA
nc-av-console-channel = AVIONICS BUS 01
nc-av-console-altitude = INTERLEVEL ALT
nc-av-console-altitude-value = { $height } LVL
nc-av-console-vertical-speed = VERTICAL RATE
nc-av-console-vertical-speed-value = { $speed } LVL/S
nc-av-console-lift = LIFT CAPACITY
nc-av-console-lift-value = { $available } / { $required } kN
nc-av-console-controls = PAGE UP ASCEND // PAGE DOWN DESCEND
nc-av-console-status-grounded = GROUND LOCK
nc-av-console-status-hovering = STABLE HOVER
nc-av-console-status-ascending = ASCENDING
nc-av-console-status-descending = DESCENDING
nc-av-console-status-lift-critical = LIFT CRITICAL
nc-av-console-status-landing-blocked = LANDING BLOCKED
nc-av-console-warning-insufficient-lift = WARNING // LIFT BELOW AIRFRAME WEIGHT
nc-av-console-warning-landing-blocked = WARNING // SURFACE OR OBSTACLE PREVENTS TOUCHDOWN

nc-av-shutters-denied = The AV's shutters do not open for you.

nc-av-console-fuel = FUEL
nc-av-console-fans = LIFT FANS
nc-av-console-avionics = AVIONICS
nc-av-console-percent = { $value }%
nc-av-console-fans-value = { $working }/{ $total } · { $value }%

nc-av-cannon-mode-level = Cannon: firing across this level.
nc-av-cannon-mode-below = Cannon: looking and firing down at the level below.
nc-av-cannon-mode-above = Cannon: looking and firing up at the level above.
nc-av-cannon-busy = Someone else is at the cannon.
nc-av-cannon-denied = The gunner console does not accept you.
nc-av-cannon-hands-full = Free a hand to take the cannon controls.
nc-av-cannon-taken = You take the cannon controls ({ $ammo } shells). Enter combat mode to fire; use the controls in hand to look and aim at the level below or above.
nc-av-cannon-full = The cannon is already loaded.
nc-av-cannon-reloaded = Cannon loaded: { $ammo } shells.
nc-av-cannon-empty = The cannon is empty.
nc-av-cannon-too-close = Too close to the AV: the shell would hit our own hull.
nc-av-cannon-examine = The cannon has [color=yellow]{ $ammo }[/color] of { $max } shells.

ent-NCAVEmpEmitter = anti-AV EMP emitter
    .desc = A portable pulse emitter that burns out an AV's electronics. Bolt it down with a wrench, load a massive battery and switch it on; it fires by itself at any AV that flies within range.
ent-NCAVEmpBattery = massive EMP battery
    .desc = A heavy capacitor bank for an anti-AV EMP emitter. One pulse drains it completely.
ent-NCAVEmpBatterySpent = spent EMP battery
    .desc = A scorched capacitor bank, drained by an EMP pulse. Good only for scrap now.

nc-av-emp-battery-slot = EMP battery
nc-av-emp-battery-whitelist-fail = Only a massive EMP battery fits the emitter.
nc-av-emp-armed = The emitter is armed and watching the sky.
nc-av-emp-disarmed = The emitter is switched off.
nc-av-emp-not-anchored = Bolt the emitter down first.
nc-av-emp-examine-off = It is [color=gray]switched off[/color].
nc-av-emp-examine-armed = It is [color=lime]armed[/color]: it fires at any AV flying within range.
nc-av-emp-examine-charging = It is [color=red]charging a pulse[/color]!
nc-av-emp-examine-no-battery = It is armed, but [color=orange]has no battery[/color].
nc-av-emp-examine-not-anchored = It has to be bolted down with a wrench to work.
