# Noise Library (HienaDev Dev Tools sample)

37 procedural noise nodes, plus 9 tool, 26 shape, 17 utility and 2 lighting nodes for Shader Graph: no textures, everything is computed in the shader, so they never pixelate, never repeat (unless you ask for a tiling one) and can be animated. In any Shader Graph press Space and type the noise's name, or look under **HienaDev > Noise**.

- **UV / Position**: leave it unplugged and the 2D noises use the mesh UV0, the 3D noises use the world position. Plug in your own to move, stretch or animate it (for example Position + Time, or Position in Object space so the pattern sticks to the model).
- **Scale**: how many noise cells fit in one UV (2D) or one metre (3D).
- **Seed**: any number gives a different pattern of the same kind.
- Outputs are 0 to 1, except Curl (a direction, -1 to 1), Warp (a signed offset) and the FBM Normal (a normal map).
- Flow, Caustics, Ripples and Stars animate on their own (Speed / Twinkle).

| Node | Inputs | Outputs | What it's for |
|---|---|---|---|
| White Noise 2D | UV, Scale, Seed | Out | One random value per square cell. |
| White Noise 3D | Position, Scale, Seed | Out | One random value per cube cell. |
| Value Noise 2D | UV, Scale, Seed | Out | Soft blocky blobs, the cheapest smooth noise. |
| Value Noise 3D | Position, Scale, Seed | Out | Soft blocky blobs in 3D. |
| Perlin Noise 2D | UV, Scale, Seed | Out | Classic smooth gradient noise. |
| Perlin Noise 3D | Position, Scale, Seed | Out | Classic smooth gradient noise in 3D (plug Time into a channel to animate). |
| Simplex Noise 2D | UV, Scale, Seed | Out | Smooth noise with fewer grid lines than Perlin. |
| Simplex Noise 3D | Position, Scale, Seed | Out | Smooth noise in 3D, cheaper than Perlin 3D. |
| Voronoi 2D | UV, Scale, Jitter, Seed | F1, F2, Border, Cell | Cells. F1: spots, F2 - F1 or Border: cracks, Cell: one random value per cell. |
| Voronoi 3D | Position, Scale, Jitter, Seed | F1, F2, Border, Cell | Cells in 3D. Border costs the most; leave it unplugged if you don't need it. |
| FBM Noise 2D | UV, Scale, Octaves, Lacunarity, Gain, Seed | Out | Layers of Perlin: clouds, dirt, terrain. |
| FBM Noise 3D | Position, Scale, Octaves, Lacunarity, Gain, Seed | Out | Layers of Perlin in 3D: fog, clouds, terrain. |
| Ridged Noise 2D | UV, Scale, Octaves, Lacunarity, Gain, Seed | Out | Sharp crests: mountains, lightning, veins. |
| Ridged Noise 3D | Position, Scale, Octaves, Lacunarity, Gain, Seed | Out | Sharp crests in 3D. |
| Billow Noise 2D | UV, Scale, Octaves, Lacunarity, Gain, Seed | Out | Puffy rounded clouds with creases between them. |
| Billow Noise 3D | Position, Scale, Octaves, Lacunarity, Gain, Seed | Out | Puffy rounded clouds in 3D. |
| Domain Warp 2D | UV, Scale, Strength, Octaves, Seed | Out, Warp | FBM pushed around by FBM: smoke, marble, liquid. Warp is the offset, to bend a texture's UVs. |
| Domain Warp 3D | Position, Scale, Strength, Octaves, Seed | Out, Warp | Warped FBM in 3D. |
| Curl Noise 2D | UV, Scale, Seed | Out | A swirling direction (-1..1): flow maps, smoke, distortion. |
| Curl Noise 3D | Position, Scale, Seed | Out | A swirling 3D direction (-1..1): wind, vertex wobble, particles. |
| Tiling Perlin 2D | UV, Period, Seed | Out | Perlin that repeats perfectly on 0..1 UVs. Period: cells across (whole number). |
| Tiling FBM 2D | UV, Period, Octaves, Gain, Seed | Out | FBM that repeats perfectly on 0..1 UVs. |
| Smooth Voronoi 2D | UV, Scale, Smoothness, Seed | Out | Voronoi with soft, rounded joins: pebbles, scales, bubbles, blobs. |
| Smooth Voronoi 3D | Position, Scale, Smoothness, Seed | Out | Soft Voronoi in 3D. |
| Flow Noise 2D | UV, Scale, Speed, Octaves, Seed | Out | Animated: churns in place instead of sliding. Water, lava, plasma, magic. Speed 0 = still. |
| Caustics 2D | UV, Scale, Speed, Sharpness, Seed | Out | Animated: the bright web of light under water. Add it to a floor's colour. |
| Marble 3D | Position, Scale, Veins, Turbulence, Seed | Out | Marble veins (0 = vein, 1 = stone). Lerp two colours with it. |
| Wood 3D | Position, Scale, Rings, Wobble, Seed | Out, Grain | Tree rings around the Y axis plus fine grain. |
| Hex Cells 2D | UV, Scale, Seed | Edge, Cell, Center | Hexagon grid. Edge: 0 on the border, 1 in the middle. Cell: random per hex. Center: hex centre. |
| Bricks 2D | UV, Columns, Rows, Mortar, Seed | Mask, Cell, BrickUV | Bricks. Mask: 1 brick, 0 mortar. Cell: random per brick. BrickUV: 0..1 inside each brick. |
| Spots 2D | UV, Scale, Size, Randomness, Density, Seed | Out, Cell | Round dots scattered at random: polka dots, spots, bubbles, lights. |
| Ripples 2D | UV, Scale, Speed, Seed | Out | Animated rain rings. A height (0.5 = flat): plug into Normal From Height for puddles. |
| Stars 2D | UV, Scale, Density, Size, Twinkle, Seed | Out | Twinkling points of light. |
| Stars 3D | Position, Scale, Density, Size, Twinkle, Seed | Out | Twinkling stars for skyboxes and domes: plug in a direction (View Direction or normalised Position). |
| Dither | ScreenUV, PixelSize, Seed | Out | Per-pixel dither (interleaved gradient noise). Compare with Alpha for PSX-style fades, or add a little to kill banding. |
| FBM Normal 2D | UV, Scale, Octaves, Strength, Seed | Normal, Height | FBM as a bumpy tangent-space normal map plus its height. Plug Normal into the Normal (Tangent Space) block. |
| Tiling Voronoi 2D | UV, Period, Jitter, Seed | F1, Border, Cell | Voronoi that repeats perfectly on 0..1 UVs. |

FBM, Ridged and Billow: **Octaves** is how many layers of detail (fractions fade the last one in, up to 10), **Lacunarity** how much smaller each layer is, **Gain** how much weaker.

## Tools

Sub-graphs under **HienaDev > Tools**: handy nodes that Unreal, Blender, Substance Designer and Material Maker have built in and Shader Graph doesn't. Code: `HienaTools.hlsl`.

| Node | Inputs | Outputs | What it's for |
|---|---|---|---|
| No-Tile Sample | Texture, UV, Tiling, Variation, PatchSize, Seed | Out | Samples a tiling texture without a visible repeat (like Unreal's texture variation / hex tiling). Variation 0 = normal sampling. PatchSize = how big each random patch is, in tiles. |
| Height Blend | A, HeightA, B, HeightB, Mask, Transition | Out, BlendMask, Height | Blends B over A by height (Unreal HeightLerp): B fills A's low parts first. Use BlendMask to blend normals and smoothness the same way. |
| Slope Mask | Normal, Position, Direction, Angle, Softness, Breakup | Out | 1 where the surface faces Direction (snow or moss on top, dust on ledges). Angle in degrees. Normal / Position unplugged = world normal / world position. |
| Height Mask | Position, Height, Softness, Breakup, NoiseScale | Out | 0 below a world height, 1 above, with a noisy edge (snow line, water line, wet bottoms of walls). |
| Sphere Mask | Position, Center, Radius, Hardness | Out | Unreal's Sphere Mask: 1 inside Radius around Center, fading out. Reveal, dissolve or light things near the player. |
| Color Ramp 3 | T, Color1, Position1, Color2, Position2, Color3, Position3, Mode | Out | Blender's Color Ramp with 3 stops. Mode 0 linear, 1 constant (hard bands, toon), 2 smooth. Plug Color properties in to edit it on the material. |
| Color Ramp 5 | T, Color1, Position1, Color2, Position2, Color3, Position3, Color4, Position4, Color5, Position5, Mode | Out | Blender's Color Ramp with 5 stops. Mode 0 linear, 1 constant, 2 smooth. |
| Tile Sampler | UV, Tiles, Shape, Size, SizeRandom, RotationRandom, OffsetRandom, RowOffset, Density, Softness, Seed | Mask, Value, TileUV, Distance | Scatters shapes on a grid (Substance / Material Maker Tile Sampler). Shape 0 circle, 1 rounded square, 2 hexagon, 3 star, 4 diamond. Value = random per shape, TileUV = 0..1 inside each shape to put a texture on it. |
| Depth Fade | Distance | Fade, Intersection | Soft edges where a transparent surface meets the scene (Unreal DepthFade). Intersection = a line where it touches things, for foam or shield hits. Needs Depth Texture on in the URP asset. |

## Shapes

Sub-graphs under **HienaDev > Shapes** for drawing crisp 2D shapes (icons, badges, HUDs, decals) and building complex ones from simple ones. Code: `HienaShapes.hlsl` (and `HienaTools.hlsl` for the first seven shapes and SDF Combine / To Mask).

How they fit together:
- Every shape works on UVs with the centre at 0.5, 0.5 and gives **Fill**, **OutlineMask** and **Distance** (signed: negative inside).
- Combine shapes by their **Distance**: SDF Combine or SDF Join (smooth, chamfer or stairs seams), SDF Modify (grow, shrink, hollow, rings), SDF Morph. Then turn the result back into a mask with SDF To Mask or SDF Crisp Mask, or into a raised look with SDF Bevel.
- Repeat and place shapes by changing the **UV** you give them: Grid Repeat, Radial Repeat, Mirror UV, Transform 2D, Twist Wave UV.

| Node | Inputs | Outputs | What it's for |
|---|---|---|---|
| Shape Circle | UV, Center, Size, Softness, Outline | Fill, OutlineMask, Distance | SDF circle. Fill, an outline along the edge, and the signed distance. |
| Shape Box | UV, Center, Size, Rotation, Roundness, Softness, Outline | Fill, OutlineMask, Distance | SDF rectangle with rounded corners (Roundness 0..1). |
| Shape Polygon | UV, Center, Size, Rotation, Sides, Softness, Outline | Fill, OutlineMask, Distance | SDF regular polygon (3 = triangle, 6 = hexagon). |
| Shape Star | UV, Center, Size, Rotation, Points, Inner, Softness, Outline | Fill, OutlineMask, Distance | SDF star. Inner 0 = thin spikes, 1 = fat. |
| Shape Ring | UV, Center, Size, Thickness, Softness, Outline | Fill, OutlineMask, Distance | SDF ring. |
| Shape Cross | UV, Center, Size, Rotation, Thickness, Softness, Outline | Fill, OutlineMask, Distance | SDF plus / cross (Rotation 45 = X). |
| Shape Heart | UV, Center, Size, Rotation, Softness, Outline | Fill, OutlineMask, Distance | SDF heart. |
| SDF Combine | A, B, Smoothness | Union, Subtract, Intersect | Combine two Distance outputs. Smoothness melts them together like metaballs. Then use SDF To Mask. |
| SDF To Mask | Distance, Softness, Outline | Fill, OutlineMask | Turns any SDF distance into a fill and an outline. |
| Shape Segment | UV, A, B, Thickness, Softness, Outline | Fill, OutlineMask, Distance | A line between two points with round ends (a capsule). Strokes, cracks, sticks, UI bars. |
| Shape Bezier | UV, A, Control, B, Thickness, Softness, Outline | Fill, OutlineMask, Distance | A curved line from A to B, pulled towards Control (quadratic Bezier). Vines, tails, eyebrows, swooshes. Chain several for longer curves. |
| Shape Arc | UV, Center, Size, Thickness, Amount, Rotation, Mode, Softness, Outline | Fill, OutlineMask, Distance | Part of a ring: Amount 0..1 of the full circle, clockwise from the top (Rotation turns the start). Mode 0 = arc, 1 = pie slice. Cooldowns, progress, radar sweeps. |
| Shape Triangle | UV, Center, Size, Rotation, Roundness, Softness, Outline | Fill, OutlineMask, Distance | Equilateral triangle with rounded corners (Roundness 0..1). Rotation 90 / -90 = play arrows. |
| Shape Ellipse | UV, Center, Size, Rotation, Softness, Outline | Fill, OutlineMask, Distance | Oval with its own width and height. |
| Shape Moon | UV, Center, Size, Rotation, Offset, InnerSize, Softness, Outline | Fill, OutlineMask, Distance | Crescent: a circle with another circle cut out. Offset moves the cut (animate it for moon phases), InnerSize sizes it. |
| SDF Modify | Distance, Expand, OnionThickness, Rings, RingSpacing | Out, Onion | Out: the shape grown by Expand (rounds corners) or shrunk (negative). Onion: a hollow outline of the shape, repeated Rings times inwards, RingSpacing apart. Feed either into SDF To Mask. |
| SDF Morph | A, B, T | Out | Blends one shape into another (T 0 = A, 1 = B). |
| SDF Join | A, B, Radius, Mode, Steps | Union, Subtract, Intersect | Like SDF Combine with a choice of seam: Mode 0 smooth (round fillet), 1 chamfer (45 degree cut), 2 stairs (Steps steps). Radius 0 = sharp. Subtract = A minus B. |
| SDF Glow | Distance, Radius, Falloff | Outer, Inner | Outer: a soft glow around the shape (1 inside). Inner: a glow along the inside of the edge. Falloff > 1 = tighter. For a drop shadow, draw the shape again with Transform 2D's Offset and use Outer. |
| SDF Bevel | Distance, UV, Width, Profile, Depth | Height, Normal | Turns a flat shape into a raised one: Height (0..1) and a tangent-space Normal for the Normal block. Width = bevel size in UV, Profile 0 flat, 1 round, 2 smooth. Plug the same UV the shape used. Fragment only. |
| SDF Crisp Mask | Distance, Outline | Fill, OutlineMask | Like SDF To Mask, but the edge is always exactly one pixel soft, so shapes stay sharp close up and don't shimmer far away. Fragment only. |
| Grid Repeat | UV, Cells, RowOffset, Seed | CellUV, Random, CellID | Repeats anything in a grid: plug CellUV into a shape's UV. Random (0..1 per cell) drives size, rotation or colour per copy. RowOffset 0.5 = brick layout. |
| Radial Repeat | UV, Center, Count, Rotation, Mirror | Out, Index, Angle | Count copies around Center: plug Out into a shape's UV and place the shape above Center (e.g. Center 0.5, 0.85). Gears, petals, clock marks, sun rays. Mirror 1 = kaleidoscope. |
| Mirror UV | UV, Center, MirrorX, MirrorY, Rotation | Out | Makes whatever you draw symmetric across Center (X: left-right, Y: up-down, Rotation tilts the mirror line). Faces, wings, emblems. |
| Transform 2D | UV, Offset, Rotation, Scale, Pivot | Out | Moves, turns and scales what you draw with the output UV, around Pivot. Animate it, or use it for drop shadows. |
| Twist Wave UV | UV, Center, Twist, WaveAmount, WaveFrequency, WaveSpeed | Out | Twists the UV around Center (degrees at the edge) and wobbles it sideways (animated). Swirls, portals, flags, wobbly hand-drawn shapes. |

## Utility

Small everyday nodes under **HienaDev > Utility** that Shader Graph doesn't ship. Code: `HienaUtility.hlsl`. Billboard and Simple Wind go into the vertex **Position** block (their Position input defaults to the object-space position).

| Node | Inputs | Outputs | What it's for |
|---|---|---|---|
| Linear Step | Min, Max, In | Out | Like Smoothstep but a straight line: 0 below Min, 1 above Max. |
| Remap Clamped | In, InMin, InMax, OutMin, OutMax | Out | Remap that never goes outside OutMin..OutMax (Unity's Remap overshoots). |
| Bias Gain | In, Bias, Gain | Out | Bends a 0..1 value. Bias < 0.5 pushes it down, > 0.5 up. Gain < 0.5 pulls it to the middle, > 0.5 to the ends. 0.5 = unchanged. |
| Levels | In, InBlack, InWhite, Gamma, OutBlack, OutWhite | Out | Photoshop Levels: InBlack / InWhite crop the range, Gamma brightens (> 1) or darkens (< 1) the middle, OutBlack / OutWhite set the result range. |
| Cheap Contrast | In, Contrast | Out | Unreal's CheapContrast: one number, 0 = unchanged, 1 = strong. |
| Luminance | In | Out | How bright a colour looks (Rec. 709 weights). Use it as a mask from any colour. |
| Panner | UV, Speed, TimeOffset | Out | Scrolls the UV by Speed per second (Unreal's Panner). Time is built in. |
| Rotator | UV, Center, Speed, Angle | Out | Spins the UV around Center at Speed degrees per second, plus a fixed Angle (Unreal's Rotator). |
| Pixelate UV | UV, Pixels | Out | Snaps the UV to a grid of big pixels: retro / low-res looks on anything. |
| World-Scale UV | UV, Tiling, Axes | Out | Multiplies the UV by the object's scale, so a texture stays the same size when you scale the object. Axes 0 = X/Y (quads, walls), 1 = X/Z (planes, floors). Tiling = repeats per metre. |
| Bounds UVW | Position | Out | 0..1 across the object's world bounding box (Unreal's BoundingBoxBased UVW). Gradients from bottom to top of any mesh. |
| Matcap UV | Normal | Out | UV to sample a matcap (a picture of a lit sphere) for cheap stylised shading. Normal unplugged = world normal. |
| Flow Map Sample | Texture, UV, Flow, Strength, Speed | Out | Moves a texture along a flow direction without it stretching over time. Flow: -1..1 per pixel (a flow map's RG * 2 - 1, or Curl Noise). |
| Camera Distance Fade | Position, NearStart, NearEnd, FarStart, FarEnd | Out, Distance | 1 at a normal distance, fading to 0 when the camera gets too close (NearEnd to NearStart) or too far (FarStart to FarEnd). Use with Alpha or Dither. |
| Rim Light | Normal, Position, Color, Width, Sharpness | Out, Mask | A coloured rim on the edges facing away from the camera; add Out to Emission. Width 0..1, Sharpness 0 soft .. 1 hard. |
| Billboard | Position, Mode | Out | Turns a quad to face the camera. Plug into the vertex Position block. Mode 0 = faces the camera fully, 1 = turns around Y only (trees, grass, characters). |
| Simple Wind | Position, Direction, Strength, Speed, Gusts, Height | Out | Sways the top of a mesh in the wind with gusts (the bottom stays put). Plug into the vertex Position block. Height = object-space height that moves fully. |

## Lighting

Under **HienaDev > Lighting**, for custom lighting in Unlit graphs (URP). Code: `HienaLighting.hlsl`, which also turns on main-light shadow keywords for the graphs that use it.

| Node | Inputs | Outputs | What it's for |
|---|---|---|---|
| Main Light | Position | Direction, Color, ShadowAtten | The sun: direction (towards the light), colour and shadow (0 in shadow). Works in Unlit graphs, which is what you need for custom lighting. |
| Toon Lighting | Normal, Position, Albedo, ShadowColor, Bands, Softness, Ambient | Out, Light | Cel shading from the main light and its shadows: Bands steps of light, ShadowColor tints the dark side. Use in an Unlit graph, add Rim Light for the classic look. |

## Example scene

`Examples/Noise Examples.unity` shows the noises doing real jobs. Every example is a normal Shader Graph in `Examples/Shader Graphs` with a sticky note explaining it, and its colours and amounts are material properties. Rebuild the scene with Tools > HienaDev > Noise Library > **Build Example Scene**.

| Example | How it's made |
|---|---|
| Ground Fog | FBM Noise 3D on world position scrolled by Time, Smoothstep into patches; stacked transparent quads. |
| Lava | Flow Noise 2D boils in place, Voronoi Border adds glowing cracks; heat drives colour and Emission. |
| Water | Simplex Noise 3D moves the vertices, scrolled FBM Normal 2D for ripples, Caustics 2D for the light web. |
| Terrain | Ridged Noise 3D on world position lifts a grid into mountains; Smoothstep bands pick grass, rock and snow. |
| Dissolve | Perlin Noise 3D in object space against a Sine Time cut-off with Alpha Clip; the edge glows. |
| Marble | Marble 3D lerps a vein colour and a stone colour. |
| Wood | Wood 3D rings plus grain, with Normal From Height on the grain. |
| Cracked Mud | Voronoi 2D Border draws cracks, Cell gives each plate its own shade. |
| Brick Wall | Bricks 2D mask and per-brick colour, FBM grime, Value noise chips. |
| Hex Shield | Hex Cells 2D lines, a per-hex pulse from Cell + Time, Fresnel rim; unlit transparent. |
| Night Sky | Stars 3D and an FBM nebula read from the surface direction (works as a skybox too). |
| Rain Puddle | Ripples 2D through Normal From Height, masked into puddles by FBM. |
| PSX Dither Fade | Dither as the Alpha Clip threshold: pixel-pattern fades with no transparency sorting. |
| Clouds | Billow Noise 3D drifting on world position, cut into clouds by Smoothstep. |
| Wobbly Mushroom | Curl Noise 3D wobbles the vertices, Spots 2D paints the cap. |
| Hologram | White Noise 2D on world height for scan lines, Value noise on Time for flicker, Fresnel rim. |
| No-Tile Ground | Left half: a tiling texture sampled normally. Right half: the same texture through No-Tile Sample, no repeat. |
| Snowy Rock | Slope Mask finds the tops, Height Blend fills the low parts of Ridged rock with snow first. |
| Sunset Ramp | Color Ramp 5 with every colour editable on the material; Mode 1 gives toon bands. |
| SDF Badge | Ring, Star, Heart, and a Box and Circle melted together with SDF Combine. |
| Pebble Path | Tile Sampler scatters pebbles; Value shades each one, Distance makes the bump. |
| Shoreline Foam | Depth Fade: clear shallows and foam where the water touches the rocks (the scene camera has the depth texture on). |
| Proximity Reveal | Sphere Mask around a moving point lights up Hex Cells lines. |
| Snow Line | Height Mask puts snow above a world height with a noisy edge, Height Blend lays it into the rock. |
| Toon Sky | Color Ramp 3 in Mode 1: three hard toon bands. |
| SDF Signs | Shape Polygon turning, with a Shape Cross inside. |
| Gear | Radial Repeat copies one tooth around a circle; SDF Join adds the teeth and cuts a chamfered hex hole; SDF Bevel embosses it. |
| Cooldown Ring | Shape Arc filling with Time, a pie behind it and SDF Glow around it. |
| Embossed Emblem | A shield from a box and a triangle (SDF Join), shrunk with SDF Modify for the enamel, Mirror UV wings from one Bezier, SDF Bevel normals. |
| Radar HUD | Onion rings (SDF Modify), Segment cross hairs, a turning Arc sweep and Grid Repeat blips. |
| Kaleidoscope | Radial Repeat with Mirror, Twist Wave UV, Domain Warp through Color Ramp 5, framed by a hexagon outline. |
| Toon Character | Unlit graph: Toon Lighting (main light, shadows, bands) plus Rim Light on the lit side. |
| Windy Grass | Simple Wind sways the blades with gusts; each blade is a Shape Triangle used as Alpha Clip. |
| Billboard Sparkles | Billboard turns quads to the camera; a 4-point star with SDF Glow. |
| Conveyor and Fan | Panner scrolls a one-column Bricks belt, Rotator spins a Radial Repeat fan. |
| Retro Pixel Lava | Pixelate UV, Levels, Cheap Contrast and Luminance on Flow Noise, Color Ramp 5 in constant mode. |

## Tools & Shapes gallery

`Gallery/Tools & Shapes Gallery.unity` shows every Tools, Shapes, Utility and Lighting node on its own, one small Shader Graph each in `Gallery/Tools Graphs` (many animate, so press Play or turn on Always Refresh in the Scene view). Rebuild it with Tools > HienaDev > Noise Library > **Build Tools & Shapes Gallery**.

## Gallery

`Gallery/Noise Gallery.unity` shows every noise on its own (2D on quads, 3D on spheres). Rebuild it with Tools > HienaDev > Noise Library > **Build Gallery Scene**; **Check Sub Graphs** lists any graph that fails to compile.

## In your own shaders

All the code is in `HienaNoise.hlsl` (noises), `HienaTools.hlsl`, `HienaShapes.hlsl`, `HienaUtility.hlsl` and `HienaLighting.hlsl` (prefix `HT_`). In a hand-written URP shader:

```hlsl
#include "Assets/Samples/HienaDev Dev Tools/<version>/Noise Library/HienaNoise.hlsl"
float n; HN_FBM3D_float(positionWS, 0.2, 5, 2, 0.5, 0, n);
```

Or a Custom Function node (File mode) pointing at `HienaNoise.hlsl` with a name like `HN_Perlin2D`. The animated noises read `_TimeParameters.x`; `#define HN_TIME yourTime` before the include to drive them yourself.

Credits: 2D distance functions after Inigo Quilez (MIT) and hg_sdf by Mercury (MIT). Simplex noise from webgl-noise by Ashima Arts and Stefan Gustavson (MIT). PCG hashes from Jarzynski and Olano, "Hash Functions for GPU Rendering" (2020). Interleaved gradient noise from Jorge Jimenez (2014).
