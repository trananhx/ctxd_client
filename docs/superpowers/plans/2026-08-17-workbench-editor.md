# Bàn Công Cụ Config — cửa sổ Unity Editor — Kế hoạch triển khai

> **Cho người/agent thực thi:** BẮT BUỘC dùng `superpowers:subagent-driven-development`.

**Mục tiêu:** Một cửa sổ `CTXD ▸ Bàn Công Cụ` trong Unity Editor, 4 tab, để chủ dự án và người
được bàn giao xếp đội hình bằng chuột và sửa mọi thứ config mà không phải gõ JSON.

**Kiến trúc — điểm quyết định:** **tách MÔ HÌNH khỏi PHẦN VẼ**. Mọi logic thật (bám lưới, đối
xứng, hoàn tác, đổi thế, phép toán toạ độ, đọc/ghi file) viết bằng **C# thuần** đặt trong
`Assets/Ctxd/Config/` — nơi `dotnet test` đã gom sẵn, kiểm được offline trong 50ms. Phần
`OnGUI` chỉ vẽ và bắt chuột, mỏng nhất có thể.

Bảng mô tả 106 trường + bộ soát lỗi của Đợt 2 **đã nằm trong `Assets/`** nên Editor dùng thẳng
được. Không có nguồn sự thật thứ hai.

**Tech Stack:** C# net8.0 (mô hình) + Unity 6000.2.8f1 IMGUI (`EditorWindow`, `OnGUI`,
`Handles`). Không UIToolkit — dự án chưa có UXML nào, và IMGUI hợp với canvas kéo thả.

**Spec:** `docs/superpowers/specs/2026-08-16-config-workbench-design.md` mục 6.1–6.7

## Ràng buộc toàn cục

- **Mốc chuẩn:** `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj` — đầu kế hoạch **239
  test xanh** trên `main` @21cca74. Nghiệm thu theo **ĐỘ TĂNG**.
- **`Assets/Ctxd/Config/**` phải THUẦN C#** — không `UnityEngine`, không `UnityEditor`. Đây là
  điều kiện để `dotnet test` và `Server` biên dịch được nó. Mã Unity đi vào
  `Assets/Ctxd/Editor/Workbench/`.
- **KHÔNG chép lại bảng mô tả.** Mọi nhãn, giá trị hợp lệ, mô tả, mặc định lấy từ
  `Ctxd.Config.ConfigSchema`. Chép là phá nguyên tắc cả Đợt 2 dựng lên.
- **Ghi `formations.json` phải qua `FormationLoader.ToJson`** — định dạng một-dòng-mỗi-ô đã tốn
  hẳn một vòng sửa mới có.
- **Sao lưu `.bak` trước khi ghi đè.**
- Bình luận code + chữ trên giao diện: **TIẾNG VIỆT**.
- **⚠️ Server GAME của chủ dự án chạy ở cổng 5005, tên tiến trình cũng là `CtxdServer`.**
  TUYỆT ĐỐI KHÔNG `Stop-Process -Name CtxdServer` / `taskkill /IM CtxdServer.exe`.
- **Unity MCP:** tham số instance tên là **`instance`** (không phải `unity_instance`), giá trị
  `ctxd_client@f062b543`. `execute_code` KHÔNG cho `using` ở đầu — phải qualify đầy đủ
  (`UnityEngine.Object`, `System.Text.StringBuilder`).

---

## Cấu trúc file

| File | Trách nhiệm | Loại |
|---|---|---|
| `Assets/Ctxd/Config/FormationLoader.cs` | **Chuyển từ `Server/`** — DTO + `Load`/`ToJson`/preset | Di dời |
| `Assets/Ctxd/Config/FormationEditModel.cs` | Mô hình sửa đội hình: ô, chọn, kéo, bám lưới, đối xứng, hoàn tác, đổi thế | Tạo |
| `Assets/Ctxd/Config/ConfigDocStore.cs` | Đọc/ghi file JSON có sao lưu + kiểm hợp lệ trước khi ghi | Tạo |
| `Assets/Ctxd/Editor/Workbench/CtxdWorkbench.cs` | `EditorWindow`, 4 tab, thanh công cụ, khay soát lỗi | Tạo |
| `Assets/Ctxd/Editor/Workbench/FieldDrawer.cs` | Vẽ ô nhập từ `FieldSpec` (IMGUI) | Tạo |
| `Assets/Ctxd/Editor/Workbench/TabFormation.cs` | Canvas kéo thả | Tạo |
| `Assets/Ctxd/Editor/Workbench/TabGeneral.cs` | Tướng & chiến pháp | Tạo |
| `Assets/Ctxd/Editor/Workbench/TabStage.cs` | Màn chơi & địa hình | Tạo |
| `Assets/Ctxd/Editor/Workbench/TabFx.cs` | FX & ngoại hình | Tạo |
| `Tests/CtxdSim.Tests/CtxdSim.Tests.csproj` | Bỏ dòng gom `Server\FormationLoader.cs` (đã vào glob Config) | Sửa |
| `Tests/CtxdSim.Tests/FormationEditModelTests.cs` | Test mô hình sửa đội hình | Tạo |

---

### Task 1: Di dời `FormationLoader` vào `Assets/Ctxd/Config/`

**Vì sao:** Editor **không** biên dịch được `Server/` (nằm ngoài `Assets/`). Mà tab đội hình
bắt buộc dùng `FormationLoader.ToJson` để giữ định dạng. Di dời là cách duy nhất giữ MỘT bản.

Đã kiểm: `FormationLoader.cs` **0 dòng `UnityEngine`**, chỉ dùng `System.*`, `Ctxd.Battle.Sim*`,
`Newtonsoft` — cả ba đều có trong Unity. Ba đường biên dịch sau khi dời:
`Server/CtxdServer.csproj` đã glob `..\Assets\Ctxd\Config\**\*.cs` ✓ ·
test csproj đã glob `..\..\Assets\Ctxd\Config\**\*.cs` ✓ (**phải bỏ** dòng
`<Compile Include="..\..\Server\FormationLoader.cs" />` kẻo trùng) · Unity biên dịch `Assets/` ✓.

**Giữ nguyên namespace `Ctxd.Server`** — đổi sẽ đụng ~15 nơi gọi (`Program.cs`,
`ScenarioLoader.cs`, 2 file test). Thư mục ≠ namespace trong C#. Thêm một dòng chú thích đầu
file giải thích vì sao file `Ctxd.Server` lại nằm ở `Assets/Ctxd/Config/`.

- [ ] **Bước 1:** `git mv Server/FormationLoader.cs Assets/Ctxd/Config/FormationLoader.cs`
- [ ] **Bước 2:** bỏ dòng `<Compile Include="..\..\Server\FormationLoader.cs" />` khỏi test csproj
- [ ] **Bước 3:** thêm chú thích đầu file (vì sao ở đây, ai dùng)
- [ ] **Bước 4:** `dotnet test` → **0 FAIL, đúng 239** (di dời không đổi hành vi);
      `dotnet run --project Server/CtxdServer.csproj -c Release -- validate` → vẫn sạch;
      `-- genformations` → `formations.json` **không đổi một byte** (`git diff` rỗng)
- [ ] **Bước 5:** Unity: `set_active_instance` (tham số `instance`, giá trị `ctxd_client@f062b543`)
      → `refresh_unity` → `read_console` lọc lỗi → **0 lỗi**
- [ ] **Bước 6:** Commit

---

### Task 2: Mô hình sửa đội hình (thuần C#, test đầy đủ)

**Files:** Create `Assets/Ctxd/Config/FormationEditModel.cs`,
`Tests/CtxdSim.Tests/FormationEditModelTests.cs`

**Đây là trái tim của tab đội hình.** Mọi thứ dễ sai nằm ở đây, và ở đây thì test được.

**API cần có:**
```csharp
public sealed class FormationEditModel {
    public List<FormationCellDto> Cells { get; }
    public int Selected { get; set; }          // -1 = không chọn
    public bool TheChien { get; set; }         // false = thế chờ (X/Y), true = thế chiến (EX/EY)
    public bool Dirty { get; }

    public static FormationEditModel Open(FormationDto dto);
    public FormationDto ToDto();

    public int AddCell(float x, float y, int row);   // trả chỉ số ô mới
    public void RemoveSelected();
    public void MoveSelected(float x, float y, bool snap);   // snap → bám lưới 0.5
    public void MirrorHorizontal();          // soi gương: nhân bản ô X>0 sang X<0 (bỏ ô X≈0)
    public void SpreadEvenly();              // dàn đều các ô CÙNG HÀNG theo trục ngang
    public void Undo();                      // ≥20 bước
    public static float Snap(float v);       // làm tròn về bội của 0.5
}
```

**Ngữ nghĩa phải khoá bằng test:**
1. `Snap(0.7f)` = `0.5f`; `Snap(-0.7f)` = `-0.5f`; `Snap(0.75f)` = `1.0f` (làm tròn nửa lên).
2. `MoveSelected` khi `TheChien` **ghi vào `EX`/`EY`**, khi thế chờ ghi vào `X`/`Y`.
   Ô chưa có `EX`/`EY` mà kéo ở thế chiến thì **tự sinh** (không đụng `X`/`Y`).
3. `MirrorHorizontal` **không nhân đôi ô nằm giữa** (|X| < 0.01) và giữ nguyên `Row`/`Troop`.
4. `Undo` lùi được **liên tiếp ≥20 bước** và về đúng trạng thái cũ.
5. `ToDto()` → `FormationLoader.ToJson` → `Load` lại phải ra **cùng dữ liệu** (vòng tròn kín).
6. `Open`/`ToDto` **không đánh rơi trường nào** của `FormationCellDto` (12 trường) — test
   reflection giống lối Đợt 2.

Nghiệm thu: 0 FAIL, tăng đúng số test bạn viết. Báo con số thật.

---

### Task 3: Kho đọc/ghi file + khung cửa sổ

**Files:** Create `Assets/Ctxd/Config/ConfigDocStore.cs`,
`Assets/Ctxd/Editor/Workbench/CtxdWorkbench.cs`

**`ConfigDocStore` (thuần C#, có test):**
```csharp
public static string Read(string dataDir, string file);                    // null nếu thiếu
public static bool Write(string dataDir, string file, string json, out string error);
public static bool WriteFormations(string dataDir, FormationLibraryDto dto, out string error);
```
- Kiểm JSON hợp lệ **trước** khi ghi; sao lưu `.bak` **trước** khi ghi đè; từ chối tên file có
  `/`, `\`, `..`, `:` hoặc không kết thúc `.json`. **Viết test bảng** cho phần từ chối tên.
- `WriteFormations` dùng `FormationLoader.ToJson`.

**`CtxdWorkbench : EditorWindow`:**
- `[MenuItem("CTXD/Bàn Công Cụ")]` mở cửa sổ, cỡ tối thiểu 900×600.
- Thanh trên: 4 nút tab (Đội hình · Tướng & Chiến pháp · Màn chơi & Địa hình · FX & Ngoại hình)
  + nút **Soát lỗi** + nút **Lưu** + chỉ báo "● chưa lưu".
- Khay dưới: kết quả `ConfigValidator.Validate` — mỗi dòng bấm được để nhảy tới chỗ sai.
  Ẩn khi rỗng.
- Tự tìm thư mục dữ liệu: đi ngược lên từ `Application.dataPath` tìm `Server/data`.

**Nghiệm thu:** `refresh_unity` → `read_console` **0 lỗi**; rồi `execute_code` mở cửa sổ:
```csharp
var w = UnityEditor.EditorWindow.GetWindow(System.Type.GetType("Ctxd.EditorTools.CtxdWorkbench, Assembly-CSharp-Editor"));
return w != null ? w.titleContent.text : "KHONG MO DUOC";
```
→ trả về đúng tiêu đề. Rồi đóng lại bằng `w.Close()`.

---

### Task 4: Tab Xếp Đội Hình — canvas kéo thả

**Files:** Create `Assets/Ctxd/Editor/Workbench/TabFormation.cs`

Bố cục ba cột: **thư viện đội hình** | **sân xếp** | **ô đang chọn**.
Dưới cùng: công tắc `Thế chờ ⇄ Thế chiến` + các nút `+ Ô`, `Đối xứng ngang`, `Dàn đều`,
`Hoàn tác`, `Lưu`.

**Yêu cầu vẽ:**
1. Ô = khối màu theo binh chủng + nhãn viết tắt (`Ky`/`Th`/`Cu`/`Xa`/`Mu`) + số hàng logic.
   Ô đang chọn có viền nổi bật.
2. **Mũi tên "↑ hướng địch"** vẽ cố định — thiếu nó người dùng nhầm dấu `Y`.
3. `Y` **âm là về phía địch** = **lên trên màn hình**. Đừng lật dấu ngầm ở chỗ khác.
4. Kéo thả bằng `Event.current` (`MouseDown`/`MouseDrag`/`MouseUp`), **bám lưới 0.5**, giữ
   `Alt` (`Event.current.alt`) để nhả tự do.
5. Thế còn lại vẽ **mờ chồng lên** để thấy quãng di chuyển.
6. Vẽ lưới nhạt làm nền.

**Toàn bộ thao tác gọi thẳng `FormationEditModel`** — tab này KHÔNG được tự tính toạ độ, bám
lưới hay đối xứng. Nếu thấy mình đang viết phép toán trong `OnGUI` thì đó là dấu hiệu logic
đang lọt ra khỏi mô hình đã test.

**Nghiệm thu:** Unity 0 lỗi; `execute_code` mở cửa sổ, gán mô hình một đội hình thật rồi gọi
`MirrorHorizontal()`/`Undo()` qua reflection, đọc lại `Cells.Count` → đúng như test kỳ vọng;
bấm Lưu rồi `git diff Server/data/formations.json` → **định dạng vẫn một dòng mỗi ô**, sau đó
`git checkout --` trả nguyên trạng.

---

### Task 5: Bộ vẽ ô nhập từ bảng mô tả

**Files:** Create `Assets/Ctxd/Editor/Workbench/FieldDrawer.cs`

`public static bool Draw(FieldSpec f, JObject obj, ArtCatalog art)` — vẽ đúng ô nhập theo
`f.Kind`, trả `true` nếu người dùng vừa đổi giá trị:

| Kind | Ô nhập |
|---|---|
| `Text` | `EditorGUILayout.TextField` |
| `Int` / `Number` | `IntField` / `FloatField` |
| `Bool` | `Toggle` |
| `Enum` | **`Popup` từ `f.Allowed`** — không cho gõ tự do |
| `Ref` | `Popup` lấy Id từ file đích (`f.RefTarget`) |
| `ArtId` | `Popup` từ danh sách mã hình |
| `List` | danh sách thêm/xoá; có `Allowed` thì mỗi dòng là `Popup` |
| `Map` | các cặp khoá–giá trị; khoá là `Popup` nếu có `Allowed` |
| `Nested` | nút gập mở form con (đệ quy); `IsList` thì thêm/xoá/đổi thứ tự |

- **Mỗi ô có nhãn kèm chú thích `f.Desc`** (dùng `GUIContent(label, tooltip)`) — đây là chỗ 106
  mô tả tiếng Việt phát huy tác dụng.
- Trường `Required` mà rỗng → nền đỏ nhạt.
- Làm việc trên `JObject` (không dùng DTO) — giống bộ soát lỗi, và bắt được cả khoá lạ.

---

### Task 6: Tab Tướng & Chiến Pháp

**Files:** Create `Assets/Ctxd/Editor/Workbench/TabGeneral.cs`

- Cột trái: danh sách tướng từ `roster.json` (ô lọc). Chọn được file nguồn (`roster.json` hoặc
  một `stage_*.json`).
- Cột phải: form dựng bằng `FieldDrawer` từ bảng `general`.
- **Trình soạn chiến pháp:** `Skill1`/`Skill2` mở form con (bảng `tactic`); `Program` là danh
  sách bước, mỗi bước một khối gập gồm **Chọn ai** → **Điều kiện** → **Làm gì**, thêm/xoá/đổi
  thứ tự được.
- **Câu tóm tắt tiếng Việt** dưới mỗi bước, ghép từ giá trị đang chọn.
- Nút **Nhân bản tướng**.

---

### Task 7: Tab Màn Chơi & Địa Hình + Tab FX & Ngoại Hình

**Files:** Create `TabStage.cs`, `TabFx.cs`

**Màn chơi:** danh sách từ `stages.json`; chọn màn → mở luôn `<Id>.json`. Hai phe thêm tướng
bằng cách **chọn từ roster**. **Tạo màn mới sinh cả hai chỗ** (mục trong `stages.json` + file
`<Id>.json`) — đây là lỗi hay gặp nhất khi làm tay. Cảnh báo lệch thẻ màn lấy từ
`ConfigValidator`, đừng tự tính.

**FX:** duyệt 8 mã hình (`Assets/Ctxd/Sample/Visuals/unit_*.asset`) + prefab FX dưới
`Assets/Ctxd/Generated/FX/`. Bấm một mã → hiện **những chỗ đang dùng nó**. Gán nhanh
`VisualId`/`LowHpVisualId`/`LastRowMiddleVisualId`. Không cần xem trước ảnh (chủ dự án đã chốt).

---

### Task 8: Hoàn thiện + tài liệu bàn giao

- Khay soát lỗi: bấm dòng lỗi → nhảy đúng tab + đúng bản ghi + tô sáng trường sai.
- `Ctrl+S` lưu, `Ctrl+Z` hoàn tác, `Delete` xoá ô đang chọn.
- Cảnh báo khi đóng cửa sổ lúc chưa lưu.
- Thêm mục **"Mở bàn công cụ"** vào đầu `docs/formations-guide.md`: vào Unity, menu
  `CTXD ▸ Bàn Công Cụ`. Viết cho người không biết lập trình.
- Chạy `gendocs` lại nếu có đụng bảng mô tả (có test ép tài liệu khớp mã nguồn).

**Nghiệm thu cuối:** Unity 0 lỗi 0 cảnh báo; mở cửa sổ, đi hết 4 tab bằng `execute_code`;
`git status Server/data/` sạch.

---

## Tự soát kế hoạch

**Phủ spec:** 6.1-6.2 → Task 3+5; 6.3 → Task 2+4; 6.4 → Task 6; 6.5-6.6 → Task 7; 6.7 → Task 3+8.

**Khác spec:** không có — kế hoạch này quay về đúng spec gốc (EditorWindow). Nhánh
`feature/workbench-web` (2 commit, API web) giữ lại chưa merge, phòng khi sau này muốn bản
không cần Unity.

**Nhất quán kiểu:** mô hình và kho file trả `bool` + `out string error`. Tab làm việc trên
`JObject`, trừ tab đội hình dùng `FormationEditModel`. Mọi nhãn/giá trị hợp lệ từ
`ConfigSchema`, không nơi nào tự khai.
