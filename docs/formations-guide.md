# Hướng dẫn xếp đội hình — `Server/data/formations.json`

Tài liệu này dành cho **người config**, không cần biết lập trình. Đọc hết mất ~10 phút.

**Đội hình là gì:** một danh sách **ô**. Mỗi ô là **một túi quân** — nó vừa là một cụm lính
trên sân, vừa là một túi máu trong luật đánh nhau. Đội hình quy định *có bao nhiêu ô*,
*ô nào đứng đâu*, và *ô nào thuộc hàng nào*.

**File:** `Server/data/formations.json`. Sửa bằng Notepad cũng được.
**Ai dùng:** tướng trong `Server/data/roster.json` hoặc `Server/data/stage_*.json` khai
`"FormationId": "<Id đội hình>"` là dùng đội hình đó.
**Có hiệu lực khi nào:** file được đọc lại **mỗi lần vào trận** → sửa xong, bấm đánh trận
mới là ăn ngay. **Không cần khởi động lại server.**

> Tướng **không** khai `FormationId` chạy y như trước, không đụng gì tới. Bốn màn
> `stage_*.json` đang dùng `RowShape` và Trương Phi dùng `RowShapes` vẫn nguyên vẹn.

---

## 1. Ba điều dễ hiểu sai nhất

Đọc kỹ ba mục này trước khi xếp ô đầu tiên. Không có ba mục này thì gần như chắc chắn
xếp ra một đội hình *chạy được* nhưng *không phải cái mình nghĩ*.

### 1.1 `Row` là hàng LOGIC — không phải chỗ đứng

`Row` chỉ dùng cho **luật đánh nhau**: hàng 0 chịu đòn trước; hàng 0 chết sạch thì hàng 1
lên thay. Nó **không** quyết định ô đứng ở đâu — chỗ đứng là `X`/`Y`.

Hệ quả phải nhớ:

- Ba ô cùng `"Row": 0` nhưng `Y` khác nhau (một ô nhô lên trước, hai ô lùi lại) vẫn là
  **một hàng chiến đấu**: chúng cùng ăn đòn, và **cùng chết một lượt**.
- Muốn "quân này chết trước, quân kia lên sau" thì phải cho **`Row` khác nhau**, chứ đặt
  nó đứng lùi về sau không có tác dụng gì với luật đánh.
- Số `Row` không cần liên tục, không cần theo thứ tự khai báo. Hệ thống tự sắp tăng dần:
  `Row` nhỏ nhất = hàng đầu. (`Row: 0,5,9` chạy y như `0,1,2`.)

### 1.2 `Y` ÂM = nhô về phía địch

- `X` = lệch **ngang**. Âm = sang trái, dương = sang phải. Đơn vị = **1 khoảng cách nhóm**
  (`groupSpacing` của sân). `X: 1.0` = đúng một nhóm sang phải.
- `Y` = lệch **nông/sâu** so với **vạch của hàng mình**. Đơn vị = 1 khoảng cách hàng
  (`rowSpacing`). **`Y` âm = nhô lên trước, về phía địch.** `Y` dương = lùi về sau.

`Y` là **độ lệch**, không phải toạ độ tuyệt đối. Đây là chủ ý: hàng đầu chết thì hàng sau
**dồn lên** thế chỗ, mang theo nguyên hình dạng của nó. Nếu `Y` là tuyệt đối thì hàng sau
sẽ đứng ì tại chỗ.

### 1.3 `EX`/`EY` là chỗ đứng KHI GIÁP LÁ CÀ

Mỗi ô có hai chỗ đứng:

| | Khai bằng | Dùng khi |
|---|---|---|
| **thế chờ** | `X`, `Y` | hàng còn ở tuyến sau |
| **thế chiến** | `EX`, `EY` | hàng đã lên **tuyến đầu** (đang giao tranh) |

Bỏ trống `EX`/`EY` = **đứng yên**, không đổi chỗ khi ra tuyến đầu.

Quân tự trượt qua lại giữa hai thế khi hàng tiến lên / lùi về, không phải khai gì thêm.
Đây chính là cách "cánh cung" cũ hoạt động: hàng sau đứng thẳng, tiến lên tuyến đầu mới
cong. Mở `canhcung` trong file ra xem là thấy ngay.

> **Số ô của hai thế luôn bằng nhau** — thế chiến chỉ đổi *chỗ đứng*, không đẻ thêm hay
> gộp bớt ô. Lý do: mỗi ô là một túi máu, đổi giữa trận thì máu biết đi đâu.

---

## 2. Bảng đầy đủ mọi trường

> **File hiện tại chỉ để lộ 6/12 trường của ô.** Định dạng file cố ý **giấu mọi trường
> đang ở giá trị mặc định** cho dễ đọc — nên đừng suy ra từ file rằng chỉ có bấy nhiêu
> trường. Bảng dưới đây mới là danh sách đầy đủ.

### Quy ước xuyên suốt: **`0` = "dùng mặc định"**

Trong file này, số `0` (và chuỗi rỗng / bỏ trống) nghĩa là **"tôi không khai trường này,
cứ dùng mặc định"** — chứ không phải "giá trị bằng không".

Hệ quả quan trọng: **hệ số thưởng ≤ 0 bị coi như không khai** và tự về `1.0`. Gõ
`"NormalAtkMult": 0` với ý "không thưởng" sẽ **không** xoá chỉ số tướng về 0 — server in
cảnh báo rồi dùng `1.0`. Muốn "không thưởng" thì **bỏ trống hẳn** (hoặc ghi `1.0`).
Muốn *giảm* chỉ số thì ghi số dương nhỏ hơn 1, ví dụ `0.9`.

### 2.1 Trường của một ĐỘI HÌNH

| Trường | Kiểu | Mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | chữ | **bắt buộc** | Khoá duy nhất. Tướng trỏ tới đây qua `FormationId`. Không phân biệt hoa/thường (`MuiTen` = `muiten`) |
| `Name` | chữ | = `Id` | Tên hiển thị |
| `Desc` | chữ | rỗng | Mô tả một dòng, cho người đọc file |
| `NormalAtkMult` | số | `1.0` | Nhân **công thường** của tướng dùng đội hình này |
| `NormalDefMult` | số | `1.0` | Nhân **thủ thường** |
| `TacticAtkMult` | số | `1.0` | Nhân **công mưu** (chiến pháp) |
| `TacticDefMult` | số | `1.0` | Nhân **thủ mưu** |
| `FavouredTroops` | danh sách chữ | không có | Binh chủng hợp đội hình. **Hiện chỉ là ghi chú/gợi ý — chưa ảnh hưởng số liệu** |
| `Cells` | danh sách ô | **bắt buộc, ≥ 1 ô** | Danh sách ô (bảng 2.2) |

Bốn hệ số nhân lên chỉ số **gốc** của tướng, trước mọi hệ số khác (thiên phú địa hình,
khắc chế binh chủng…).

#### Đặt `Id` thế nào cho hợp lệ

`Id` đội hình **không bao giờ thành tên file** (chỉ `Id` **màn chơi** mới thành `<Id>.json`),
nên nó thoáng hơn bạn tưởng:

- **Chữ có dấu được phép** — `"mũitên"` là `Id` hợp lệ. Nhưng `Name` mới là chỗ dành cho tên
  đọc được (`"Mũi Tên"`), còn `Id` nên ngắn và dễ gõ vì bạn sẽ chép nó sang `roster.json`.
- **Không được có khoảng trắng** — nó vô hình, gõ thừa một cái là hai `Id` trông y hệt nhau
  mà máy coi là hai thứ khác nhau.
- **Không được có** `" ' \ / : ; , . = # [ ] ( ) { } < > | ? *` — mấy dấu này làm hỏng đường
  dẫn mà bộ soát lỗi in ra (`Formations[2](muiten).Cells[3]`), tức là báo lỗi xong bạn không
  đọc ra nó đang nói về ô nào.

Cửa sổ **CTXD → Bàn Công Cụ** chặn sẵn các luật trên khi bạn đổi `Id` và nói rõ lý do; sửa
tay thẳng vào file thì không ai chặn, nên nhớ chạy `validate` sau đó.

### 2.2 Trường của một Ô (`Cells`)

| Trường | Kiểu | Mặc định | Ý nghĩa |
|---|---|---|---|
| `X` | số | `0` | Lệch **ngang**. Đơn vị = 1 khoảng cách nhóm. Âm = trái |
| `Y` | số | `0` | Lệch **nông/sâu** so với vạch hàng. Đơn vị = 1 khoảng cách hàng. **Âm = nhô về phía địch** |
| `EX` | số | bỏ trống = dùng `X` | `X` khi **giáp lá cà** |
| `EY` | số | bỏ trống = dùng `Y` | `Y` khi **giáp lá cà** |
| `Row` | số nguyên | `0` | **Hàng logic** cho luật đánh (mục 1.1) |
| `Neo` | đúng/sai | `false` | `true` → `X`/`Y` là **toạ độ tuyệt đối**: ô đứng chết một CHỖ trên sân (thường là bên hông đội hình chính), không bị đẩy tới lui khi các hàng dồn lên, và luôn được vẽ ở tư thế đã áp sát. Đây là cách làm "cánh trái / cánh phải". **Chỉ đổi CHỖ ĐỨNG, không đổi luật đánh:** ô `Neo` vẫn thuộc `Row` của nó y như mọi ô khác — vẫn xáp trận, chịu đòn và chết theo đúng lượt của hàng đó, dù trông nó đứng tách hẳn ra ngoài |
| `Troop` | chữ | binh chủng của tướng | `KyBinh` · `ThuongBinh` · `CungBinh` · `ChienXa` · `MuuSi` — **chỉ 5 giá trị này** |
| `VisualId` | chữ | theo binh chủng | Chỉ định art cụ thể (`UnitVisualDefinition.unitId`), ví dụ `"43"` |
| `Scale` | số | `0` → `1×` | Phóng to hình, nhân lên cỡ chung của sân. `1.5` = to gấp rưỡi |
| `SpriteCols` | số nguyên | `0` → `3` | Số **cột** hình lính vẽ trong ô |
| `SpriteRows` | số nguyên | `0` → `2` | Số **hàng** hình lính vẽ trong ô. Mặc định 3×2 = 6 hình. Đặt `1` và `1` để ô chỉ có **một** hình (tướng đơn / boss) |
| `Weight` | số | `0` → `1` | **Tỉ trọng chia quân.** Ô nhận `TroopCapacity × (Weight / tổng Weight)` |

Ghi chú thêm:

- **`Scale`/`VisualId`/`SpriteCols`/`SpriteRows` khai trên ô sẽ ĐÈ khai báo cùng tên của
  tướng** (`UnitScale`, `VisualId`, `SpriteCols`, `SpriteRows` trong `roster.json`). Ô
  không khai thì theo tướng.
- **`Weight`:** không ô nào khai → chia **đều** cho mọi ô (giống hệt hành vi cũ). Khai một
  vài ô → những ô còn lại tính là `1`. Tổng quân **luôn** khớp `TroopCapacity` của tướng
  (phần dư dồn vào ô đầu), và mỗi ô luôn có ít nhất 1 quân.
- **Số hàng của tướng do đội hình quyết**, không phải `Rows` trong `roster.json`. Đội hình
  có 2 hàng logic thì tướng đánh với 2 hàng, dù `Rows` ghi 4.

---

## 3. Thêm một đội hình mới trong 4 bước

Ví dụ thật, chạy được: đội hình **Chữ V** cho Hoàng Trung.

> **Không thích gõ tay?** Trong Unity: **CTXD → Bàn Công Cụ → tab Đội hình**, cột trái có
> **`+ Thêm mới`** · **`Nhân bản`** · **`Xoá`**, và các ô thì kéo thả ngay trên sân. Nó sinh
> `Id` chưa ai dùng, chặn `Id` trùng, và **hỏi lại kèm danh sách chỗ đang trỏ tới** trước khi
> bạn xoá hay đổi `Id`. Bước 2 và 3 dưới đây (trỏ tướng, sửa `Rows`) thì vẫn phải làm tay.

### Bước 1 — mở `Server/data/formations.json`, thêm một mục vào `Formations`

Thêm dấu phẩy sau mục cuối cùng đang có, rồi dán vào **trước** dấu `]`:

```json
    {
      "Id": "chuv",
      "Name": "Chữ V",
      "Desc": "Mũi nhọn nhô lên trước, hai cánh xoè về sau.",
      "NormalAtkMult": 1.08,
      "FavouredTroops": [ "CungBinh" ],
      "Cells": [
        { "X": 0.0, "Y": -0.8, "Row": 0 },
        { "X": -1.0, "Y": 0.0, "Row": 0 },
        { "X": 1.0, "Y": 0.0, "Row": 0 },
        { "X": -2.0, "Y": 1.0, "Row": 1 },
        { "X": 2.0, "Y": 1.0, "Row": 1 }
      ]
    }
```

Đọc lại cho chắc: 5 ô, 2 hàng logic. Hàng 0 có 3 ô — ô giữa nhô lên trước (`Y: -0.8`).
Hàng 1 có 2 ô xoè rộng sang hai bên và lùi lại (`Y: 1.0`). Công thường ×1.08.

### Bước 2 — trỏ tướng vào đội hình

Mở `Server/data/roster.json`, tìm Hoàng Trung, thêm **một dòng**:

```json
      "Id": "huangzhong", "DisplayName": "Hoàng Trung", "Troop": "CungBinh", "Level": 180,
      ...
      "TroopCapacity": 9930, "Rows": 4,
      "FormationId": "chuv",
```

### Bước 3 — sửa `Rows` cho khớp số hàng logic

Đội hình mới có **2** hàng, nên đổi `"Rows": 4` thành `"Rows": 2`.

Trận đánh vẫn đúng nếu quên bước này (đội hình luôn thắng), nhưng **màn "Chọn tướng" đọc
thẳng `Rows`** nên sẽ hiện sai số hàng cho người chơi.

### Bước 4 — vào trận

**Không cần khởi động lại server.** Bấm đánh một trận mới là xong. Cửa sổ console của
server sẽ in `[server] nạp N đội hình từ '...formations.json'.` — nếu `N` không tăng thêm
1 thì file bị lỗi cú pháp, xem mục 4.

---

## 4. Danh sách bẫy

| Bẫy | Chuyện gì xảy ra | Cách nhận ra / sửa |
|---|---|---|
| **Gõ sai binh chủng** — `"Troop": "BoBinh"` | Không có binh chủng tên `BoBinh`. **Bộ binh là `ThuongBinh`.** Ô rơi về binh chủng của tướng | Console: `binh chủng 'BoBinh' không hợp lệ`. Chỉ 5 giá trị: `KyBinh` `ThuongBinh` `CungBinh` `ChienXa` `MuuSi` |
| **Trùng `Id`** (hay gặp khi chép-dán đội hình rồi quên đổi `Id`) | Bản khai **sau** đè bản trước. Bản trước biến mất | Console: `Id 'x' khai TRÙNG — bản khai SAU đè bản trước` |
| **`"Cells": []`** (tạo đội hình mới, chưa xếp ô) | Tướng **rơi hẳn về cách xếp cũ**: khối vuông theo `Rows`, **không** ăn hệ số thưởng, **không** mang nhãn đội hình | Console: `đội hình 'x' KHÔNG có ô nào (Cells rỗng)` |
| **Thiếu `Id`** | Đội hình bị bỏ qua hoàn toàn | Console: `bỏ qua đội hình THIẾU Id` |
| **`FormationId` trỏ id không tồn tại** (gõ sai tên) | Tướng dùng cách xếp cũ | Console: `trỏ FormationId 'x' không có trong thư viện` |
| **Quên sửa `Rows` của tướng** | Trận đánh vẫn đúng, nhưng **màn "Chọn tướng" hiện sai số hàng** | Sửa `Rows` = số hàng logic của đội hình |
| **Hệ số thưởng gõ `0`** | `0` nghĩa là "không khai" → tự về `1.0`. **Không** xoá chỉ số tướng | Console: `... = 0 (<= 0) — coi như không khai, dùng 1.0`. Muốn giảm thì ghi `0.9` |
| **Bình luận `//` trong file** | Server **đọc được** bình thường | Nhưng lệnh `genformations` (mục 6) ghi đè lại file sẽ **xoá sạch mọi bình luận**. Ghi chú lâu dài thì để trong `Desc` |
| **Dấu phẩy thừa/thiếu, thiếu `}`** | Cả thư viện bị bỏ qua, **mọi** tướng rơi về cách xếp cũ | Console: `'...formations.json' hỏng — bỏ qua thư viện đội hình` |

Cách xem cảnh báo: chúng in ra **cửa sổ console của server**, ngay lúc vào trận. Mọi dòng
đều bắt đầu bằng `[server] cảnh báo:`. Vào trận xong mà thấy đội hình lạ thì việc đầu tiên
là cuộn console lên đọc.

### 4.1 Lệnh `validate` — bắt máy dò hộ, không cần vào trận

Bảng bẫy ở trên là để **tự** nhận ra. Có một lệnh **tự dò giúp bạn**, quét sạch mọi file
trong `Server/data/` chỉ trong một giây:

```
dotnet run --project Server/CtxdServer.csproj -c Release -- validate
```

Không cần mở game, không cần vào trận. Nó đọc thẳng các file JSON và in ra **từng chỗ sai,
mỗi chỗ một dòng**, gồm: tên file, đường dẫn tới đúng ô đang sai, chuyện gì sẽ xảy ra, và
**đoán xem bạn định gõ gì**. Ví dụ một lần chạy có lỗi:

```
  [LỖI] roster.json:Generals[0].Trooop — 'Trooop' không phải trường của Tướng — Newtonsoft
  vứt khoá lạ đi trong im lặng, nên thứ bạn vừa khai KHÔNG hề tới được trận đánh. (ý bạn là Troop?)

  [cảnh báo] stages.json:Stages[0](stage_khanhvang).EnemyCount — thẻ màn khoe 99 tướng địch
  nhưng trận thật có 3 — con số này gõ tay, KHÔNG tự đếm từ file kịch bản.

Tổng kết: 4 lỗi, 3 cảnh báo.
```

Sạch thì nó nói thẳng: `Không phát hiện lỗi nào trong '...\Server\data'. Dữ liệu config SẠCH.`

**Đọc kết quả:**

- **LỖI** — game sẽ chạy **sai** (hoặc không chạy). Phải sửa.
- **cảnh báo** — trận vẫn đánh được, nhưng có chỗ đang **nói dối người chơi** (ví dụ thẻ màn
  khoe 99 tướng địch mà trận thật chỉ có 3), hoặc bạn khai một thứ mà game **bỏ qua**.

**Điều đáng giá nhất: nó bắt được lỗi gõ sai TÊN TRƯỜNG** — thứ mà game vốn **nuốt im lặng**.
Gõ `"Trooop"` thay vì `"Troop"`, hay `"Cels"` thay vì `"Cells"`, thì game **không hề báo gì**:
nó lặng lẽ vứt cái khoá lạ ấy đi và chạy tiếp với giá trị mặc định. Bạn đinh ninh vừa đổi
binh chủng xong, vào trận thấy y như cũ, và không có một dòng nào nói vì sao. Lệnh này nói
thẳng ra, kèm câu *"ý bạn là Troop?"*.

Nó cũng bắt: giá trị enum gõ sai (`"BoBinh"`), `FormationId` trỏ vào đội hình không tồn tại,
`VisualId` không có trong kho art, `Id` bị trùng, thiếu trường bắt buộc, màn chơi không có
file kịch bản, số khai thành chữ, và thẻ màn lệch với trận thật.

**Nên chạy lệnh này mỗi lần sửa xong file config, trước khi vào game.** Nếu bạn có dựng quy
trình tự động: lệnh trả mã thoát khác `0` khi có LỖI, và `0` khi sạch hoặc chỉ có cảnh báo.

---

## 5. Hạn chế đã biết

Những điều **không** làm được với đội hình thư viện (ghi rõ ở đây để khỏi mất công thử):

1. **Không dùng được phó tướng.** Tướng khai `FormationId` mà khai luôn `Deputy` thì phó
   tướng **bị bỏ qua** (server cảnh báo). Lý do: tách phó tướng phải xây lại đội hình thành
   khối vuông, tức là xoá sạch hình đã xếp. Ngược lại, **phó tướng tự khai `FormationId`
   cũng bị bỏ qua** — phó tướng luôn được dựng thành đúng 1 hàng, nên nó không nhận nhãn
   đội hình và không ăn hệ số thưởng.
2. **`LastRowMiddleSingle` không có tác dụng** (khai báo "nhóm giữa hàng cuối thành một
   hình lớn" của tướng). Muốn một ô là hình lớn thì khai thẳng trên ô đó:
   `"Scale": 1.5, "SpriteCols": 1, "SpriteRows": 1, "VisualId": "43"`.
3. **Ảo ảnh (phantom) mất hình đội hình.** Quân nhân bản được dựng lại thành khối vuông.
   Hiện chưa có nút nào trong game gọi được tính năng này, nên chưa ảnh hưởng ai.
4. **Núm `bowDepth` / `wingOffset` trong Inspector Unity không còn tác dụng** với đội hình
   thư viện. Độ cong nay nằm trong `EY` của từng ô; độ lệch cánh nằm trong `X` của ô `Neo`.
   Hai núm đó chỉ còn điều khiển các tướng đi đường cũ (`RowShape`/`RowShapes`).
5. **Lính *bên trong* một ô xếp thành khối**, không dàn dọc đường cung như `RowShape:
   "CanhCung"` của đường cũ. Muốn dàn thành một dải thì khai `SpriteCols` lớn +
   `"SpriteRows": 1` trên ô.

---

## 6. Lệnh `genformations` — sinh lại 4 đội hình dựng sẵn

```
dotnet run --project Server/CtxdServer.csproj -c Release -- genformations
```

- Sinh lại 4 đội hình dựng sẵn `hangngang`, `canhcung`, `canhtrai`, `canhphai` (tái hiện
  đúng 4 dáng của hệ thống cũ, để đối chiếu và để sửa lại theo ý mình).
- **Ghi đè theo `Id`**: bản `canhcung` bạn đã chỉnh tay sẽ **bị mất**.
- **Giữ nguyên** mọi đội hình mang `Id` khác — đội hình bạn tự soạn an toàn.
- **Sao lưu** file cũ thành `formations.json.bak` trước khi ghi.
- In rõ id nào bị đè, id nào được giữ.
- **Xoá mọi bình luận `//`** trong file (ghi lại từ đầu). Ghi chú nên để trong `Desc`.
- File cũ bị lỗi cú pháp → lệnh **dừng, không ghi gì**, để không xoá mất bản đang sửa dở.

---

## Tham chiếu

- **Tra cứu TẤT CẢ trường config** (không riêng đội hình — cả tướng, chiến pháp, màn chơi…):
  **[config-reference.md](config-reference.md)**. Tài liệu này dạy CÁCH LÀM có ví dụ; file kia
  là bảng tra CHÍNH XÁC từng trường, sinh tự động nên luôn khớp mã nguồn — và đó không phải
  lời hứa suông: có một test mở đúng file `.md` đã commit ra so với mã nguồn, lệch một chữ là
  bộ test **đỏ** kèm câu bảo chạy lại `gendocs`.
- **Soát lỗi dữ liệu config**: mục [4.1](#41-lệnh-validate--bắt-máy-dò-hộ-không-cần-vào-trận) —
  một lệnh quét sạch `Server/data/`, bắt được cả lỗi gõ sai tên trường mà game vốn nuốt im lặng.
- Bản thiết kế đầy đủ (có phần bối cảnh và bộ công cụ Unity **chưa làm**):
  `docs/superpowers/specs/2026-08-16-config-workbench-design.md`
- Mã nguồn đọc file: `Server/FormationLoader.cs` · nối vào tướng: `Server/ScenarioLoader.cs`
- Mã nguồn dựng đội hình: `Assets/Ctxd/Battle/Sim/Formation.cs` (`FromCells`) ·
  vẽ trên sân: `Assets/Ctxd/Battle/BattleSideField.cs`
