# KR-74 1.0.1

For Nuclear Option 0.35.4 on Windows x64 with BepInEx 5.

A heavy, twin engine strike fighter developed from the Ifrit, the KR-74 is designed to deliver large payloads deep into defended airspace. It features a tandem cockpit, powerful sensors and a 35mm internal cannon. Enlarged internal bays, side bays for heat-seeking missiles and stealthy wing pods allow the KR-74 to carry a wide range of munitions while remaining difficult to detect.

No game files included. The jet is built on your PC from your own copy of the KR-67.

## The aircraft

- 22.6 m long, 18.2 m wide, 22.5 t empty, up to 49 t at take-off, 15.4 t of fuel in eleven tanks.
- Two engines with 300 kN dry and 410 kN with afterburner together. They need their time: about 5 seconds from idle to full power.
- About 1,330 km/h near the ground without afterburner and 1,590 with it, 2,490 km/h at 16 km.
- Stalls at 230 km/h with full tanks and no weapons. Takes off from the big carrier with a full load, also over the short ramp.
- **Two seats** with sticks, throttles and screens of their own. One piece canopy with a coloured sheen that comes down and slides forward to close. Fuel is shown in kilograms.
- **Damage:** 34 parts that break on their own, dents and holes where it was hit, tanks that leak and burn.
- An engine sound and an afterburner flame of its own.
- **Two brake chutes** in the tail for runways: wheels down, throttle at airbrake, hold the brake. They open from 130 km/h up, pack themselves again when the jet has stood still, and never open on a ship.
- **Tail hook** as an option in the loadout menu. Without it, its housing is gone too.
- Eight liveries, sea, forest, desert and mountain for each faction.

## Weapons

- **35 mm cannon** behind a flap in the right cheek, 1,000 rounds a minute, three belts: HEI-T with 180 rounds, APHEI-T with 180, HVAP-T with 90. A round either hits or it does not, nothing bursts in the air.
- **Gunsight** of its own: a + with a funnel, and a ring that shows where to aim at a locked target from 3.5 km.
- **Two weapon bays,** or both joined for long weapons. Launchers with two rollers for most missiles and bombs, racks for the rest. Computer pilots choose from eleven ready made loadouts.
- **Side bays** for one heat seeker each.
- **Four wing stations** for stealthy pods with a choice of loads, or the pylons of the KR-67 with everything they carry.
- **Wing tips:** nothing, a jamming pod or a small bay with a heat seeker.
- **AAM-30:** a new long range missile, up to 24 in the bays. It is offered on every aircraft that carries the AAM-29, a setting turns that off.
- With the Aryx Weapons Pack installed, its missiles and bombs fit the launchers and side bays too.

## Sensors and self-defence

- **Radar** in three faces, 120 degrees to each side, rated 100 km ahead and 77 km to the sides. How far it sees depends on the target: a KR-67 at 37 km, an FS-12 at 107 km, the largest aircraft at up to 200 km.
- **Infrared ball** ahead of the canopy, 60 degrees to each side: a stealthy jet head-on at about 20 km, with its afterburner lit at 40 km and more. It warns nobody. Clouds and warm ground take range away.
- **Sensor window** under the nose, 30 degrees to each side of the nose: finds ground targets and ships by itself, most tanks and trucks at about 15 km. It needs a free line of sight.
- **Jamming pods** that defend, or blind one radar each when they are picked as a weapon. They need the capacitor.
- 120 large flares. One is worth two of the usual ones.

## Tested

The author has flown test versions of the KR-74 in the full game since 25 December 2026.

The list below was done in the game itself, version 0.35.4 with BepInEx 5.4.23.6, in a separate offline copy on one Windows 11 PC. A program flew and measured most of it. The pictures were looked at by eye.

The list was done with 1.0.0 and earlier builds of 1.0.1. This exact build of 1.0.1 was not tested again.

- **First start:** with DirectX 11 and DirectX 12, alone and next to twelve other mods, with damaged files, with a folder that cannot be written to, with the lowest texture setting, without a graphics card, and with a KR-67 that is not the one the mod knows. In that last case the KR-74 stays out with a message and the rest of the game runs as always.
- **On the ground:** take-off, rolling on grass, hangars, the underground ones too, the start in front of the small shelters, hard landings with up to 49 t.
- **Carrier:** the lift, the long and the short ramp, a standing start with 49 t, landings on the wires and a missed wire.
- **In the air:** stall, level flight with full, half and nearly empty tanks, hard turns, full stick in roll and pull at up to 1,900 km/h low down, top speeds, flying and landing on one engine.
- **Weapons:** every weapon on every station of the menu, all thirteen ready made loadouts in level flight, the heavy ones in hard turns as well. The gun against aircraft, vehicles and buildings. The AAM-30 when it loses its datalink.
- **Damage:** leaks, fires, parts that break off, both crew members getting out.
- **Sensors and self-defence:** radar, infrared ball, sensor window, jamming pods, flares against three heat seekers.
- **Computer pilots:** out of the hangar, take off, fight, land, also on one engine. Fights of up to four against four.
- **Missions with limits:** where a mission forbids the KR-67 the KR-74 stays out too, and its launchers follow the stock racks they stand in for. A setting turns that off.
- **Online:** two copies of the game on the same PC, a host and a second player, in both directions: flight, afterburner, gun, flares, every kind of store leaving, both crew members getting out. Also with a slow connection (a tenth of a second each way, 2 % of the packets lost) and with a second player who joins late.
- **Brake chutes:** landings and aborted take-offs on a runway, a second landing after they packed themselves, and carrier landings, where they stay in.
- **Menus and cameras:** aircraft menu, encyclopedia, every camera view.
- **Mission editor:** placing, liveries, weapons, saving and playing.
- **Computing time:** eight KR-74 in the air ran at the same frame rate as eight KR-67.

## Known limits

- It has not been tested on other PCs yet.
- Multiplayer was only tested with two copies of the game on one PC, not over the internet and not with more players. There is no version check on joining. Everyone needs the same version.
- The first start needs a graphics card. A server without one can use the folder `BepInEx/cache/com.rvaleworks.kr74` from a PC with the same versions of the game and the mod.
- While the paint is made at the first start, the game needs up to 700 MB more memory.
- The KR-74 is too long for the small concrete shelters. Where a base has nothing bigger, it starts in front of one. Computer pilots do not use that start.
- Liveries made for the KR-67 do not fit it.
- Computer pilots fly and fight with the game's own tactics. They do nothing special with this jet.
