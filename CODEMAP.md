# CODEMAP

Muc tieu cua file nay la giup doc lai repo theo flow chay thuc te, khong doc tung file mot cach ngau nhien.

## 1. Doc repo nay nhu the nao

Repo nay dang co 2 lop code chong nhau:

- `Assets/Scripts`: gameplay runtime chinh, dang chua phan logic nang nhat.
- `Assets/_Game`: lop architecture dieu phoi, wrapper, win/lose, level flow, board abstractions.

Hieu nhanh:

- Neu muon biet game "dang chay the nao", uu tien `Assets/Scripts`.
- Neu muon biet scene "load level, doi state, win/lose" ra sao, doc `Assets/_Game`.

Doc theo flow, khong doc theo folder.

## 2. Startup Flow

Thu tu runtime quan trong nhat:

1. `Assets/_Game/Systems/Level/LevelLoader.cs`
2. `Assets/Scripts/PixelFlowBootstrap.cs`
3. `Assets/Scripts/PixelFlowGameController.cs`
4. `Assets/Scripts/PixelFlowPigGenerator.cs`
5. `Assets/Scripts/PixelFlowInputManager.cs`

Flow thuc te:

1. `LevelLoader` lay `PixelFlowLevelConfig` tu `PixelFlowLevelDatabase`.
2. `LevelLoader` dua config cho `PixelFlowBootstrap`.
3. `PixelFlowBootstrap.BuildRuntimeScene()` dung runtime scene:
   - build blocks
   - build queue pigs
   - clear runtime cu neu can
   - configure `PixelFlowGameController`
   - configure `PixelFlowPigGenerator`
   - configure `PixelFlowQueuePreviewManager`
   - configure `PixelFlowInputManager`
   - spawn obstacles
   - frame camera
4. Sau do game chay chu yeu qua `PixelFlowGameController`, `PixelFlowPigAgent`, `PixelFlowPigGenerator`.

Neu chi duoc doc 2 file de hieu toan game, doc:

- `Assets/_Game/Systems/Level/LevelLoader.cs`
- `Assets/Scripts/PixelFlowBootstrap.cs`

## 3. Gameplay Loop

Day la vong lap chinh cua game:

1. Level sinh board + queue pig.
2. Player click vao pig trong waiting slot hoac queue preview.
3. `PixelFlowPigGenerator.TryDispatchPig()` dua pig vao conveyor.
4. `PixelFlowPigAgent` nhay vao track, chay quanh loop.
5. Khi den dung lane va trong tam ban, pig goi `PixelFlowGameController.FindTarget(...)`.
6. `PixelFlowGameController` chon block hop le theo mau, lane, layer, edge-facing rules.
7. `PixelFlowProjectile` bay toi block.
8. `PixelFlowBlock` bi tru mau / clear.
9. `PixelFlowGameController.NotifyBlockCleared()` cap nhat board state.
10. Het ammo thi pig despawn. Con ammo va du 1 lap thi pig co the quay lai waiting slot.
11. Het block thi win. Khong con cach xu ly board thi lose.

## 4. File Nao Quan Trong Nhat

### A. Runtime bootstrap

`Assets/Scripts/PixelFlowBootstrap.cs`

Day la file "dung the gioi":

- nhan `LevelConfig`
- quyet dinh board lay tu dau
- tao queue pig
- cau hinh controller, generator, input
- spawn obstacle
- setup preview anchors va camera

Neu thay mot doi tuong khong xuat hien dung, day thuong la diem bat dau de debug.

### B. Gameplay state trung tam

`Assets/Scripts/PixelFlowGameController.cs`

Day la file quan trong nhat repo.

No giu:

- danh sach block dang song
- danh sach pig dang chay
- targeting rules
- range, fire interval
- conveyor capacity
- win/lose state
- flow stuck detection

Nhung method dang doc ky nhat:

- `Configure(...)`
- `FindTarget(...)`
- `FindTargetRestrictedLayer(...)`
- `RegisterActivePig(...)`
- `NotifyBlockCleared(...)`
- `IsFlowStuck()`

### C. Queue va dispatch

`Assets/Scripts/PixelFlowPigGenerator.cs`

Tra loi cac cau hoi:

- waiting slots duoc gan the nao
- pig nao duoc tha len conveyor
- khi nao duoc dispatch tiep
- khi nao pig quay lai slot
- khi nao level deadlock

Method can doc:

- `Configure(...)`
- `TryDispatchPig(...)`
- `TryAutoDispatch()`
- `TryReturnPigToWaitingSlot(...)`
- `IsGuaranteedWinPossible(...)`

### D. Hanh vi cua mot pig

`Assets/Scripts/PixelFlowPigAgent.cs`

Day la state machine cua 1 pig:

- `InQueue`
- `InWaitingSlot`
- `JumpingToTrack`
- `Running`
- `Returning`
- `Exhausted`
- `Despawned`

Method can doc:

- `Dispatch(...)`
- `Update()`
- `MoveToTrackEntry()`
- `MoveAlongLoop(...)`
- `TryShoot()`
- `TryReturnToWaitingSlot()`
- `CompleteReturnToWaitingSlot()`

Muon hieu bug "pig dung im", "pig khong ban", "pig khong quay ve", thuong nam o day.

### E. Input

`Assets/Scripts/PixelFlowInputManager.cs`

Rat don gian:

- moi frame check mouse click
- raycast
- neu hit vao pig thi dispatch
- dong thoi goi `TryAutoDispatch()` neu auto finish mode bat

### F. Data level

`Assets/Scripts/PixelFlowLevelConfig.cs`
`Assets/Scripts/PixelFlowLevelDatabase.cs`

Hai file nay cho biet level duoc mo ta ra sao:

- so waiting slot
- conveyor capacity
- fire range / fire interval
- source cua board
- queue pigs
- obstacles

Neu gameplay "la" o 1 level cu the, check asset `LevelConfig` truoc.

### G. Win / Lose / level state

`Assets/_Game/Core/LevelFlowController.cs`
`Assets/_Game/Systems/WinLose/WinChecker.cs`
`Assets/_Game/Systems/WinLose/LoseChecker.cs`

Lop nay khong phai noi gameplay xay ra, ma la noi quan sat gameplay state va doi state scene:

- `Init`
- `Ready`
- `Playing`
- `Win`
- `Lose`

## 5. Data Flow

Map tam ly de doc:

- `PixelFlowLevelDatabase` -> chon level
- `PixelFlowLevelConfig` -> mo ta board + queue + rules
- `PixelFlowBootstrap` -> bien config thanh runtime objects
- `PixelFlowGameController` -> giu state gameplay trung tam
- `PixelFlowPigGenerator` -> quan ly dau vao cua pig
- `PixelFlowPigAgent` -> hanh vi runtime cua tung pig
- `PixelFlowProjectile` -> giai quyet phat ban
- `PixelFlowBlock` -> dich bi pha

## 6. Thu Tu Doc De De Hieu

Neu doc tu dau, di theo thu tu nay:

1. `README.md`
2. `Assets/_Game/Systems/Level/LevelLoader.cs`
3. `Assets/Scripts/PixelFlowBootstrap.cs`
4. `Assets/Scripts/PixelFlowLevelConfig.cs`
5. `Assets/Scripts/PixelFlowGameController.cs`
6. `Assets/Scripts/PixelFlowPigGenerator.cs`
7. `Assets/Scripts/PixelFlowPigAgent.cs`
8. `Assets/Scripts/PixelFlowInputManager.cs`
9. `Assets/Scripts/PixelFlowProjectile.cs`
10. `Assets/Scripts/PixelFlowBlock.cs`

Neu can them context:

11. `Assets/Scripts/PixelFlowConveyorLoop.cs`
12. `Assets/Scripts/PixelFlowQueuePreviewManager.cs`
13. `Assets/_Game/Core/LevelFlowController.cs`
14. `Assets/_Game/Systems/WinLose/WinChecker.cs`
15. `Assets/_Game/Systems/WinLose/LoseChecker.cs`

## 7. Doc Mot File The Nao

Moi file, chi can tra loi 3 cau:

1. File nay duoc ai goi?
2. File nay giu state gi?
3. File nay goi tiep ai?

Them 2 cau de debug nhanh:

4. File nay thay doi scene object nao?
5. File nay co `Update()`, `Awake()`, `Start()`, trigger, hay coroutine nao?

## 8. Nhung Cho De Gay Nhieu Nhat

### A. Hai he thong cung ton tai

`Assets/_Game` trong dep hon, nhung gameplay logic chinh van nam kha nhieu o `Assets/Scripts`.

Dung gia dinh rang code nam trong `_Game` la full source of truth.

### B. `PixelFlowGameController` qua to

File nay dang om qua nhieu trach nhiem:

- board state
- targeting
- win/lose
- pig capacity
- flow stuck
- HUD debug

Doc file nay theo nhom method, khong doc line by line tu tren xuong.

### C. Runtime build khong nam o scene object co dinh

Nhieu object duoc sinh trong `BuildRuntimeScene()`, nen nhin scene editor khong phai luc nao cung thay du.

### D. Queue preview va waiting slot la hai lop khac nhau

De nham lan:

- waiting slot = pig dang san sang click o hang truoc
- queue preview = pig sap duoc refill / du tru o sau

## 9. Nen Bo Qua Gi Luc Dau

Ban dau bo qua:

- `Library/`
- `Temp/`
- `Logs/`
- `obj/`
- `Assets/TextMesh Pro/`
- cac file `.meta`
- cac wrapper rat mong trong `_Game` neu chua can

## 10. Cach Hoc Lai Repo Nay Nhanh Nhat

Quy trinh de xai:

1. Mo scene `Main`.
2. Tim object co `LevelLoader` va `PixelFlowBootstrap`.
3. Tu Inspector, lan theo tung serialized reference.
4. Moi khi mo mot script, viet 1 dong note cho file do.
5. Khi gap bug, trace theo object flow thay vi grep ca repo.

Format note nen dung:

- `File`: vai tro chinh
- input:
- output:
- state:
- duoc goi boi:
- goi tiep:

## 11. Neu Muon Refactor Sau Nay

Thu tu tach hop ly:

1. tach targeting khoi `PixelFlowGameController`
2. tach win/lose detection khoi gameplay controller
3. tach queue/waiting slot orchestration thanh module rieng
4. quyet dinh ro file nao la legacy, file nao la source of truth

Khong nen refactor truoc khi da co codemap va debug flow ro rang.
