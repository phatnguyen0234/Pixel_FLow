# PixelFlow3D

PixelFlow3D là một prototype game puzzle chiến thuật xây bằng Unity, nơi các chú pig di chuyển quanh conveyor, bắn projectile theo màu để phá toàn bộ block trên bàn chơi. Người chơi cần chọn đúng pig ở khu chờ hoặc queue preview để duy trì luồng bắn, tránh kẹt màu và hoàn thành level.

## Tính năng

- Gameplay match-color: pig chỉ bắn hiệu quả vào block cùng màu.
- Conveyor loop runtime: pig được thả lên đường chạy khép kín quanh board và tự động tìm mục tiêu trong tầm bắn.
- Hệ thống queue nhiều lớp: gồm waiting slots phía trước, hàng queue phía sau và queue preview hai làn để người chơi gọi pig tiếp theo.
- Targeting theo lane/edge: logic bắn ưu tiên block đầu hàng, theo hướng tiếp cận và theo layer đang còn lại trên board.
- Quản lý ammo và flow: mỗi pig có số đạn riêng, sau khi chạy đủ vòng có thể quay về slot nếu vẫn còn ammo.
- Kiểm tra thắng/thua: thắng khi xóa hết block, thua khi không còn cách sinh ra màu phù hợp để xử lý board.
- Cấu hình level linh hoạt: level có thể dựng từ `LevelConfig`, dữ liệu board hoặc scene anchors.

## Công nghệ

- `Unity 2022.3.62f3`
- `C#`
- `ScriptableObject` để cấu hình level, queue pig và dữ liệu board
- `Prefab` để quản lý các đối tượng runtime như pig, block, projectile, obstacle
- `Physics / Raycast` cho click input và kiểm tra bắn trúng mục tiêu

## Kiến trúc

Dự án được chia gọn thành 4 nhóm chính:

- `Core`: chứa điều phối trạng thái game, flow level và quản lý vòng đời runtime.
- `Data`: chứa dữ liệu level, queue pig, board layout và các cấu hình bằng `ScriptableObject`.
- `Gameplay`: chứa logic board, block, pig, projectile, conveyor và các thao tác tương tác trong màn chơi.
- `Systems`: chứa các hệ thống hỗ trợ như spawn queue, waiting slots, kiểm tra win/lose và nạp level.

Luồng chính của game:

- `PixelFlowBootstrap` là trung tâm khởi tạo scene runtime từ `PixelFlowLevelConfig`.
- `PixelFlowGameController` giữ trạng thái gameplay, quản lý block còn lại, target selection và HUD debug.
- `PixelFlowPigGenerator` quản lý waiting slots, queue chính và dispatch pig lên conveyor.
- `PixelFlowPigAgent` điều khiển di chuyển, bắn đạn, tiêu hao ammo và quay về slot.
- `PixelFlowInputManager` xử lý click chuột để thả pig từ slot hoặc queue preview.

## Giao diện game

Màn hình chơi có bố cục tối giản, tập trung vào 3 vùng chính:

- Trung tâm là board block, nơi các cột block màu được đặt theo lane và layer.
- Vòng ngoài là conveyor loop để pig di chuyển quanh board và tìm góc bắn phù hợp.
- Mép dưới là khu waiting slots và queue preview, nơi người chơi chọn pig tiếp theo để đưa vào flow.

Thông tin HUD ở góc trên hiển thị:

- `Blocks left`: số block còn lại.
- `Queue`: số pig còn trong hàng đợi.
- `Flow`: số pig đang chạy trên conveyor so với sức chứa tối đa.
- `Layer`: lớp block cao nhất còn lại.
- `Shots`: tổng số phát bắn đã thực hiện.

### Hình ảnh minh họa

Giai đoạn bắt đầu level:

![Gameplay start](Docs/Images/gameplay-start.png)

Giai đoạn đang vận hành, pig đã vào flow và ammo được hiển thị trực tiếp:

![Gameplay active](Docs/Images/gameplay-active.png)

Giai đoạn cuối level khi board gần được dọn sạch:

![Gameplay late game](Docs/Images/gameplay-late.png)

Màn hình chiến thắng sau khi xóa toàn bộ block:

![Gameplay win](Docs/Images/gameplay-win.png)
