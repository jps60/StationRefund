# StationRefund 1.0.0

**Two loaves, one oven slot? Pick up the spare.**

If two players put dough in the last slot at the same time, Valheim can take both pieces and bake just one. The same thing can happen when you tap the use key quickly. StationRefund drops the extra item **in front of the station** for you to pick up.

This works with cooking stations, iron cooking stations, ovens, fermenters, campfires, hearths, torches and sconces.

## Install

Install StationRefund through r2modman or Thunderstore Mod Manager. For a manual install, put `StationRefund.dll` in `BepInEx/plugins` and restart the game or server.

The fix runs on whichever computer controls the station. Install it on the dedicated server for stations it controls and on players' games for stations they control. The player adding the item needs nothing installed to get it back.

## What gets returned?

Your game takes the item from your inventory before the computer controlling the station confirms there is room. If the station just filled up, StationRefund drops the item. It only returns items the station accepts and only for requests from another computer.

If your game already sees a full station, it keeps the item in your bag and sends no request. Smelters and kilns are unchanged. They accept late items, which is how a smelter can end up with 21/20 coal.

## Settings

After the first run, open `BepInEx/config/swiftfingers.valheim.stationrefund.cfg`. Under `[General]` you can change these settings.

| Setting | Default | What it does |
| --- | --- | --- |
| `Enabled` | `true` | Turns refunds on or off. |
| `WindowSeconds` | `5` | How long to accept late requests after a station fills (0.5 to 30 seconds). |
| `MaxPerFill` | `5` | How many items one station can return each time it fills (1 to 50). |

Under `[Debug]`, set `ShowRefundMessages = true` on the computer controlling the station to show a top-left message only to the player whose item StationRefund dropped. This defaults to `false`. The player can see the message without installing the mod.

## Compatibility

If your build of [Valheim Serverside Simulations](https://github.com/MistrCech/valheim-serverside) includes [the same fix](https://github.com/MistrCech/valheim-serverside/pull/13) and its `[Fixes] StationRefund` setting is on, that mod handles refunds for the stations it covers. You get one item back. Turn its setting off and StationRefund handles refunds again.

## Development

See the [test results](docs/TESTING.md) and [build instructions](docs/DEVELOPMENT.md). The build and release tooling comes from [ValheimModTemplate](https://github.com/AugusDogus/ValheimModTemplate) by AugusDogus.
