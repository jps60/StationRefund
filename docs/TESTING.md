# StationRefund 1.0.0 testing

The official Valheim Dedicated Server 1.0.32 ran on Windows in a private installation (`.tools/vds`) with a throwaway world. A test plugin (`.tools/cooking-refund-probe`) spawned a server-owned oven, cooking station, iron cooking station, fermenter, fire pit, hearth and sconce. It sent requests as player ID 424242.

| Setup | Checks passed | Exceptions | StationRefund drops | Serverside drops |
| --- | --- | --- | --- | --- |
| StationRefund alone | 60/60 | 0 | 35 | 0 |
| Serverside fix on | 60/60 | 0 | 0 | 35 |
| Serverside fix off | 60/60 | 0 | 35 | 0 |

The compatibility runs used the [PR #13 build](https://github.com/MistrCech/valheim-serverside/pull/13) of Valheim Serverside Simulations (`MVP.Valheim_Serverside_Simulations`). Switching its `[Fixes] StationRefund` setting changed which mod returned the items. No item dropped twice.

Filling each station normally produced no drops. With refunds disabled, the extra item disappeared. With refunds enabled, it dropped and retained the cheated flag where the request supplied one. Invalid items and requests from the owner produced no refunds. Refunds stopped at five items per fill and a request six seconds after filling produced no drop.

Player-owned stations, including those in player-hosted games, still need testing. The probe simulated late requests. It did not reproduce the timing of real players clicking over a network.
