# StationRefund 1.0.0 testing

The official Valheim Dedicated Server 1.0.32 ran on Windows in a private installation (`.tools/vds`) with a throwaway world. A test plugin (`.tools/cooking-refund-probe`) spawned a server-owned oven, cooking station, iron cooking station, fermenter, fire pit, hearth and sconce. It sent requests as player ID 424242.

| Setup | Checks passed | Exceptions | StationRefund drops | Serverside drops |
| --- | --- | --- | --- | --- |
| StationRefund alone | 60/60 | 0 | 35 | 0 |
| Serverside fix on | 60/60 | 0 | 0 | 35 |
| Serverside fix off | 60/60 | 0 | 35 | 0 |

The compatibility runs used the [PR #13 build](https://github.com/MistrCech/valheim-serverside/pull/13) of Valheim Serverside Simulations (`MVP.Valheim_Serverside_Simulations`). Switching its `[Fixes] StationRefund` setting changed which mod returned the items. No item dropped twice.

Filling each station normally produced no drops. With refunds disabled, the extra item disappeared. With refunds enabled, it dropped and retained the cheated flag where the request supplied one. Invalid items and requests from the owner produced no refunds. Refunds stopped at five items per fill and a request six seconds after filling produced no drop.

## Refund messages (unreleased)

On Valheim 1.0.32, a private server probe traced the four-argument overload of `ZRoutedRpc.InvokeRoutedRPC` during two standalone runs. Both passed 60/60 checks with 35 drops and zero exceptions. With `[Debug] ShowRefundMessages` off, the probe saw no `ShowMessage` calls. With it on, each drop produced one top-left message to peer 424242. None targeted peer 0.

A muted headless client without StationRefund joined the private server. The server probe filled an oven and simulated one extra request using that client's peer ID. The client's top-left HUD text read ?StationRefund saved Unbaked Lox Pie from the Stone Oven?.

## Player-owned stations

A headless Valheim 1.0.32 client joined a private dedicated server over Steam on localhost. The client owned each station throughout the test. A server probe verified ownership and routed the normal fill requests and eight immediate extras to the client. The server ran neither StationRefund nor Valheim Serverside Simulations.

| Station | Input | Requests to fill | Drops without StationRefund | Drops with StationRefund on the client |
| --- | --- | ---: | ---: | ---: |
| Oven | LoxPieUncooked | 4 | 0 | 5 |
| Iron cooking station | SerpentMeat | 5 | 0 | 5 |
| Fermenter | MeadBaseHealthMinor | 1 | 0 | 5 |
| Fire pit | Wood | 9 | 0 | 5 |

Filling produced no drops. With StationRefund 1.0.0 at its defaults, the client counted `1, 2, 3, 4, 5, 5, 5, 5` single-item drops after successive extras at each station. A separate full oven dropped nothing for its first extra request 6.245 seconds later, outside the five-second window.

The server generated the requests. These runs did not test a second player's inventory, manual clicks or a player-hosted world.
