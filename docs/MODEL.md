# Bouncy Castle 3D model

[Previews](#previews) · [Coordinates and files](#coordinates-and-files) · [Meshes](#meshes) · [Pressure and floor](#pressure-and-floor) · [Repair bindings](#repair-bindings) · [Exit and instruments](#exit-and-instruments) · [Room colliders](#room-colliders) · [Slide](#slide) · [Spawns](#spawns) · [Rebuild](#rebuild)

## Previews

| View | Full pressure | Half pressure | Empty |
| --- | --- | --- | --- |
| Miniature | [Front](preview/castle-front.png) · [Back and blower](preview/castle-back.png) · [1.8 m scale](preview/castle-scale.png) · [Corridor](preview/castle-corridor.png) | [Two repairs](preview/castle-half.png) | [Folded](preview/castle-flat.png) |
| Inside | [Wide with 1.8 m figure](preview/room-wide.png) · [1.62 m eye height](preview/room-eye.png) · [Slide](preview/room-slide.png) · [Exit](preview/room-exit.png) | [Sagging](preview/room-half.png) | [Lowest roof](preview/room-flat.png) |

The miniature is a worn fairground castle. Crown badges, cream and red roof stripes, blue vinyl and yellow piping carry through to the room. Mesh windows are opaque printed panels. The scale figures, corridor, floor outside the miniature and lights exist only in the previews.

## Coordinates and files

All positions below are **Unity local metres** in (X, Y, Z) order. Both roots sit at the centre of the floor. +Y is up. +Z is the miniature entrance and the exit end of the room. The blower sits at −Z. A player looking at the exit faces +Z and sees +X to the right. From the entrance looking into the room, the slide is on the left.

The builder converts the miniature's millimetre measurements to Blender metres. Blender uses Z up and +Y front. The exporter maps (x, y, z) to (x, z, y) for positions and normals and reverses the second and third triangle indices. The files already include this conversion.

| Pair under `assets/` | BMA1 size | Packed triangles | Largest visible set |
| --- | ---: | ---: | ---: |
| `castle_mesh.bin.gz` and `castle_atlas.bin.gz` | 512² | 5,996 | 3,160 |
| `room_mesh.bin.gz` and `room_atlas.bin.gz` | 2048² | 24,958 | 13,042 |

Both streams use gzip and little-endian fields. BMV1 contains the four magic bytes and an Int32 node count. Each node stores Int32 UTF-8 byte length, name bytes, Int32 vertex and index counts, then eight Float32 values per vertex (position XYZ, normal XYZ, UV) followed by Int32 indices. All nodes fit 16-bit Unity mesh indices. BMA1 contains the magic, Int32 side length and bottom-row-first RGB8 in sRGB. Supply alpha 255, generate mipmaps and use trilinear filtering. Start with a nonmetallic glossy material. The atlas holds the colour, wear and contact shading. Plain swatches vary only with baked shading. The diamond net uses equal ink and width in both directions. Keep the deck tile gutters aligned across the longitudinal repeats.

## Meshes

The default pivot is (0, 0, 0) at unit scale and identity rotation. Only the needle has an offset. Each flat node supplies target positions and normals to its inflated sibling. Never draw both copies together.

| Node | Vertices | Triangles | Use |
| --- | ---: | ---: | --- |
| Castle | 2,540 | 2,836 | Main shell with four flags and entry step |
| CastleFlat | 2,540 | 2,836 | Folded shell |
| Blower | 155 | 272 | Fan housing and hose at the back |
| Patch0 | 28 | 24 | Tape cross over the +X front badge |
| Patch1 | 33 | 28 | Tape cross over the −X front badge |
| Room | 9,624 | 11,916 | Deck, walls, posts, canopy, mushrooms and slide |
| RoomFlat | 9,624 | 11,916 | Sagged room |
| Exit | 636 | 896 | Door, EXIT / SORTIE sign and dial case |
| GaugeNeedle | 42 | 38 | Axle-local pointer and hub |
| Lamps | 100 | 192 | Two neutral lenses on one mesh |

The miniature measures 0.450 wide, 0.364 high and 0.469 deep with the blower and step. Its Z range is −0.23624 to +0.23261. The flattened shell reaches 0.05261 high. The room spans X and Z from −8 to +8. The peak drops from 9.000 to 4.45245. Welds and buried rail ends extend to Y = −0.19233 underneath the standing plane.

## Pressure and floor

Let `a = clamp01(airPercent / 100)`. Interpolate each position as `lerp(flat, inflated, a)`. Normalize the same interpolation of the vertex normals. Both endpoints share the vertex order, indices, XZ coordinates and UVs. Keep CPU-readable data for the deformed meshes and bounds that include the entire stroke. Use the original arrays for every update to avoid drift.

- Scale the blower vertically by `0.36 + 0.64*a`. The grille centre at full pressure is (0, 0.029, −0.235).
- The first 4,608 Room triangles cover 16 floor tubes. Their vertex indices are 0–3359 inclusive. The base grid spacing is 0.25 across X and 4/9 along Z. Compute a dent from rest XZ and apply the same vertical offset to all coincident seam vertices. Keep the physics surface at Y = 0. The crown varies from about −0.002 to +0.010 and the weld valleys reach −0.072.
- For collider heights above the deck, the visual deformation at an original (x, y, z) is `H = y - (1-a)*max(0,y-0.08)*(0.487+0.037*cos(0.79*x)*cos(0.79*z))`. The door assembly uses its own transform below.

## Repair bindings

Load [castle_patches.csv](../assets/castle_patches.csv) alongside the miniature. Show Patch0 after the first repair and both meshes after the second. Only the half-pressure preview shows repairs. Keep both patches at the Castle origin with identity transforms.

The ASCII CSV has a header and 61 rows in patch then vertex order. Parse numbers with an invariant decimal point. Indices start at zero.

| Columns | Meaning |
| --- | --- |
| `patch,vertex` | Destination mesh name and local vertex index, 0–27 for Patch0 and 0–32 for Patch1 |
| `i,j,k` | One triangle in the packed Castle index buffer, in Unity winding order |
| `wi,wj,wk` | Barycentric weights for those vertices in the same order |
| `offset` | Outward distance in metres, 0.00038 for vertices 0–15 of each patch and 0.00079 for the remaining vertices |

After blending Castle at the current air value, use its positions P and normalized vertex normals N. For each row compute the following in local space.

```text
n = normalize(wi*N[i] + wj*N[j] + wk*N[k])
patch.position[vertex] = wi*P[i] + wj*P[j] + wk*P[k] + offset*n
patch.normal[vertex] = n
```

Keep the packed patch UVs and triangles. Refresh bounds after deformation. The packed patches already match full pressure. Rebuild the CSV with the mesh whenever the Castle vertex order changes. The preview and verifier share this calculation. Each strip is cut along the edges of the tower triangles. Verification checks that each tape triangle lies over one Castle face and checks triangle membership, weights, offsets, full-pressure reconstruction and patch winding at 21 air values.

## Exit and instruments

Use a common parent at the room origin with scale `(1, 0.83 + 0.17*a, 1)` for Exit, GaugeNeedle and Lamps. These coordinates are relative to that parent.

| Part | Placement or setting |
| --- | --- |
| Door face | (0, 1.26, 6.94), facing −Z. Arrows point to the split. |
| Sign | (0, 2.49, 6.51), 2.76 × 0.64. The printed text reads **EXIT / SORTIE**. |
| Axle | (0, 3.52, 6.62). Pointer rests along +Y at 50%. |
| Needle rotation | Local Z degrees `116 - 232*a`. Empty is +116° at the red left stop, full is −116° at the green right stop. Use the scalar angle to follow the long arc through vertical. |
| Lamp centres | (−1.69, 2.38, 6.65) and (+1.69, 2.38, 6.65). Tint or add emission at runtime. Preview lights sit 0.35 closer to the room centre. |

Use an **unscaled trigger** at (0, 1.20, 6.10) with size (2.24, 2.60, 1.00). Keep the wall behind it solid. The walk-in trigger begins at Z = 5.60, ahead of the sign and gauge. Aim interaction can use the same volume.

## Room colliders

These are proposed compound colliders for integration. Boxes use centre and full size. Capsules are vertical with total height including the ends unless endpoints are specified. Apply both signs independently for corners. Set `h = 3.45 + 3.70*a` for a conservative level ceiling under the canopy. Scale obstacle heights with pressure and keep the floor fixed.

| Surface | Shape and centre | Dimensions |
| --- | --- | --- |
| Deck | Box (0, −0.20, 0) | (16, 0.40, 16) |
| Roof | Box (0, h + 0.40, 0) | (16, 0.80, 16) |
| Side walls | Boxes (±7.40, h/2, 0) | (1.20, h + 0.80, 16) |
| End walls | Boxes (0, h/2, ±7.40) | (16, h + 0.80, 1.20) |
| Corner towers | Capsules (±6.66, h/2, ±6.66) | Radius 1.20, height h + 2.40 |
| Striped posts | Capsules (−4.68, h/2, −2.36) and (4.36, h/2, 3.30) | Radius 0.78, height h + 1.56 |
| Door jambs | Capsules (±1.42, 1.18, 6.88) | Radius 0.26, height 2.88 |
| Exit frame | Box (0, 2.47, 6.79) under the exit parent | (3.60, 0.72, 0.58) |
| Gauge | Sphere (0, 3.52, 7.18) | Radius 0.68, move centre with the exit parent |
| Mushroom centres | XZ (−3.87, 2.18) and (−1.32, −4.24) | Use both shapes below at each centre |
| Stems | Capsule at Y = 0.42 | Radius 0.52, height 1.50 |
| Bounce caps | Sphere at Y = H(x, 1.51, z) − 0.98 | Radius 0.98. Apply extra bounce on upward-facing contacts. |

## Slide

The slide descends toward +Z. Give the gold lane low friction and the blue ascent traction. The transverse yellow grips are visual. A continuous ramp avoids catching feet between them.

- Use X = 1.59 to 4.18 for the slide and 4.18 to 5.98 for the climb. These spans give lane centres 2.885 and 5.08.
- For each lane, join the following top points in (Z, Y) order with inclined boxes. Use (−6.45, 2.69), (−4.84, 2.69), (−4.40, 2.59), (−0.42, 0.60), (+0.39, 0.33), (+0.89, 0.21), (+1.04, 0). Add 0.10 to the climb over the grips. The main slope rotates +26.565° about X. Recompute the pitch after mapping the heights through H.
- Give each box a local depth equal to segment length and thickness 0.30. Offset its centre half the thickness below the top along the surface normal. Fill below with boxes down to the deck. Close the gap behind the landing to the end wall.
- Run radius 0.29 capsules along the profile at X = 1.59, 4.18 and 5.98 with their axes about 0.10 above the surface. At the foot, finish each rail with a rounded end at (Z, Y) = (1.065, 0.219) before applying H. Stop the divider at Z = −4.73 so players can cross the landing. The back rail runs from (1.60, 2.78, −6.38) to (6.00, 2.78, −6.38) with radius 0.30.

## Spawns

Use all six combinations of X = −1.60, 0, +1.60 and Z = 3.00, 4.50. Foot positions start at Y = 0.05, facing −Z. Add the controller's actual foot-to-pivot offset. Check occupancy and capsule clearance at runtime. These are room-local entry points only. Returning to the level requires a separate world-space safe spot.

## Rebuild

Run from the BouncyCastle folder in PowerShell with the existing Python 3.13 environment, bpy 5.3.1, NumPy and Pillow. The painter uses the Windows Impact font. The renderer reads the compressed files back from disk.

```powershell
$py = 'E:\Projects\_Tools\blender-venv\Scripts\python.exe'
& $py -B tools\blender\bake.py
& $py -B tools\blender\verify.py
& $py -B tools\blender\render.py
```

For a quick check, append `--draft` to the render command. To select a view, append its filename stem such as `room-exit`. Drafts go to `_tmp/`. Full renders replace the corresponding files in `docs/preview/`.

The verifier checks both packed budgets, stream boundaries, node order, indices, normals, UVs and matching twins. With fixed XZ, the oriented face area varies linearly during deflation. The verifier checks its projection against the rest face and the quadratic minimum of each interpolated corner normal's dot product with that face. It also probes the spawn footprints and upper landing at both limits. Physics and player clearance in the game still require runtime tests.
