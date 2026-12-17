#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

# The plugin ID determines which configuration file BepInEx loads.
grep -Fq 'public const string PluginId = "swiftfingers.valheim.stationrefund";' src/StationRefund/Plugin.cs
grep -Fq 'BepInEx/config/swiftfingers.valheim.stationrefund.cfg' README.md
bun run scripts/validate-package.ts
