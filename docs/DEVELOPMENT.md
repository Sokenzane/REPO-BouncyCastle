# Bouncy Castle development

[Build](#build) · [Runtime](#runtime) · [Snapshots](#snapshots) · [Travel](#travel) · [Verification](#verification) · [Packaging](#packaging)

## Build

Use the .NET 8 SDK. The plugin targets netstandard2.1. The project reads the installed game assemblies, BepInEx core and REPOLib. Override `REPOManagedDir`, `BepInExCoreDir` and `REPOLibDir` as MSBuild properties for other locations. Krafs.Publicizer 2.3.0 exposes game internals to the compiler.

```powershell
.\scripts\build.ps1 -BuildOnly
dotnet run --project tests/Tests.csproj -c Release
```

The test runner uses the same `REPOManagedDir` for `Photon3Unity3D.dll` and the `Vector3` struct from `UnityEngine.CoreModule.dll`. It runs without starting the game.

Keep `-BuildOnly` for local checks. Omitting it installs into Taxman Dev and creates the first backup as `mods.yml.bak-castle`. The plugin is `Sokenzane.BouncyCastle` version 1.1.0.

## Runtime

- `CastlePrefab` runs after `StatsManager.LoadItemsFromFolder`. It clones an inactive grenade, removes its weapons and effects, disables its toggle, fits the miniature and registers it with REPOLib. Inventory and physics use the game's components.
- `Model` reads the four compressed resources and the tape bindings. See the [model guide](MODEL.md) for all coordinates. `Room` keeps the collision geometry active on every peer. Only occupants render the room and its lights. Pressure updates use 0.2 percentage point increments. Dents deform the first 3,360 vertices and leave the physics surface level.
- `CastleItem` owns the host pressure clock, monster checks, repairs, impacts, wear and removal. `Rules` has no Unity dependencies. Each room starts at Y = 16 on a 32 m grid beginning at X/Z = 512. Six columns leave space below the game's 1,000 m network position clamp for the configured team limit.
- `Net` uses Photon event 170, tag `BouncyCastle/5`, the item view ID and a host-generated instance token. A fresh client first needs a matching challenge reply. The host checks sender identity, proximity, state and hold time. Periodic snapshots include the room origin, pressure, patches, return anchor, tuning and entry positions. Landing notifications may be lost. Travel and state messages use reliable delivery.
- `Motion` uses fixed physics steps. The local controller handles standing launches and the host handles tumbling rigidbodies. The jump buffer adds energy at landing. Pressure, the configured height limit and remaining headroom cap the launch. The ground probe can still see the deck during takeoff. The launch cap stays active while rising through the cooldown and while airborne. A return to a surface without another launch clears it, so the climb lane can rise above the old apex. The roof limit always applies. The developer readout reports the calculated launch speed and height for the last body simulated on that machine.

The room is a kinematic body that turns around its middle (`Room.Turn`). Gravity and the camera stay upright, so slopes, falls and landing on the canopy come from the physics engine. The host computes the angle in `CastleItem.TiltTick` and `Tilt` (no Unity types, tested): the direction of "down" seen from the castle plus a lean from its acceleration, a 5° dead zone, 0.12 s smoothing and a 150°/s limit. Yaw is ignored. It is sent about 16 times a second as `Op.Tilt` (unreliable, repeated after every snapshot). `Motion.Carry` uses the game's moving-platform speed so standing players slide. Above about 31° from the nearest face, the host makes riders tumble. `HoldLevel` cancels the carrier's camera pitch while the castle is occupied. A castle at rest for 0.5 s levels itself. Use room-local positions (`Room.Local`) for any new check.

The host uses the Air setting `PunctureGraceSeconds` (0–12 seconds, default 8). Protection starts with the puncture and persists through an early patch. A monster needs two uninterrupted seconds after protection ends. Each castle remembers a hurt collider until it disables. A direct hit consumes the resulting flight even if protection stopped the puncture. Collision hits rearm on a new grab or 0.3 seconds of sleep or slow contact below 1 m/s. The developer puncture bypasses protection.

A patch starts with Begin. Refresh every 0.25 seconds keeps the original start time. Cancel releases the hold early. The host checks the actor, life, room membership, reach, line of sight and repair state. A second without refresh or more than five seconds total invalidates the hold. A leak going flat lets a valid repair finish. All hold messages are reliable and tied to the sender and castle epoch.

`ItemToggle.Update` calls a wrapper at its local InputDown read. The wrapper checks the same aim and action rules as the manager, even if the item updates first. A frame stamp covers a hold that already changed the target that frame. Other input reads, automatic shutoff and network toggles stay intact.

## Snapshots

All peers need the same protocol tag. One reliable sync event carries one castle. The six fields are tag, view ID, epoch, operation, challenge reply (zero for periodic updates) and payload. The host generates a positive epoch. A client accepts a different epoch only in a sync from the master with the expected challenge.

`Wire` packs the payload into an `object[]` containing two primitive arrays. This avoids Unity silently dropping fields from mod-defined types.

| Array | Fixed fields in order | Per occupant |
| --- | --- | --- |
| `int[]` | Count, condition, patches, has last spot, shake | Actor ID |
| `float[]` | Air, rate, strength, maximum height, origin XYZ, last spot XYZ | Entry XYZ |

For N occupants the lengths must be exactly 5 + N and 10 + 3N. The decoder accepts 0–255 distinct positive actor IDs, defined conditions, 0–2 patches and binary flags. All floats must be finite. Air is 0–1, rate 0–0.125 per second, strength 0.25–2 and height 1–5 m. Invalid messages leave the room, riders and sync timeout untouched.

## Travel

A short grab lock and release keep carried objects outside. Six entry pads and extra centre positions use capsule tests and short reservations for simultaneous arrivals. Exit probes check surface slope, floor support, wall separation and standing clearance beside the current miniature, then near its last safe point and the truck. If every probe fails, a wider search runs around the truck and entry area. The native rescue anchor is the last fallback if no clear floor remains.

The host rejects inventory requests while occupied. Starting extraction keeps riders inside. The extraction haul and shop removal paths call `PhysGrabObject.DestroyPhysGrabObject`, whose prefix evacuates that item before destruction. Truck departure and level changes evacuate every room.

On the last exit and before teardown, the host checks the round’s registered grabbables against the room bounds. Players, tumbling bodies and death heads use their own paths. Returned objects keep their rotation and get floor clearance based on their collider bounds. The exit search reserves space for each object. The host releases grabs, clears pending impulses and velocities, and suppresses impacts and breakage for at least 1.5 seconds.

The player machine also returns locally if the host stops syncing for five seconds. The death-head hook updates the position the game reapplies during its trigger delay.

## Verification

The standalone test runner compiles the production `Rules.cs` and `Wire.cs`. It covers the pressure clock, patch budget, leaks, destruction, energy loss, jump and mushroom boosts, double bounce, roof and pressure limits, and exit priority. At 30, 60 and 144 fps it checks hits around eight seconds, zero grace, a fresh claw timer, repair cancellation and expiry, blast follow-up impacts and throw rebounds. A fixed-step simulation runs under three render schedules. The climb regression checks a small deck bounce followed by a 2.7 m ascent, plus the active bounce and roof caps. Three castles with zero, one and three riders round-trip through Photon Protocol16 and Protocol18. Malformed arrays must return null without throwing. Live network delivery and Unity contacts require an in-game check.

For an in-game review, enable the host menu with Delete or F9. Use a disposable run.

1. Try a short tap and a full hold while carrying loot. Check the shop demo, buying, storing, reloading and the next level's fresh patch budget.
2. With two peers, enter separate castles, join the same room and connect a late player. Check the six entry pads, lighting, gauge, wall contacts, both slide lanes after a small deck bounce, tumbling, jump timing and double bounce.
3. Carry and throw an occupied item. Try storing it, then drop it near walls, pits and a blocked truck. Check exit clearance and health on both machines.
4. Trigger claws, gunfire, melee, explosions and high-speed impacts. Watch both tape crosses while pressure changes. Verify natural refill, a second hit while leaking and permanent removal.
5. Check death-head extraction, disconnection, disabling the mod, sale, item destruction and level changes during occupancy. Review frame allocations and tune audio and motion before release.
6. Hold a switchable item and try E on entry, exit, a repair and a refilling castle. Check a client cancelling a patch, then disconnecting. Try zero grace with an explosion against a wall.
7. Leave several valuables in two rooms. Start extraction, remove only one miniature, then leave the other room. Check the returned objects, values, grip release and truck departure.

## Packaging

Run `scripts\package.ps1` with the approved root `icon.png` present. It builds without installation and writes `dist/BouncyCastle-1.0.0.zip`. Only the manifest, icon, README, changelog, license and plugin DLL go into the archive.
