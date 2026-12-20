# TODO

Feature requests awaiting a development decision.

- [#123](https://github.com/soarqin/DSP_Mods/issues/123): Allow four-way splitters to be placed directly over existing belts, snapping and connecting to the correct belt ports without dismantling the belts first. Consider SplitterOverBelt as a reference; automatic pilers are outside this request.
- [#124](https://github.com/soarqin/DSP_Mods/issues/124): When initializing a planet, exclude item types set to "Do not pick up" in the game's global pickup filter from returned items. Keep the existing building, station-storage, and belt/factory-item return options for types set to manual or automatic pickup.
- [#89](https://github.com/soarqin/DSP_Mods/issues/89): Add an in-game option to hide litter pickup popups while preserving item collection and statistics.
- [#86](https://github.com/soarqin/DSP_Mods/issues/86): Scale vein-protection thresholds with the save's mining consumption rate. Consider separate starting and minimum thresholds; equal values should retain the current fixed-threshold behavior.
- [#64](https://github.com/soarqin/DSP_Mods/issues/64): Make the belt elevation increment configurable, including half-level heights such as 0.5, 1.5, and 2.5.
- [#59](https://github.com/soarqin/DSP_Mods/issues/59): Stop ejectors when sails already in orbit can fill the remaining shells. Account for sails in flight and absorption orders with bounded calculation overhead.
- [#35](https://github.com/soarqin/DSP_Mods/issues/35): Filter bulk dismantling by building type, for example dismantling only Battlefield Analysis Bases.
- [#97](https://github.com/soarqin/DSP_Mods/issues/97): Assess bounded dismantling across multiple frames, with progress, cancellation, and timing/memory diagnostics for large planets.
