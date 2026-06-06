# PixelFlow3D

PixelFlow3D is a Unity puzzle-strategy prototype where colored pigs move around a conveyor loop and fire matching projectiles to clear the board. The player must choose the right pig from the waiting slots or queue preview to maintain flow, avoid color lockups, and finish each level.

## Features

- Match-color gameplay: pigs only damage blocks of the same color.
- Conveyor loop runtime: pigs circulate around the board and automatically search for valid targets in range.
- Multi-layer queue system: includes front waiting slots, a main queue, and queue preview for upcoming pigs.
- Lane and edge targeting: firing logic prioritizes reachable front blocks based on approach direction and remaining layers.
- Ammo and flow management: each pig has limited ammo and can return to a slot after a loop if ammo remains.
- Win/lose checks: win by clearing all blocks, lose when a pig tries to return but all waiting slots are already occupied, and all pigs in the waiting slots can no longer hit the front-most blocks on the board.
- Flexible level setup: levels can be built from `LevelConfig`, board data, or scene anchors.

## Technology

- `Unity 2022.3.62f3`
- `C#`
- `ScriptableObject` for level setup, pig queue data, and board data
- `Prefab`-based runtime objects for pigs, blocks, projectiles, and obstacles
- `Physics / Raycast` for click input and hit validation

## Architecture

The project is organized into 4 main groups:

- `Core`: game state, level flow, and runtime orchestration
- `Data`: level data, pig queue data, board layout, and `ScriptableObject` configuration
- `Gameplay`: board, block, pig, projectile, conveyor, and scene interaction logic
- `Systems`: spawning, waiting slots, win/lose checks, and level loading

Main game flow:

- `PixelFlowBootstrap` initializes the runtime scene from `PixelFlowLevelConfig`.
- `PixelFlowGameController` manages gameplay state, remaining blocks, target selection, and debug HUD.
- `PixelFlowPigGenerator` controls waiting slots, the main queue, and pig dispatch onto the conveyor.
- `PixelFlowPigAgent` handles movement, shooting, ammo usage, and returning to a slot.
- `PixelFlowInputManager` processes mouse input for deploying pigs from slots or queue preview.

## Game Interface

The play screen is centered around 3 main zones:

- The middle area is the block board, where colored block columns are arranged by lane and layer.
- The outer ring is the conveyor loop, where pigs move around the board and look for shooting angles.
- The bottom area contains waiting slots and queue preview, where the player chooses the next pig to send into the flow.

HUD information shown at the top:

- `Blocks left`: remaining block count
- `Queue`: remaining pigs in the queue
- `Flow`: pigs currently running on the conveyor versus max capacity
- `Layer`: highest remaining block layer
- `Shots`: total shots fired

## Screenshots

Level 1:

Opening board state:

![Level 1 Start](Docs/Images/level-1-start.png)

Early active flow:

![Level 1 Active](Docs/Images/level-1-active.png)

Mid-level fragmented board:

![Level 1 Mid](Docs/Images/level-1-mid.png)

Late cleanup state:

![Level 1 Late](Docs/Images/level-1-late.png)

Level 2:

Opening spiral layout:

![Level 2 Start](Docs/Images/level-2-start.png)

Active spiral clear:

![Level 2 Active](Docs/Images/level-2-active.png)

Late spiral cleanup:

![Level 2 Late](Docs/Images/level-2-late.png)

Level 3:

Opening multi-color pattern:

![Level 3 Start](Docs/Images/level-3-start.png)
