# FEATURE FLOWMAP

Muc tieu cua file nay la giup doc du an theo tung tinh nang gameplay, thay vi doc theo folder hay doc tung file ngau nhien.

Repo nay co 2 lop code chong nhau:

- `Assets/Scripts`: gameplay runtime chinh, chua phan logic nang nhat.
- `Assets/_Game`: lop architecture dieu phoi, state, win/lose va load level.

Neu muon hieu game dang chay the nao, doc theo cac flow ben duoi.

## 1. Load Level

Tinh nang nay tra loi cau hoi: level nao duoc chon, config di vao runtime bang cach nao?

Doc theo thu tu:

1. `Assets/_Game/Systems/Level/LevelLoader.cs`
2. `Assets/Scripts/PixelFlowLevelDatabase.cs`
3. `Assets/Scripts/PixelFlowLevelConfig.cs`
4. `Assets/Level/Level_01.asset`, `Level_02.asset`, ...

Flow:

```text
LevelLoader
-> lay PixelFlowLevelConfig tu PixelFlowLevelDatabase
-> bootstrap.SetLevelConfig(config)
-> bootstrap.BuildRuntimeScene()
```

Can hieu:

- `LevelLoader` khong tu tao gameplay.
- No chi chon level va day config cho `PixelFlowBootstrap`.
- Neu level khong load dung, bat dau debug tu `LevelLoader` va `PixelFlowLevelDatabase`.

## 2. Build Runtime Scene

Tinh nang nay tra loi cau hoi: scene that duoc dung ra tu config the nao?

Doc theo thu tu:

1. `Assets/Scripts/PixelFlowBootstrap.cs`
2. `Assets/Scripts/PixelFlowBoardData.cs`
3. `Assets/PixelFlowBlockSlot.cs`

Flow:

```text
PixelFlowBootstrap.BuildRuntimeScene()
-> BuildLevelBlocks()
-> BuildQueueColumnsFromConfig()
-> ClearRuntimeScene()
-> gameController.Configure(...)
-> pigGenerator.Configure(...)
-> queuePreviewManager.SetupRuntime(...)
-> inputManager.Configure(...)
-> SpawnObstaclesFromConfig(...)
```

Can hieu:

- Nhieu object khong nam san trong scene.
- Chung duoc sinh runtime trong `BuildRuntimeScene()`.
- Nhin Unity Hierarchy truoc khi Play chua chac thay du object gameplay.
- Neu object khong xuat hien, sai prefab, sai queue, sai block spawn, debug tu `PixelFlowBootstrap`.

## 3. Board Va Block

Tinh nang nay tra loi cau hoi: block duoc sinh, bi ban, bi clear the nao?

Doc theo thu tu:

1. `Assets/Scripts/PixelFlowGameController.cs`
2. `Assets/Scripts/PixelFlowBlock.cs`
3. `Assets/Scripts/PixelFlowBoardData.cs`

Flow:

```text
Bootstrap tao danh sach PixelFlowBlockSpawn
-> gameController.Configure(blockSpawns)
-> PixelFlowBlock.Create(...)
-> block nam trong list blocks cua GameController
-> projectile hit block
-> block mat health / clear
-> gameController.NotifyBlockCleared(block)
```

Can hieu:

- `PixelFlowGameController` giu danh sach block con song.
- Muon biet con bao nhieu block, win chua, target nao hop le, thuong se quay ve file nay.
- `PixelFlowBlock` nen duoc doc nhu object runtime cua tung block, khong phai noi dieu phoi gameplay.

## 4. Queue, Waiting Slot, Preview

Tinh nang nay tra loi cau hoi: pig nam o dau truoc khi chay?

Doc theo thu tu:

1. `Assets/Scripts/PixelFlowPigGenerator.cs`
2. `Assets/Scripts/PixelFlowQueuePreviewManager.cs`
3. `Assets/Scripts/PixelFlowWaitingSlot.cs`
4. `Assets/Scripts/PixelFlowQueueColumnController.cs`

Flow:

```text
LevelConfig.previewQueue / pigQueue
-> Bootstrap.BuildQueueColumnsFromConfig()
-> QueuePreviewManager.SetupRuntime(...)
-> PigGenerator.Configure(waitingSlotsRoot, ...)
-> player click pig
-> PigGenerator.TryDispatchPig(pig)
```

Can phan biet:

- `waiting slot`: pig o hang truoc, san sang click.
- `queue preview`: pig phia sau, dung de refill / hien thi hang tiep theo.
- Logic co duoc dispatch pig hay khong nam trong `PixelFlowPigGenerator`.

## 5. Input Va Dispatch Pig

Tinh nang nay tra loi cau hoi: click chuot vao pig thi chuyen gi xay ra?

Doc theo thu tu:

1. `Assets/Scripts/PixelFlowInputManager.cs`
2. `Assets/Scripts/PixelFlowPigGenerator.cs`
3. `Assets/Scripts/PixelFlowPigAgent.cs`

Flow:

```text
InputManager.Update()
-> mouse click
-> Physics.Raycast
-> tim PixelFlowPigAgent
-> pigGenerator.TryDispatchPig(pig)
-> pig.Dispatch(controller)
-> pig nhay vao conveyor
```

Can hieu:

- `PixelFlowInputManager` rat mong.
- No chi doc input, raycast, roi goi `PixelFlowPigGenerator`.
- Neu click khong co tac dung, debug theo thu tu: camera input, collider cua pig, raycast, `TryDispatchPig`.

## 6. Pig Chay Va Ban

Tinh nang nay la gameplay loop chinh.

Doc theo thu tu:

1. `Assets/Scripts/PixelFlowPigAgent.cs`
2. `Assets/Scripts/PixelFlowConveyorLoop.cs`
3. `Assets/Scripts/PixelFlowGameController.cs`
4. `Assets/Scripts/PixelFlowProjectile.cs`

Flow:

```text
PigAgent.Dispatch()
-> MoveToTrackEntry()
-> RegisterActivePig()
-> MoveAlongLoop()
-> TryShoot()
-> gameController.FindTarget(color, position, range)
-> gameController.SpawnProjectile(...)
-> Projectile bay toi block
-> block nhan damage
```

Can hieu:

- `PixelFlowPigAgent` quyet dinh khi nao pig di chuyen, khi nao pig ban.
- `PixelFlowGameController` quyet dinh block nao duoc chon lam target.
- `PixelFlowProjectile` xu ly dan bay va gay damage.
- `PixelFlowConveyorLoop` mo ta duong chay cua pig.

## 7. Targeting, Win, Lose

Tinh nang nay tra loi cau hoi: vi sao pig ban block nay, thang/thua khi nao?

Doc theo thu tu:

1. `Assets/Scripts/PixelFlowGameController.cs`
2. `Assets/_Game/Systems/WinLose/WinChecker.cs`
3. `Assets/_Game/Systems/WinLose/LoseChecker.cs`
4. `Assets/_Game/Core/LevelFlowController.cs`

Flow targeting:

```text
PigAgent.TryShoot()
-> GameController.FindTarget(...)
-> FindGridRayTarget()
-> FindEdgeFacingTarget()
-> ScanRowFromLeft/Right hoac ScanColumnFromTop/Bottom
-> tra ve block hop le
```

Flow win/lose:

```text
GameController.Update()
-> neu blocks.Count == 0: Win
-> neu IsFlowStuck(): Lose

WinChecker / LoseChecker
-> doc trang thai tu GameController
-> panel/controller doi UI state
```

Can hieu:

- `PixelFlowGameController` dang om nhieu trach nhiem: targeting, block state, active pigs, win/lose, debug HUD.
- Khi doc file nay, doc theo nhom method.
- Khong nen doc tu tren xuong mot mach.

## 8. Debug Gia Lap De Hieu Du An

Sau khi doc cac flow tren, hay tu trace mot vong gameplay bang 8 cau hoi:

1. `Level_01` duoc load tu dau?
2. Block duoc tao o dau?
3. Pig dau tien xuat hien o dau?
4. Click pig di qua ham nao?
5. Pig vao conveyor bang ham nao?
6. Pig chon target bang ham nao?
7. Block bi clear goi ham nao?
8. Win duoc set o dau?

Tra loi duoc 8 cau nay la da hieu phan loi cua du an.

## 9. Nen Bo Qua Luc Dau

Luc moi doc, tam bo qua:

- `Library/`
- `Temp/`
- `Logs/`
- `obj/`
- `Assets/TextMesh Pro/`
- cac file `.meta`
- cac wrapper mong trong `Assets/_Game` neu chua can toi flow chinh

## 10. Ghi Chu Khi Doc Moi File

Moi file chi can viet note ngan theo format:

```text
File:
Vai tro:
Input:
Output:
State giu lai:
Duoc goi boi:
Goi tiep:
Debug khi:
```

Dung format nay de tranh cam giac "doc roi nhung khong nho gi".
