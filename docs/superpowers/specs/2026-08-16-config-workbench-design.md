# Bàn Công Cụ Config (Config Workbench) — Thiết kế

**Ngày:** 2026-08-16
**Trạng thái:** Chờ chủ dự án soát
**Người yêu cầu:** Chủ dự án

---

## 1. Bối cảnh & vấn đề

Toàn bộ dữ liệu vận hành của game nằm ở 5 file JSON trong `Server/data/`
(`roster.json`, `stages.json`, `scenario.json`, `stage_*.json`). Hiện không có công cụ
nào — muốn sửa phải mở Notepad gõ tay.

Chủ dự án nêu hai vấn đề:

> "Đội hình tôi muốn thế nào thì trên server config kiểu dạng đội hình đó mà.
> Có cố định 1 loại đội hình cánh cung hay gì đâu nhỉ."

> "Tôi muốn có thư viện đội hình xong rồi trên server tôi có thể sửa nó dưới dạng
> json hoặc là tool. Để có thể linh động nhiều dạng đội hình."

> "Bàn giao cho người ta thì người ta có thể dễ dàng config và làm mọi thứ."

Ba khiếm khuyết cụ thể của hiện trạng:

**(a) Đội hình bị nhốt trong enum.** `Assets/Ctxd/Battle/Sim/Formation.cs:8` —
`enum RowShape { HangNgang, CanhCung, CanhTrai, CanhPhai }`. Chỉ 4 dáng, thêm dáng
thứ 5 phải sửa C# ở cả server lẫn client rồi biên dịch lại. Không thể "sửa mọi thứ
từ server".

**(b) Fallback im lặng khắp nơi.** `Server/ScenarioLoader.cs:72`:

```csharp
private static T P<T>(string s, T fallback) where T : struct
    => Enum.TryParse<T>(s, true, out var v) ? v : fallback;
```

Gõ `"BoBinh"` thay vì `"ThuongBinh"` → im lặng thành `ThuongBinh`. Gõ sai `Scope` →
im lặng thành `EnemyActive`, chiêu nhắm sai mục tiêu mà không báo gì. Với người
được bàn giao, đây là nguồn mất thời gian lớn nhất: game vẫn chạy, chỉ là sai.

**(c) Bề mặt config rộng nhưng không có tài liệu.** ~30 trường cho tướng, ~15 cho
chiến pháp, ~15 cho rule-engine, ~10 cho màn chơi. Không bảng tra cứu nào.

### Hạ tầng đã có sẵn (dùng lại được)

- `Combatant.FormationId` (`Assets/Ctxd/Battle/Sim/Combatant.cs:27`) và
  `CombatantSnapshot.FormationId` (`Snapshots.cs:42`) **đã tồn tại trên wire nhưng
  server chưa bao giờ điền**. Dùng lại được, không phải đổi giao thức.
- `FormationDefinition` (`Assets/Ctxd/Data/FormationDefinition.cs`) + 3 asset mẫu
  (`phongthi`, `nhanhanh`, `phuongvien`) — mô hình đội hình cũ dạng ScriptableObject,
  **không nối vào đường server**, mang thêm hệ số thưởng chỉ số (`normalAtkMult`…).
  Ý tưởng "đội hình cho buff" lấy từ đây.
- `enum Ctxd.Data.RowShape { Line, Arc, Wedge, Column, Square }`
  (`CtxdDefinition.cs:13`) — **code chết**, trùng tên với `Ctxd.Battle.Sim.RowShape`
  gây nhầm lẫn khi qualify.
- `CtxdSpriteIndex` (626 mục) + `CtxdArt` (`Assets/Ctxd/UI/CtxdSkin.cs`) — tra sprite
  theo tên, dùng cho phần xem trước art thật và chọn ngoại hình.
- 5 công cụ Editor sẵn có (`Assets/Ctxd/Editor/*Forge.cs`), tất cả đều là hàm tĩnh gắn
  menu `CTXD/…`, **chưa có `EditorWindow` nào**.

---

## 2. Mục tiêu

1. **Đội hình hoàn toàn data-driven** — thư viện đội hình dùng chung, mỗi đội hình là
   danh sách ô có toạ độ tự do. Thêm dáng mới = sửa JSON, **không sửa code, không biên
   dịch lại**.
2. **Bộ công cụ trong Unity Editor** phủ 4 mảng: xếp đội hình, tướng & chiến pháp, màn
   chơi & địa hình, FX & ngoại hình.
3. **Chấm dứt fallback im lặng** — tool chỉ cho chọn từ danh sách hợp lệ; kèm bộ soát
   lỗi quét toàn bộ `Server/data/`.
4. **Bàn giao được** — sinh tài liệu tra cứu tiếng Việt từ chính bảng mô tả trường.

### Không phải mục tiêu (đợt này)

- Ngôn ngữ công thức nhúng trong JSON (`"Dmg = Atk*1.8 - Def*0.5"`). Chủ dự án đã cân
  nhắc và gạt — thêm sau nếu thực sự thiếu.
- Bỏ enum của **hành vi** (`ActionKind`, `ConditionKind`, `TacticEffectKind`). Chúng
  trỏ tới code thi hành thật; đã có sẵn nền rule-engine ghép được (chốt 2026-07-23).
- Bỏ enum `Terrain` / `TroopType`. Tool sẽ cho chọn từ danh sách (hết gõ sai), nhưng
  chúng vẫn là enum trong sim. Chuyển thành bảng dữ liệu là việc riêng, thấy rõ đường
  đi nhưng chưa làm đợt này.
- Sửa dữ liệu khi trận **đang chạy** (hot-reload vào server sống).

---

## 3. Quyết định thiết kế cốt lõi

### 3.1 Đội hình = danh sách ô, không phải kiểu

Mọi dáng đội hình hiện tại đều quy về **một biến** trong
`BattleSideField.ApplyStateInternal` (`Assets/Ctxd/Battle/BattleSideField.cs:185-205`):

```csharp
Vector2 target;                                    // ← toàn bộ "hình dạng" nằm ở đây
target = _rowAxis * rowSlot + _groupAxis * (gi - (row.Groups.Count - 1) * 0.5f);
if (row.Shape == RowShape.CanhCung && rowSlot == 0 && ...)
    target -= _rowAxis * (bowDepth * (1f - tt * tt));
```

Enum chỉ là mấy công thức tính ra `target`. Cho phép dữ liệu **nói thẳng `target` là
bao nhiêu** thì enum trở thành thừa.

### 3.2 `Y` là ĐỘ LỆCH so với vị trí hàng, không phải toạ độ tuyệt đối

Đây là điểm dễ sai nhất. Hành vi hiện có (chủ dự án đã đính chính 2026-07-29): hàng
đầu chết thì **hàng sau dồn lên**. Cơ chế: `rowSlotOf[]` chỉ đánh số các hàng còn
sống, nên hàng 1 nhận slot 0 và `MoveCell` tween nó tiến lên.

Nếu `Y` là tuyệt đối, hàng sau sẽ đứng ì tại chỗ khi hàng trước chết — phá hành vi đó.

**Quyết định:** vị trí vẽ tính bằng

```
target = _groupAxis * X + _rowAxis * (rowSlot + Y)
```

trong đó `rowSlot` vẫn là slot chiều sâu của hàng còn sống. Nghĩa là `Y` là "lệch
nông/sâu so với vạch của hàng mình". Hàng dồn lên vẫn hoạt động nguyên vẹn, mà ô vẫn
được đặt tự do quanh vạch đó (kể cả `Y` âm = nhô lên trước).

**Ngoại lệ — ô neo:** ô bật `"Neo": true` thì vẽ ở toạ độ tuyệt đối `(X, Y)`, **không**
chiếm slot chiều sâu, và diễn hoạt như hàng đầu. Đây là cách tái hiện `CanhTrai`/
`CanhPhai` (hai cánh đứng bên hông, luôn giao tranh) mà không cần enum.

### 3.3 Hàng logic tách khỏi vị trí vẽ

`Row` trong dữ liệu đội hình là **hàng logic** — chỉ dùng cho luật đánh nhau (hàng 0
chịu đòn trước; sạch thì hàng 1 lên). Nó **không** quy định ô đứng ở đâu.

Nhờ tách bạch này, sim vẫn nhận đúng cấu trúc `List<Row>` như hôm nay và đánh nhau y
hệt; chỉ client vẽ khác đi. **Không có test sim nào phải sửa.**

### 3.4 Thế chờ và thế chiến

Chủ dự án yêu cầu đội hình **đổi khi giao tranh** (kế thừa ý `defaultShape` /
`engagedShape` của `FormationDefinition` cũ; chính logic cánh cung hiện tại đang làm
điều đó — hàng sau thẳng, tiến lên hàng đầu mới cong).

**Ràng buộc vật lý:** mỗi ô **là một túi máu** (`Group.Soldiers` chính là HP). Thế
chiến không thể là một đội hình *khác* có số ô khác, vì lúc chuyển thế sẽ phải đẻ thêm
hoặc gộp túi máu giữa trận — không có ngữ nghĩa hợp lý cho việc đó. Số ô buộc phải giữ
nguyên; **chỉ vị trí được đổi**.

**Quyết định:** thế chiến là *lớp phủ vị trí* trong cùng một đội hình, không phải một
đội hình rời. Mỗi ô có thêm `EX`/`EY`. Không cần `EngagedFormationId`, không thể lệch
số ô, bộ soát lỗi không phải canh ràng buộc chéo giữa hai file.

Ô nào không khai `EX`/`EY` → giữ nguyên `X`/`Y` khi giao tranh (đứng yên).

Chuyển thế do **client** quyết theo `rowSlot`, tái dùng đúng đường tween `MoveCell` đã
có — hàng tiến lên tuyến đầu tự trượt sang thế chiến, hàng lùi về tự trượt lại. Đây
cũng là ngữ nghĩa `engagedShape` mà cánh cung đang dùng, nay tổng quát hoá cho mọi dáng.

### 3.5 Nguồn sự thật là JSON ở `Server/data/`

Chủ dự án yêu cầu "sửa trên server". `FormationDefinition` (ScriptableObject) trở
thành di sản: giữ file để không vỡ tham chiếu, đánh dấu `[Obsolete]`, không nối vào
đường server. Enum chết `Ctxd.Data.RowShape` xoá được sau đó.

---

## 4. Lược đồ `Server/data/formations.json`

```jsonc
{
  "Formations": [
    {
      "Id": "muiten",                      // bắt buộc, duy nhất, dùng làm FormationId
      "Name": "Mũi Tên Xung Phá",          // tên hiển thị (tool + có thể lên UI game)
      "Desc": "Nhọn đầu, xoè đuôi — phá trận chính diện",

      // Thưởng chỉ số khi dùng đội hình này (kế thừa ý FormationDefinition cũ).
      // Bỏ trống = 1.0 (không thưởng).
      "NormalAtkMult": 1.10,
      "NormalDefMult": 0.95,
      "TacticAtkMult": 1.0,
      "TacticDefMult": 1.0,
      "FavouredTroops": [ "KyBinh" ],      // binh chủng hợp đội hình (dùng cho gợi ý/UI)

      "Cells": [
        { "X":  0.0, "Y": -0.8, "Row": 0 },
        { "X": -1.0, "Y":  0.0, "Row": 0 },
        { "X":  1.0, "Y":  0.0, "Row": 0 },
        { "X": -2.0, "Y":  1.0, "Row": 1, "Troop": "CungBinh" },
        { "X":  2.0, "Y":  1.0, "Row": 1, "Troop": "CungBinh" },
        { "X":  0.0, "Y":  1.6, "Row": 2, "Troop": "ChienXa",
          "Scale": 1.5, "VisualId": "43", "SpriteCols": 1, "SpriteRows": 1 },
        { "X": -3.2, "Y":  0.0, "Row": 0, "Neo": true }
      ]
    }
  ]
}
```

### Bảng trường — đội hình

| Trường | Kiểu | Mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | string | *bắt buộc* | Khoá duy nhất; `GeneralDto.FormationId` trỏ tới đây |
| `Name` | string | `Id` | Tên hiển thị |
| `Desc` | string | `""` | Mô tả một dòng |
| `NormalAtkMult` … `TacticDefMult` | double | 1.0 | Hệ số nhân chỉ số |
| `FavouredTroops` | string[] | null | Binh chủng hợp (gợi ý, chưa ảnh hưởng số liệu) |
| `Cells` | Cell[] | *bắt buộc, ≥1* | Danh sách ô |

### Bảng trường — ô (`Cell`)

| Trường | Kiểu | Mặc định | Ý nghĩa |
|---|---|---|---|
| `X` | float | 0 | Lệch ngang. Đơn vị = 1 khoảng cách nhóm (`groupSpacing`) |
| `Y` | float | 0 | Lệch nông/sâu **so với vạch hàng**. Âm = nhô về phía địch |
| `EX` / `EY` | float? | null → dùng `X`/`Y` | Vị trí khi **giáp lá cà** (`rowSlot == 0`). Xem 3.4 |
| `Row` | int | 0 | **Hàng logic** cho luật đánh. Nhiều ô cùng `Row` = cùng một hàng chiến đấu |
| `Neo` | bool | false | true → toạ độ tuyệt đối, không chiếm slot chiều sâu, diễn hoạt như hàng đầu |
| `Troop` | string | của tướng | `KyBinh`\|`ThuongBinh`\|`CungBinh`\|`ChienXa`\|`MuuSi` |
| `VisualId` | string | theo binh chủng | `UnitVisualDefinition.unitId`, vd `"43"` |
| `Scale` | float | 0 → 1× | Nhân lên `unitScale` của sân |
| `SpriteCols` / `SpriteRows` | int | 0 → 3×2 | Số sprite trong ô. Đặt 1/1 cho một hình đơn |
| `Weight` | float | 0 → 1.0 | Tỉ trọng chia binh lực. Xem 4.1 |

### 4.1 Chia binh lực cho ô

Hiện tại `FormationBuilder.FromLayout` chia **đều** tổng binh cho mọi nhóm
(`Formation.cs:103`). Giữ nguyên hành vi đó làm mặc định.

`Weight` cho phép chia lệch: ô nhận `TroopCapacity × (Weight / Σ Weight)`. Bỏ trống
toàn bộ → mọi ô `Weight = 1` → chia đều, **giống hệt hôm nay**. Phần dư chia theo thứ
tự ô như logic `remainder` hiện có, để kết quả tất định (test dựa vào tính tất định
này).

### 4.2 Bốn dáng cũ thành mục dựng sẵn

Sinh sẵn 4 đội hình trong thư viện, tái hiện đúng công thức hiện hành, để (a) tương
thích, (b) người dùng mở ra xem "cánh cung thật ra là toạ độ gì" rồi sửa tự do:

| Id | Tái hiện | Ghi chú |
|---|---|---|
| `hangngang` | `RowShape.HangNgang` | `X = gi - (n-1)/2`, `Y = 0` |
| `canhcung` | `RowShape.CanhCung` | `X = gi - (n-1)/2`, `Y = 0`; **`EX = X`, `EY = -bowDepth × (1 - t²)`**, `t ∈ [-1,1]`, `bowDepth` mặc định 0.55 |
| `canhtrai` | `RowShape.CanhTrai` | `Neo: true`, `X = -wingOffset` (2.4), `Y = gi × 0.8` |
| `canhphai` | `RowShape.CanhPhai` | như trên, `X = +wingOffset` |

Chú ý `canhcung` dùng `EX`/`EY`: nó tái hiện **chính xác** ngữ nghĩa hiện hành — hàng
sau đứng thẳng, chỉ hàng đang giao tranh mới cong. Đây là bằng chứng cho thấy cơ chế
thế chờ/thế chiến ở 3.4 đủ sức biểu đạt logic cũ mà không cần enum.

Sinh bằng lệnh menu `CTXD ▸ Config ▸ Sinh đội hình dựng sẵn` để công thức nằm trong
code một chỗ, không chép tay ra JSON sai số.

**Lưu ý:** dáng `canhcung` hiện còn kéo theo `arcMode` — lính *trong* một nhóm dàn dọc
đường cung thay vì xếp khối 3×2 (`BattleSideField.cs:320`). Đây là cách xếp *sprite bên
trong ô*, khác với vị trí *của ô*. Xem 5.3.

---

## 5. Thay đổi kỹ thuật

### 5.1 Server

**`Server/data/formations.json`** — file mới.

**`Server/ScenarioLoader.cs`:**
- Thêm `FormationLibraryDto` + `FormationDto` + `CellDto`.
- `LoadFormations()` — đọc, cache theo `Id`; thiếu file → thư viện rỗng (không lỗi).
- `GeneralDto` thêm `public string FormationId;`
- Trong `ToCombatant`: nếu `FormationId` khai và tra được → dựng đội hình bằng
  `FormationBuilder.FromCells(cells, TroopCapacity, troopMặcĐịnh, style)`. Nếu không →
  đường cũ (`Formation` layout, rồi `Rows`×`GroupsPerRow` uniform).
- Điền `Combatant.FormationId` (trường đã có, chưa ai dùng).
- Áp hệ số thưởng chỉ số của đội hình lên `GeneralStats`.

**`Assets/Ctxd/Battle/Sim/Formation.cs`:**
- `Group` thêm `public float Ox, Oy; public bool Neo; public float? Ex, Ey;`
- `FormationBuilder.FromCells(...)` — mới. Gom ô theo `Row`, dựng `List<Row>` giữ đúng
  thứ tự hàng logic, gán `Ox/Oy/Neo` cho từng `Group`, chia binh theo `Weight`.
- `FromLayout` / `Uniform` **giữ nguyên** (đường cũ).
- `RowShape` giữ nguyên (append-only, wire là int) nhưng thôi dùng ở đường mới.

### 5.2 Wire

**`Assets/Ctxd/Battle/Sim/Net/Snapshots.cs`** — `GroupSnapshot` thêm:

```csharp
[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public float Ox;
[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public float Oy;
[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public bool Neo;
public float? Ex, Ey;   // null = giữ nguyên Ox/Oy khi giao tranh
```

Dùng `DefaultValueHandling.Ignore` **theo từng trường**, tuyệt đối **không** đổi
settings toàn cục của `Wire` — đây là bài học đã ghi khi làm `FxPhase`. `Ex`/`Ey` khai
`float?` nên đã được `NullValueHandling.Ignore` sẵn có của `Wire` bỏ qua khi null,
không cần thuộc tính riêng.

Đội hình cũ không khai offset → 5 trường này đều mặc định/null → **wire giống hệt byte
hiện tại**.

`CombatantSnapshot.FormationId` đã có, chỉ cần server điền.

### 5.3 Client

**`Assets/Ctxd/Battle/BattleSideField.cs`:**

Trong `ApplyStateInternal`, thay khối tính `target` (dòng 183-205):

```csharp
bool hasOffset = g.Neo || g.Ox != 0f || g.Oy != 0f || g.Ex.HasValue || g.Ey.HasValue;
if (hasOffset)
{
    // TryGetValue, KHÔNG rowSlotOf[r]: hàng toàn ô Neo không có slot → tra thẳng sẽ ném lỗi
    int slot = (!g.Neo && rowSlotOf.TryGetValue(r, out var s)) ? s : 0;
    bool engaged = slot == 0;                       // giáp lá cà → dùng thế chiến
    float ox = engaged && g.Ex.HasValue ? g.Ex.Value : g.Ox;
    float oy = engaged && g.Ey.HasValue ? g.Ey.Value : g.Oy;
    target = _groupAxis * ox + _rowAxis * (slot + oy);
    rowSlot = slot;
    arc = false;
}
else { /* nguyên xi đường cũ theo row.Shape */ }
```

Ô `Neo` luôn có `slot == 0` nên **luôn ở thế chiến** — khớp ngữ nghĩa "cánh luôn giao
tranh" hiện hành.

Việc chuyển thế không cần code riêng: `slot` đổi → `target` đổi → nhánh `MoveCell` sẵn
có tween cell tới chỗ mới. Đây là lý do đặt quyết định thế chờ/thế chiến ở client thay
vì server.

Và trong vòng tính `rowSlotOf` (dòng 158-166), một hàng chỉ được cấp slot chiều sâu khi
nó còn **ít nhất một ô sống KHÔNG neo** — giống cách hàng cánh đang bị bỏ qua. Hệ quả:
hàng toàn ô neo sẽ không có mặt trong `rowSlotOf`, nên mọi chỗ tra phải dùng
`TryGetValue`. Đây là lỗi treo dễ sập nhất của đợt 1.

**Về `arcMode`** (cách xếp sprite *bên trong* ô): đường mới mặc định tắt (xếp khối
`SpriteCols × SpriteRows`). Ô muốn dàn sprite dọc cung thì khai `SpriteCols` lớn và
`SpriteRows: 1`. Cách này đủ dùng và tránh phải bê nguyên logic `arcMode` sang mô hình
mới. Nếu về sau thấy thiếu thì thêm cờ `"DanCung": true` ở cấp ô.

### 5.4 Tương thích ngược

| Trường hợp | Kết quả |
|---|---|
| Không khai `FormationId` | Đường cũ, không đổi gì |
| Khai `FormationId` trỏ id không tồn tại | Bộ soát lỗi báo; lúc chạy rơi về đường cũ + log cảnh báo |
| Khai cả `FormationId` lẫn `Formation`/`RowShape` | `FormationId` thắng; soát lỗi cảnh báo "khai thừa" |
| Đội hình cũ đang chạy (roster, 5 stage) | Không đụng; di trú sang thư viện là tuỳ chọn, làm bằng tool |

---

## 6. Bộ công cụ

### 6.1 Hình thái

Một `EditorWindow` duy nhất — `CTXD ▸ Bàn Công Cụ` — 4 tab. Một cửa sổ chứ không phải
bốn, vì các mảng tham chiếu chéo (tướng trỏ đội hình, màn chơi trỏ tướng); tách rời
buộc người dùng phải nhớ mở đúng cửa sổ nào.

**IMGUI (`OnGUI`)**, không dùng UIToolkit. Lý do: dự án chưa có UXML/USS nào; canvas
kéo thả với `Handles`/`GUI` là đường ngắn nhất; giữ mọi thứ trong file `.cs` giúp
người bàn giao đọc được một mạch.

**Vị trí:** `Assets/Ctxd/Editor/Workbench/`.

### 6.2 Lõi dùng chung

| Thành phần | Trách nhiệm |
|---|---|
| `ConfigDoc` | Đọc/ghi một file JSON ở `Server/data/`. Giữ thứ tự trường, thụt lề 2 dấu cách (khớp file hiện tại). Sao lưu `.bak` trước khi ghi. Phát hiện file bị sửa ngoài (so thời điểm sửa) |
| `ConfigSchema` | Bảng mô tả ~60 trường: tên, kiểu, mặc định, giá trị hợp lệ, mô tả tiếng Việt. **Một nguồn** cho: sinh form, kiểm tra hợp lệ, sinh tài liệu |
| `ConfigField` | Vẽ một ô nhập theo mô tả (dropdown cho enum, chọn art cho VisualId, số có kẹp biên) |
| `ConfigValidator` | Quét toàn bộ `Server/data/`, trả danh sách lỗi/cảnh báo bấm nhảy được |
| `ArtPicker` | Cửa sổ con chọn sprite/prefab qua `CtxdSpriteIndex`, có ô tìm kiếm + xem trước |

Bảng mô tả trường là **quyết định thiết kế then chốt**: khai một lần, ăn ba (giao
diện + kiểm tra + tài liệu). Thêm trường config mới sau này = thêm một dòng vào bảng,
tab tự mọc ô nhập.

### 6.3 Tab 1 — Xếp Đội Hình

```
┌─ Thư viện ────┬─ Sân xếp ──────────────────────┬─ Ô đang chọn ──┐
│ ▸ Mũi Tên     │        ↑ hướng địch            │ Binh chủng ▼   │
│ ▸ Cánh Cung   │      ┌──┐                      │ Hàng logic  0  │
│ ▸ Phương Viên │      │Cu│  ← hàng 0            │ X  -1.5        │
│ ▸ Nhạn Hành   │   ┌──┴──┴──┐                   │ Y   0.0        │
│               │   │Th│  │Th│  ← hàng 1         │ □ Neo          │
│ [+ Tạo mới]   │   └──┴──┴──┘                   │ Ngoại hình ▼   │
│ [Nhân bản]    │   ◌ ◌  ◌   (bóng mờ thế kia)   │ Cỡ    1.0      │
│ [Xoá]         │  lưới 0.5 · Alt = nhả tự do    │ Tỉ trọng 1.0   │
└───────────────┴────────────────────────────────┴────────────────┘
 ( ) Thế chờ   (•) Thế chiến          ← công tắc, đổi chỗ cùng bộ ô
 [+ Ô] [Đối xứng ngang] [Xoay] [Dàn đều] [👁 Art thật] [Hoàn tác] [Lưu]
```

**Công tắc Thế chờ ⇄ Thế chiến** đổi giữa `X`/`Y` và `EX`/`EY` của **cùng một bộ ô**
(không thêm/bớt ô được ở thế chiến — xem 3.4). Thế còn lại vẽ mờ chồng lên để thấy
được quãng di chuyển. Ô chưa khai `EX`/`EY` thì hai thế trùng nhau; kéo nó ở thế chiến
là tự sinh `EX`/`EY`.

- Ô vẽ bằng **khối màu theo binh chủng + nhãn viết tắt** (`Ky`/`Th`/`Cu`/`Xa`/`Mu`) và
  số hàng logic. Không vẽ art thật mặc định (yêu cầu của chủ dự án); nút `👁 Art thật`
  bật xem trước bằng sprite thật qua `CtxdArt`.
- **Bám lưới 0.5**, giữ `Alt` để nhả tự do. Toạ độ tròn số giúp JSON dễ đọc và dễ sửa
  tay — vẫn phải sửa tay được, đó là yêu cầu.
- **Đối xứng ngang**: xếp nửa trái rồi soi gương. Đây là thao tác chiếm phần lớn thời
  gian khi xếp thủ công.
- Mũi tên hướng địch vẽ cố định trên canvas — nếu không có, người dùng sẽ nhầm dấu `Y`.
- Hoàn tác/Làm lại qua `Undo.RecordObject`.

### 6.4 Tab 2 — Tướng & Chiến pháp

- Danh sách tướng từ `roster.json` (có ô lọc). Chỉnh sửa cả `stage_*.json`.
- Form chỉ số sinh từ bảng mô tả. `Troop`/`FormationId`/`VisualId` là **dropdown**.
- **Trình soạn chiến pháp**: mỗi bước rule là một thẻ — Chọn ai (`Scope`, `Rows`,
  `TroopFilter`) → Điều kiện (`Condition`, `CondValue`) → Làm gì (`Action`,
  `PowerScale`…). Thêm/xoá/đổi thứ tự bước. Kèm câu tóm tắt tiếng Việt: *"Đánh toàn bộ
  cung binh địch ở mọi hàng, sát thương ×1.8"*.
- Xem trước chân dung qua `CtxdArt.Portrait(id)` — nhắc lại phát hiện cũ:
  `tacticalGeneralPicMax/<pinyin>` trùng id roster nên chân dung không cần config.

### 6.5 Tab 3 — Màn chơi & Địa hình

- `stages.json` (danh mục) + `stage_*.json` (chi tiết) trong một màn hình.
- Tạo màn mới: sinh cả mục danh mục lẫn file chi tiết, tránh lệch — đây là lỗi hay gặp
  khi làm tay.
- Sửa hai phe bằng cách chọn tướng từ roster.
- Xem trước ảnh nền qua `CtxdArt.StageBg(stageId, terrain)`.
- Bảng hệ số độ khó (1.0 / 1.0 / 1.6 / 2.4 / 3.5) hiện dạng chỉ đọc, kèm ghi chú rằng
  nó nằm trong `ScenarioLoader.ApplyDifficulty` — nêu rõ để người bàn giao không mò.

### 6.6 Tab 4 — FX & Ngoại hình

- Duyệt kho: 626 mục `CtxdSpriteIndex` + prefab FX baked dưới `Assets/Ctxd/Generated/FX/`.
- Lọc theo thư mục (`eff/`, `warBuff/`, `warState/`…), xem trước ảnh tĩnh.
- Gán FX cho chiến pháp / thế trận; chỉnh `Anchor` (`SideCenter`, `RowCenter`,
  `UnderFoot`, `UnderFootAllRows`), `Phase` (`PostTurn`, `PreTurn`, `PostAttack`),
  `RemainingRounds`, hệ số phóng to.
- Gán `VisualId` / `LowHpVisualId` / `LastRowMiddleVisualId` cho tướng — chọn từ danh
  sách `UnitVisualDefinition` thay vì gõ số.

### 6.7 Soát lỗi & sinh tài liệu

**Nút Soát Lỗi** quét `Server/data/`, liệt kê bấm-nhảy-được:

| Loại | Ví dụ |
|---|---|
| Enum sai | `Troop: "BoBinh"` không hợp lệ — ý anh là `ThuongBinh`? |
| Tham chiếu hỏng | `FormationId: "muiten"` không có trong `formations.json` |
| Art thiếu | `VisualId: "999"` không có `UnitVisualDefinition` |
| Lệch cấu trúc | `Formation` có 3 hàng nhưng `Rows: 4` |
| Màn chơi thiếu | `stages.json` liệt kê `stage_moi` nhưng không có `stage_moi.json` |
| Khai thừa | Khai cả `FormationId` lẫn `RowShape` — `RowShape` bị bỏ qua |

Gợi ý "ý anh là…" dùng khoảng cách chỉnh sửa so với danh sách hợp lệ. Đây chính là
liều thuốc cho căn bệnh fallback im lặng.

**Nút Xuất Tài Liệu** sinh `docs/config-reference.md` từ bảng mô tả trường: mọi trường,
kiểu, mặc định, giá trị hợp lệ, mô tả tiếng Việt. Tài liệu không bao giờ lệch code vì
sinh từ cùng một nguồn.

---

## 7. Kiểm thử

**Sim (`Tests/CtxdSim.Tests`, chạy không cần Unity — mốc chuẩn đo ngày 2026-08-16
trên main @5d074b7: 141 test xanh):**

- `FromCells` gom ô theo hàng logic đúng thứ tự
- Chia binh: không `Weight` → chia đều **giống hệt** `FromLayout` hiện tại (test tất
  định, chống hồi quy)
- Chia binh có `Weight`: đúng tỉ lệ, phần dư tất định, tổng khớp `TroopCapacity`
- Ô `Neo` không chiếm slot chiều sâu; hàng toàn ô `Neo` không có mặt trong `rowSlotOf`
  mà không ném lỗi
- `EX`/`EY` null → thế chiến trùng thế chờ; khai → chỉ áp khi `slot == 0`
- 4 đội hình dựng sẵn cho ra toạ độ **khớp công thức enum cũ** (chống hồi quy quan
  trọng nhất). Riêng `canhcung` phải khớp cả hai thế: hàng sau thẳng, hàng đầu cong
- `FormationId` không tồn tại → rơi về đường cũ, không ném lỗi
- Wire: đội hình không offset → JSON **giống hệt byte** trước thay đổi

**Tool:**

- Nạp → ghi → so: JSON phải giống hệt (không xáo trộn trường, không mất bình luận
  không thể giữ thì phải ghi rõ)
- `ConfigValidator` bắt đúng từng loại lỗi trong bảng 6.7
- `ConfigSchema` phủ hết trường của `GeneralDto`/`TacticDto`/`RuleStepDto`/`ScenarioDto`
  (test đối chiếu bằng reflection — thêm trường vào DTO mà quên khai schema thì test đỏ)

**Thủ công:** chạy `dotnet run --project Server -- server`, đánh thử một trận với đội
hình mới, chụp màn hình đối chiếu.

---

## 8. Chia đợt

Làm liền mạch cả 4 đợt (chủ dự án chốt), nhưng vẫn cắt mốc để soát được giữa chừng:

| Đợt | Nội dung | Mốc nghiệm thu |
|---|---|---|
| 1 | Lõi (`ConfigDoc`/`ConfigSchema`/`ConfigValidator`/`ArtPicker`) + mô hình đội hình + Tab Xếp Đội Hình | Xếp được đội hình bất kỳ, đánh thử thấy quân đứng đúng |
| 2 | Tab Tướng & Chiến pháp | Sửa tướng + soạn chiêu không gõ JSON |
| 3 | Tab Màn chơi & Địa hình | Dựng màn mới hoàn toàn bằng chuột |
| 4 | Tab FX & Ngoại hình + Xuất Tài Liệu | Gán FX trực quan; có `docs/config-reference.md` |

Đợt 1 gánh toàn bộ hạ tầng nên nặng nhất; ba đợt sau nhẹ dần vì dùng lại lõi.

---

## 9. Rủi ro & bẫy đã biết

| Rủi ro | Cách chặn |
|---|---|
| Đổi wire làm vỡ trận đang chạy | `DefaultValueHandling.Ignore` **theo từng trường**, không đụng settings toàn cục (bài học `FxPhase`) |
| Hàng sau thôi dồn lên | `Y` là độ lệch so với vạch hàng, không tuyệt đối (mục 3.2); có test riêng |
| Ghi JSON làm xáo trộn file | `ConfigDoc` giữ thứ tự trường + thụt lề; có test nạp-ghi-so; luôn sao lưu `.bak` |
| Hai enum `RowShape` trùng tên | Đường mới không dùng enum nào; dọn `Ctxd.Data.RowShape` ở đợt 4 |
| `TroopType` không có `BoBinh` | Dropdown chặn từ gốc; soát lỗi gợi ý tên gần đúng |
| Tool ghi khi Unity đang biên dịch | Chặn ghi lúc `EditorApplication.isCompiling` |
| Chạy nhầm Unity instance | Ghi chú trong tool: dự án thường có 2 instance, phải chọn đúng `ctxd_client` |

---

## 10. Câu hỏi còn mở

1. Hệ số thưởng chỉ số của đội hình có nên hiện lên HUD cho người chơi thấy không?
2. Có cần **giới hạn số ô** theo cấp tướng / phẩm chất không (kiểu "tướng 3 sao chỉ mở
   6 ô")? GDD chưa nêu.
3. Người chơi có được **tự đổi đội hình giữa trận** không (như nút thế trận hiện có),
   hay đội hình cố định từ lúc dàn quân? Đợt này làm cố định.

*(Câu hỏi "đội hình có đổi khi giao tranh không" đã chốt 2026-08-16: có — làm bằng
`EX`/`EY`, xem 3.4.)*
