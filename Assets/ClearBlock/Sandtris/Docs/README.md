# ClearBlock Sandtris Demo

Unity version used by this project: **2022.3.62f3 LTS**.

This demo is a 2D URP/WebGL-ready prototype for a Sandtris-style falling piece game:

- Board size is configurable in `GridManager` (`6 x 12` by default).
- Each falling piece has one animal tile at the bottom and cover tiles generated only above it.
- `PieceSpawner` exposes `coverLayerCount`, `minTilesPerLayer`, and `maxTilesPerLayer` in the Inspector.
- Every cover layer is one contiguous row; it always overlaps the layer below by at least one column so the whole piece stays connected.
- Cover tile ids are still random and independent; color is the placeholder id signal.
- A locked animal eats all connected neighboring cover tiles with the same id, then disappears.
- Eating/removal effects use a slower pop, wobble, fade, and stagger so clusters resolve in visible steps.
- If it eats nothing, the animal still disappears and all cover tiles in the falling shape enter the grid.
- Remaining cover tiles collapse downward after each resolution with eased movement and a small settle squash.
- Locking snaps every released tile back to its exact grid world position before it enters the grid.
- Keyboard input: `A/D` or arrow keys move; holding left/right repeats movement after a short delay. `Down`/`S` soft-drops, `Space` hard-drops.
- Falling pieces use DOTween movement with separate Inspector tuning for horizontal move, normal fall, soft drop, hard drop, lock delay, and squash. Hard drop locks through a coroutine instead of relying on tween completion callbacks, so gameplay continues even if presentation tweens are interrupted.
- Tiles intentionally have no text labels; animal tiles use a white border.
- Tile ids use the `GridManager.idSprites` array; the demo scene fills ids `0..3` with `tile_00.png` through `tile_03.png`.
- Next-piece preview has a Tetris-style framed box. Adjust `boxSize`, `previewPadding`, and `contentScale` on `NextPiecePreview` to resize the box and its tiles.
- UI includes score, speed level, next-piece preview, game over, and restart.
- Board movement feedback uses DOTween: normal horizontal moves only nudge the board very lightly, pushing into the left/right wall plays a clearer side shake, and hard drops use a shorter downward impact with particles. Tiles snap back to the logical grid when the feedback settles.
- `background_video.mp4` in `Assets/ClearBlock/Sandtris/Art` is used as the animated full-camera background. `BackgroundVideoFitter` adds a configurable dim overlay so gameplay stays readable. The builder also copies the video to `Assets/StreamingAssets/background_video.mp4` for WebGL URL playback; `background.jpg` remains as the loading/fallback image.
- Runtime and WebGL settings target a fixed portrait resolution of `1080 x 1920`; the camera is centered on the board for that aspect.

## Generate the demo scene

Open the project in Unity, then choose:

`ClearBlock > Sandtris > Build Demo Scene`

This creates:

- `Assets/ClearBlock/Sandtris/Art/Square.png`
- `Assets/ClearBlock/Sandtris/Prefabs/TileView.prefab`
- `Assets/ClearBlock/Sandtris/Prefabs/FallingPiece.prefab`
- `Assets/Scenes/SandtrisDemo.unity`

It also adds `SandtrisDemo.unity` to Build Settings.

Generated scene hierarchy:

```text
Sandtris Game
  Board Visuals
  Locked Tiles
  Active Piece
  Effects
  Grid Manager        (GridManager)
  Services            (MatchService, GravityService, ScoreManager, PieceSpawner)
  Board Feedback      (BoardFeedback, hard-drop particles)
  Background          (SpriteRenderer, BackgroundFitter, BackgroundVideoFitter)
  Next Piece Preview  (NextPiecePreview)
  Canvas              (Score, level, next label, game-over panel, restart button)
  EventSystem
  Game Manager        (GameManager)
Main Camera
Global Light 2D
```

## WebGL

Use:

`ClearBlock > Sandtris > Configure WebGL Build Target`

or:

`ClearBlock > Sandtris > Build WebGL Demo`

The WebGL build output path is `Builds/WebGL`.
