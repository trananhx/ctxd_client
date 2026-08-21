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

> Tướng **không** khai `FormationId` chạy y như trước: khối vuông đều `Rows` hàng ×
> `GroupsPerRow` nhóm, dàn ngang. Còn `RowShape`/`RowShapes` (đường enum cũ) đã **BỎ HẲN
> từ 2026-08-20**: bốn màn `stage_*.json` và Trương Phi đều đã chuyển sang `FormationId`
> (`canhcung`, `canhcung3`, `tachcanh`). Data cũ còn khai `RowShape` không làm hỏng gì —
> server cảnh báo rồi bỏ qua, quân dàn hàng ngang.

---

## Mở bàn công cụ — cách dễ nhất, không phải gõ JSON

Cả tài liệu này nói về việc sửa file JSON bằng tay. **Có một cách khác không phải gõ JSON:**

1. Mở dự án bằng **Unity**.
2. Trên thanh menu trên cùng, bấm **`CTXD` ▸ `Bàn Công Cụ`**.
3. Một cửa sổ hiện ra. Màn hình đầu tiên là **trang chào** với **bốn ô lớn** — bấm một ô để
   vào việc. Bấm **`Trang chào`** ở góc trên trái để quay lại bất cứ lúc nào.

Cửa sổ sửa thẳng vào `Server/data/`, cùng những file mô tả trong tài liệu này. Không có
"nhập/xuất" gì cả: bấm **Lưu** là file ngoài đĩa đổi ngay, và **bản cũ luôn được giữ lại**
thành một file `.bak` nằm cạnh nó.

### Bốn tab làm gì

| Tab | Làm gì | Đụng vào file |
|---|---|---|
| **1. Đội hình** | **Kéo thả ô quân bằng chuột** trên một cái sân có kẻ lưới, thay cho việc gõ toạ độ `X`/`Y`. Công tắc *Thế chờ ⇄ Thế chiến* để xếp riêng hai chỗ đứng; nút *Đối xứng ngang*, *Dàn đều*, *Hoàn tác* | `formations.json` |
| **2. Tướng & Chiến pháp** | Sửa chỉ số tướng bằng form (mỗi ô có chú giải tiếng Việt khi rê chuột), và **soạn chiến pháp**: mỗi bước là *chọn ai → điều kiện → làm gì*, có câu tóm tắt tiếng Việt ngay dưới | `roster.json`, `stage_*.json` |
| **3. Màn chơi & Địa hình** | Thêm/sửa màn chơi và xếp quân hai phe. **Tạo màn mới sinh đủ cả hai chỗ** — thẻ màn trong `stages.json` *và* file kịch bản `<Id>.json` (làm tay hay quên vế thứ hai) | `stages.json`, `<Id>.json` |
| **4. FX & Ngoại hình** | Tra kho hình lính và kho hiệu ứng: **mã nào có thật**, **mã này đang được dùng ở đâu**, và gán nhanh mã hình cho một tướng | `roster.json`, `stage_*.json` |

### Ba nút phải biết

- **`Soát lỗi`** (góc trên phải) — rà **toàn bộ** `Server/data/` và liệt kê mọi chỗ sai kèm
  gợi ý sửa, ở khay dưới đáy cửa sổ. **Bấm một dòng trong khay là nhảy thẳng tới chỗ sai:**
  đúng tab, đúng bản ghi, và ô nhập sai được **tô khung vàng**.
- **`Lưu`** — ghi ra đĩa phần chưa lưu của tab đang mở (ở trang chào thì ghi mọi tab còn dở).
  Nếu có **hai tab đang sửa dở cùng một file** — hay gặp nhất là tab **Tướng** và tab **FX** cùng
  mở `roster.json` — thì nó **không ghi gì cả** và nói rõ hai tab nào. Đó không phải lỗi vặt: mỗi
  tab đang giữ một bản riêng của file ấy, bản này không có sửa đổi của bản kia, nên ghi cả hai là
  bản sau xoá sạch bản trước. Cách làm: lưu một bên trước, sang bên kia bấm **`Nạp lại từ đĩa`**
  rồi làm lại phần của nó.
- **`● chưa lưu`** — chấm cam trên thanh trên cùng, sáng khi **bất kỳ** tab nào còn việc chưa
  ghi ra đĩa. Trang chào chỉ rõ **tab nào** đang dở.

### Đổi thư mục dữ liệu

Ngay dưới thanh tab có dòng **`Dữ liệu: …`** cho biết công cụ đang đọc/ghi ở đâu, kèm hai nút:

- **`Chọn thư mục…`** — trỏ công cụ sang thư mục khác: bộ dữ liệu xuất cho một server khác, một
  bản sao lưu, hay một bộ thử nghiệm. Lựa chọn được nhớ **trên máy bạn** (không lên git), và sống
  qua cả lần tắt Unity.
- **`Về mặc định`** — quay lại thư mục công cụ tự dò ra. Nút này mờ đi khi bạn đang ở đúng mặc định.

Đang trỏ đi chỗ khác thì cạnh đường dẫn hiện thêm chữ **`(khác mặc định)`**.

Đổi thư mục lúc còn `● chưa lưu` thì công cụ **hỏi trước** — vì đổi xong là cả 4 tab đọc lại từ
chỗ mới và phần đang sửa dở mất theo.

> **Vì sao có nút này:** mấy file JSON ở đây là **dữ liệu client sinh ra để đưa cho server** —
> không dòng mã Unity nào đọc chúng lúc chạy. Đường đi của chúng là *công cụ ghi ra → chép nguyên
> thư mục lên server*. Khi server và client tách hẳn ra hai chỗ, không còn cây thư mục chung nào
> để dò tự động nữa, và nút này thành cách duy nhất trỏ tới dữ liệu của server.

**Phím tắt:** `Ctrl+S` lưu · `Ctrl+Z` hoàn tác · `Delete` xoá ô đang chọn (tab Đội hình).

Đóng cửa sổ lúc còn `● chưa lưu` thì Unity **hỏi lại** chứ không lặng lẽ vứt.

### Ba lệnh dòng lệnh — dùng được mà KHÔNG cần mở Unity

Ba lệnh này làm việc thẳng trên file, hữu ích khi không muốn khởi động Unity hoặc khi muốn
gắn vào một quy trình tự động:

| Lệnh | Làm gì |
|---|---|
| `dotnet run --project Server/CtxdServer.csproj -c Release -- validate` | **Soát lỗi toàn bộ** `Server/data/`, in từng chỗ sai kèm gợi ý sửa. **Thoát mã `1` nếu có LỖI**, `0` nếu sạch hoặc chỉ có cảnh báo. Chi tiết: [mục 4.1](#41-lệnh-validate--bắt-máy-dò-hộ-không-cần-vào-trận) |
| `dotnet run --project Server/CtxdServer.csproj -c Release -- gendocs` | **Sinh lại `docs/config-reference.md`** từ bảng mô tả trong mã nguồn. Chạy sau mỗi lần sửa mô tả một trường — có test ép tài liệu phải khớp mã nguồn |
| `dotnet run --project Server/CtxdServer.csproj -c Release -- genformations` | **Sinh lại 4 đội hình dựng sẵn**, giữ nguyên đội hình bạn tự soạn, sao lưu `.bak` trước khi ghi. Chi tiết: [mục 6](#6-lệnh-genformations--sinh-lại-4-đội-hình-dựng-sẵn) |

### Hạn chế đã biết của bàn công cụ

Ghi thẳng ra đây để không ai mất công đi truy — **không cái nào làm hỏng dữ liệu**, nhưng
không biết trước thì dễ hoảng:

1. **`roster.json` sẽ ĐỔI ĐỊNH DẠNG ở lần bấm Lưu đầu tiên** — từ khoảng **77 dòng thành
   ~152 dòng**. Công cụ dựng lại file từ cây JSON nên nó xếp theo lối chung của mình.
   **Nội dung không đổi một chữ** (có test khoá), chỉ là hình thức file trông khác đi, và
   `git diff` lần ấy sẽ rất dài. Bản cũ nằm ở `roster.json.bak` cạnh đó.
2. **Xoá một màn chơi KHÔNG xoá file `<Id>.json`.** Thẻ màn biến khỏi `stages.json`, nhưng
   file kịch bản vẫn nằm nguyên trên đĩa. Tương tự, **đổi `Id` của màn thì sinh ra file mới**
   và file cũ **ở lại**. Cố ý: xoá file thật là việc không hoàn tác được, còn một file thừa
   nằm đó thì vô hại. Muốn sạch thì tự xoá tay.
3. **Tướng dùng đội hình thư viện thì KHÔNG dùng được phó tướng** — khai cả `FormationId`
   lẫn `Deputy` thì phó tướng bị bỏ qua. Đây là hạn chế của *game*, không phải của công cụ;
   xem đầy đủ ở [mục 5](#5-hạn-chế-đã-biết). Bộ soát lỗi sẽ cảnh báo.
4. **Ngăn xếp hoàn tác KHÔNG sống qua lần Unity biên dịch lại mã.** Sửa một dòng C# (hay chỉ
   cần Unity nhập lại asset) là `Ctrl+Z` mất hết bước. **Dữ liệu đang sửa dở thì KHÔNG mất** —
   nó được gói lại và khôi phục, kèm một dòng báo. Chỉ riêng lịch sử lùi là đứt.
5. **Chỉ tab Đội hình có `Ctrl+Z`.** Ba tab kia chưa có ngăn xếp hoàn tác — bấm `Ctrl+Z` ở
   đó sẽ hiện một dòng nói vậy. Muốn bỏ hết thay đổi chưa lưu thì bấm **`Nạp lại từ đĩa`**.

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

### 4.0 Hai điều làm mất nhiều thời gian nhất — không phải lỗi, mà là hiểu nhầm

Hai chuyện dưới đây **không sai ở đâu cả**: file đúng, lưu được, soát lỗi im re, trận vẫn
chạy. Chỉ là kết quả không giống điều bạn đinh ninh. Đó chính là lý do chúng tốn thời gian
hơn mọi lỗi thật.

#### Địa hình là cái CÔNG TẮC, không phải hiệu ứng

Đổi `Terrain` từ `"Plain"` sang `"Mountain"` rồi chờ trận đánh khác đi — **sẽ không có gì
khác đi**. Cùng hạt ngẫu nhiên, cùng đội hình, hai địa hình cho ra kết quả giống hệt **tới
từng con số**. Đổi địa hình chỉ đổi mỗi chữ hiện trên màn hình.

Địa hình chỉ có sức nặng khi có một trong ba thứ sau:

| Khai ở đâu | Trường | Làm gì |
|---|---|---|
| Trên **tướng** | `TerrainBonus` | `{"Mountain": 0.5}` = tướng ấy đánh mạnh thêm 50% ở vùng núi |
| Trên **chiến pháp** | `TerrainTag` (trong `TacticVariants`) | Đổi hẳn sang một biến thể chiêu khác khi ở địa hình đó |
| Trên **kịch bản** | `EnableCityTower` | Trụ tên công thành — và **chỉ chạy khi** `Terrain` = `"City"` |

*(Có bài test ghim lại: đo bằng trận thật, không khai thiên phú thì đồng bằng và vùng núi
đều còn 10527 quân; khai `{"Mountain": 0.5}` vào thì vùng núi tụt còn 9788.)*

#### Ô THẮNG tướng — nhưng xét theo từng trường một

Xếp một đội hình ở tab 1 rồi sang tab 4 gán mã hình cho tướng. Cái nào thắng? **Tuỳ từng
trường**, và đây là bảng đầy đủ:

| Bạn khai trên tướng | Ô có khai trường tương ứng | Ô để trống trường ấy |
|---|---|---|
| `VisualId` | ❌ mã của tướng bị bỏ | ✅ mã của tướng được dùng |
| `UnitScale` (↔ `Scale` trên ô) | ❌ bị bỏ | ✅ được dùng |
| `SpriteCols` / `SpriteRows` | ❌ bị bỏ | ✅ được dùng |
| `LastRowMiddleSingle` · `LastRowMiddleVisualId` · `LastRowMiddleScale` | ❌ **LUÔN** bị bỏ | ❌ **LUÔN** bị bỏ |

Bộ ba `LastRowMiddle*` mất **vô điều kiện** vì đội hình thư viện không có khái niệm "nhóm
giữa hàng cuối" — quân đứng theo toạ độ bạn xếp, chứ không theo hàng-và-nhóm nữa. Muốn một
ô to hơn hẳn thì mở tab **Xếp Đội Hình**, chọn đúng ô ấy, rồi khai `Scale` / `SpriteCols` /
`SpriteRows` **ngay trên nó**.

Bấm `Soát lỗi` sẽ kêu đúng những trường thật sự bị mất, và **im lặng** với những trường vẫn
còn tác dụng.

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
3. **Lính *bên trong* một ô xếp thành khối** `SpriteCols`×`SpriteRows`, không tự dàn thành
   dải cong. Muốn một ô trông như dải thì khai `SpriteCols` lớn + `"SpriteRows": 1` trên ô.

> Hai điều từng nằm trong danh sách này đã hết là hạn chế (2026-08-20): **ảo ảnh (phantom)**
> nay sao chép nguyên đội hình bản gốc, không tách lại thành khối vuông nữa; còn núm
> `bowDepth`/`wingOffset` đã **xoá khỏi Inspector Unity** cùng enum `RowShape` — độ cong nằm
> trong `EY` của từng ô, độ lệch cánh nằm trong `X` của ô `Neo`, tức là **sửa hình = sửa
> formations.json**, không phải mở Unity.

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

- **Sửa bằng chuột thay vì gõ JSON**: mục [Mở bàn công cụ](#mở-bàn-công-cụ--cách-dễ-nhất-không-phải-gõ-json)
  — menu `CTXD ▸ Bàn Công Cụ` trong Unity.
- **Tra cứu TẤT CẢ trường config** (không riêng đội hình — cả tướng, chiến pháp, màn chơi…):
  **[config-reference.md](config-reference.md)**. Tài liệu này dạy CÁCH LÀM có ví dụ; file kia
  là bảng tra CHÍNH XÁC từng trường, sinh tự động nên luôn khớp mã nguồn — và đó không phải
  lời hứa suông: có một test mở đúng file `.md` đã commit ra so với mã nguồn, lệch một chữ là
  bộ test **đỏ** kèm câu bảo chạy lại `gendocs`.
- **Soát lỗi dữ liệu config**: mục [4.1](#41-lệnh-validate--bắt-máy-dò-hộ-không-cần-vào-trận) —
  một lệnh quét sạch `Server/data/`, bắt được cả lỗi gõ sai tên trường mà game vốn nuốt im lặng.
- Bản thiết kế đầy đủ (bối cảnh và lý do từng quyết định):
  `docs/superpowers/specs/2026-08-16-config-workbench-design.md`
- Mã nguồn bàn công cụ: `Assets/Ctxd/Editor/Workbench/` (phần vẽ) ·
  `Assets/Ctxd/Config/` (mọi luật, thuần C#, có test)
- Mã nguồn đọc file: `Assets/Ctxd/Config/FormationLoader.cs` · nối vào tướng: `Server/ScenarioLoader.cs`
- Mã nguồn dựng đội hình: `Assets/Ctxd/Battle/Sim/Formation.cs` (`FromCells`) ·
  vẽ trên sân: `Assets/Ctxd/Battle/BattleSideField.cs`
