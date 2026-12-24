# Scrap and segment extension workflow

## Current implementation

Unity 6000.5 / C#. `FallingScrapSpawner` generates modular meshes and convex
colliders; pieces are not prefab wall replacements. Rooms occupy a grid of
cells, and `Open` boundaries join cells into larger walkable spaces. Frames,
panels, hull bevels, interior corner segments, entrances and ramps are separate
pieces.

The current pipeline is topology (`CreateAssemblyPartitions`), room faces
(`BuildShipAssembly`), hull bevels (`BuildAssemblyBevels`), interior trim
(`BuildAssemblyInteriorBevels`), entrances, optional ramp/roof, collision,
intentional damage, then `ScrapRenderBatch`. It still creates GameObjects during
generation; it is not yet a serialized cell/socket or append-only record system.
Do not treat generation-time trimming as damage or use damage to hide seam bugs.

## Adding a segment

1. Specify its identity, stage, cell/face/edge owner, dimensions and reserved
   footprint before writing geometry. Include doorway clearance, floor height,
   headroom, frame width and whether it is a solid or intentionally open surface.
   Keep names such as `Panel`, `Deck`, `Frame`, `Bulkhead` and `Door frame` stable:
   clipping, damage and collision code depend on their meaning.
2. Read topology rather than guessing from meshes. An internal horizontal
   boundary is keyed by `(lower-coordinate cell, axis)`; the positive face owns
   it. Both rooms read the same `AssemblyPartition`. Emit its wall/door only once.
   Exterior faces come from `AssemblyHasCell`, not a rectangular bounding box.
3. Use `CreateMetalPart` / `CreateFramedTile` and the existing dimension and UV
   helpers. Finalize dimensions before clipping. `ScrapMetalMesh.Clip` takes
   planes in part-aligned, physical-size coordinates, relative to the part
   center; it keeps distances <= 0. `ClipAssemblyCorners` converts assembly-space
   planes. Repeated cuts must retain previous cuts and cap every new boundary.
   `Apply` must never turn a clipped part back into a box.
4. Confine trimming to the new segment or an explicitly planned opening.
   Never search for and delete unrelated walls, pillars or bevels to make a prop
   fit. Reserve named sockets/footprints when designing attachments; if occupied,
   reject with a diagnostic or choose a declared fallback. Existing code does
   not yet provide a socket registry, so add that contract before adding props
   which need shared placement ownership.
5. Add a focused fixture that fails without the new behavior. Use fixed random
   seeds and preserve/restore `Random.state`. Check actual mesh vertices and
   raycast coverage, not only piece counts: cap closure, outward winding, shared
   face uniqueness, connected frames, clear doors and walkable floor seams.
   Include Block, LShape, Cross and LongRectangular shapes and both 12/24-unit
   cells when the piece changes hull or corner rules.

## Adding a scrap type

1. Append a new explicit enum value; never reorder/reuse existing IDs.
   `ScrapSize`, `HeavyFragmentShape`, `ShipAssemblyShape` and partition IDs are
   explicitly numbered. Define whether the new type is standalone, a heavy
   fragment or an assembly; do not rely on ordinal comparisons to classify it.
2. Update selection and construction together: the spawn thresholds in `Update`,
   the shape selection in `BuildPieceCore` (currently bounded random ranges),
   dimensions, speed limits and generator branch. New assembly shapes also need
   `AssemblyGridSize`, `AssemblyHasCell`, ramp/entrance eligibility and collision
   boxes. Do not accidentally include LongRectangular wrecks in ordinary
   assembly selection.
3. Update `FallingScrap` classification, impacts, damage, effects and collision
   behavior for the new type. Preserve deliberate wreck damage separately from
   undamaged fixture geometry.
4. Update `ScrapTestScene`: station positions currently have six entries and
   station indices map to `ScrapSize`. Add explicit station placement and damage
   eligibility; merely appending an enum does not make the workshop compatible.
5. Exercise both `CreateDisplayPiece` and incremental falling generation.
   Check render batching and embedded-solid colliders as well as the unbatched
   assembly. Add targeted cases to `FallingScrapTests` / `ScrapMetalMeshTests`;
   use `ScrapPerformanceTests` when increasing generated part counts.

## Acceptance loop

Run EditMode `ScrapMetalMeshTests` and related falling-scrap cases before and
after the change. In the Scrap Test scene, first inspect undamaged geometry:
`E` regenerates and `R` deliberately damages an assembly. Check both decks,
door trim, entrances, ramp landings, convex corners and re-entrant corners.
Never accept a hole just because a damaged wreck can also have holes.

For an eventual serialized generator, introduce a versioned layout with cells,
canonical boundaries, edge reservations, sockets and sparse overrides. Assign
room IDs by connected `Open` faces. Stage output should be immutable placement
records tagged `shell`, `trim` or `prop`; validate reservations before baking.
Overrides must identify a slot explicitly and be applied last, with conflicts
reported rather than silently deleting pieces. Migrate one stage at a time and
compare sorted, seed-stable placement fixtures (one room, doorway pair, merged
L-shape and multi-story corner) against the existing mesh/raycast acceptance
checks. Do not claim schema support until loading, saving and version migration
are implemented.
