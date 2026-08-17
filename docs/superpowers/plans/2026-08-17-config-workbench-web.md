# Bàn Công Cụ Config — giao diện web cục bộ — Kế hoạch triển khai

> **Cho người/agent thực thi:** BẮT BUỘC dùng `superpowers:subagent-driven-development`.
> Các bước dùng checkbox (`- [ ]`).

**Mục tiêu:** Cho chủ dự án (và người được bàn giao) một giao diện **kéo thả xếp đội hình +
sửa mọi thứ config** chạy trong trình duyệt, mở bằng đúng một lệnh, không cần Unity.

**Kiến trúc:** `Server` (đã có) mọc thêm chế độ `workbench` — dựng `HttpListener` cục bộ,
phục vụ một trang web và mấy điểm cuối JSON. **Trang web KHÔNG tự khai lại bảng mô tả** — nó
hỏi máy chủ và nhận về `ConfigSchema` đã dựng sẵn ở Đợt 2. Một nguồn sự thật, không chép.

Lưu file thì gọi ngược lại máy chủ → ghi thẳng vào `Server/data/*.json` (có sao lưu `.bak`),
không phải tải về rồi chép tay như trang tĩnh bắt buộc. Soát lỗi thì gọi thẳng
`ConfigValidator` đã test 3 vòng, không viết lại bằng JavaScript.

**Tech Stack:** C# net8.0 (`System.Net.HttpListener` — **có sẵn trong thư viện chuẩn, không
thêm gói nào**), HTML + CSS + JavaScript thuần (không framework, không CDN — phải chạy được
khi máy không có mạng).

**Spec:** `docs/superpowers/specs/2026-08-16-config-workbench-design.md` mục 6.3–6.7

## Ràng buộc toàn cục

- **Mốc chuẩn:** `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj` — đầu kế hoạch **239
  test xanh** trên `main` @21cca74. Nghiệm thu theo **ĐỘ TĂNG**.
- **KHÔNG chép bảng mô tả sang JavaScript.** Mọi nhãn trường, giá trị hợp lệ, mô tả, mặc định
  đều phải lấy từ `/api/schema`. Chép là phá đúng nguyên tắc cả Đợt 2 dựng lên.
- **KHÔNG thêm gói NuGet, KHÔNG dùng CDN, KHÔNG framework JS.** Người được bàn giao có thể
  ngồi máy không mạng.
- Chỉ nghe trên `127.0.0.1` — **không mở ra mạng ngoài**. Đây là công cụ cục bộ, và nó có
  quyền GHI FILE.
- **Ghi file luôn sao lưu `.bak` trước.** Dùng lại `FormationLoader.ToJson` cho
  `formations.json` — tuyệt đối không tự serialize, sẽ phá định dạng một-dòng-mỗi-ô đã cứu ở
  Đợt 1.
- `Assets/Ctxd/Config/**` vẫn phải **thuần C#** (không `UnityEngine`/`UnityEditor`) — mã mới
  của kế hoạch này nằm ở `Server/`, nhưng đừng lỡ tay đụng vào đó.
- Bình luận code + chữ trên giao diện: **TIẾNG VIỆT**.
- Commit sau mỗi task.

---

## Cấu trúc file

| File | Trách nhiệm | Loại |
|---|---|---|
| `Server/Workbench/WorkbenchHost.cs` | `HttpListener`, định tuyến, phục vụ file tĩnh | Tạo |
| `Server/Workbench/WorkbenchApi.cs` | Các điểm cuối JSON (schema / data / validate / art) | Tạo |
| `Server/Workbench/www/index.html` | Khung trang + 4 tab | Tạo |
| `Server/Workbench/www/app.css` | Kiểu dáng | Tạo |
| `Server/Workbench/www/core.js` | Gọi API, trạng thái chung, bộ sinh form từ bảng mô tả | Tạo |
| `Server/Workbench/www/tab-formation.js` | Tab xếp đội hình (canvas SVG kéo thả) | Tạo |
| `Server/Workbench/www/tab-general.js` | Tab tướng & chiến pháp | Tạo |
| `Server/Workbench/www/tab-stage.js` | Tab màn chơi & địa hình | Tạo |
| `Server/Workbench/www/tab-fx.js` | Tab FX & ngoại hình | Tạo |
| `Server/Program.cs` | Thêm chế độ `workbench` | Sửa |
| `Server/CtxdServer.csproj` | Chép thư mục `www` sang thư mục chạy | Sửa |
| `Tests/CtxdSim.Tests/WorkbenchApiTests.cs` | Test hợp đồng API (thuần C#) | Tạo |
| `.claude/launch.json` | Để công cụ xem trước tự khởi động được | Tạo |

Tách JS theo tab (thay vì một file lớn) vì mỗi tab là một màn hình độc lập, và file 2000 dòng
là file không ai đọc nổi.

---

### Task 1: Máy chủ web cục bộ + điểm cuối bảng mô tả

**Files:**
- Create: `Server/Workbench/WorkbenchHost.cs`, `Server/Workbench/WorkbenchApi.cs`
- Create: `Server/Workbench/www/index.html` (tạm: một trang "chào" để kiểm phục vụ tĩnh)
- Modify: `Server/Program.cs`, `Server/CtxdServer.csproj`
- Test: `Tests/CtxdSim.Tests/WorkbenchApiTests.cs`

**Interfaces:**
- Produces: `Ctxd.Server.Workbench.WorkbenchApi.SchemaJson()` → `string` (JSON của toàn bộ
  `ConfigSchema`); `WorkbenchHost.Start(int port, string webRoot, string dataDir)` →
  chạy blocking cho tới khi bấm Ctrl+C.

**Hợp đồng `/api/schema`** — mảng các bảng, mỗi bảng:
```json
{ "id": "cell", "name": "Ô đội hình", "owner": "formations.json → Cells",
  "fields": [ { "name": "X", "kind": "Number", "kindVi": "số", "default": "0",
                "desc": "Lệch NGANG…", "allowed": null, "refTarget": null,
                "required": false, "isList": false } ] }
```
`kindVi` là tên tiếng Việt — **lấy từ cùng bảng dịch mà `ConfigDocGen` đang dùng**, đừng viết
lại bảng dịch thứ hai (có test ép điều này ở Task 2).

- [ ] **Bước 1: Viết test thất bại**

Tạo `Tests/CtxdSim.Tests/WorkbenchApiTests.cs`:

```csharp
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Server.Workbench;

namespace Ctxd.Tests
{
    /// <summary>Hợp đồng API của bàn công cụ web. Trang web KHÔNG tự khai bảng mô tả —
    /// nó hỏi máy chủ, nên hình dạng JSON này là hợp đồng phải giữ.</summary>
    public class WorkbenchApiTests
    {
        [Fact]
        public void Schema_Json_Co_Du_7_Bang_Va_Moi_Truong_Deu_Co_Nhan_Tieng_Viet()
        {
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());

            Assert.Equal(Ctxd.Config.ConfigSchema.All.Count, arr.Count);
            foreach (var t in arr)
            {
                Assert.False(string.IsNullOrWhiteSpace((string)t["id"]));
                Assert.False(string.IsNullOrWhiteSpace((string)t["name"]));
                Assert.NotEmpty(t["fields"]);
                foreach (var f in t["fields"])
                {
                    Assert.False(string.IsNullOrWhiteSpace((string)f["name"]));
                    Assert.False(string.IsNullOrWhiteSpace((string)f["desc"]),
                        $"{t["id"]}.{f["name"]} thiếu mô tả");
                    Assert.False(string.IsNullOrWhiteSpace((string)f["kindVi"]),
                        $"{t["id"]}.{f["name"]} thiếu tên kiểu tiếng Việt");
                }
            }
        }

        [Fact]
        public void Schema_Json_Cho_Truong_Chon_Liet_Ke_Du_Gia_Tri_Hop_Le()
        {
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());
            var cell = arr.First(t => (string)t["id"] == "cell");
            var troop = cell["fields"].First(f => (string)f["name"] == "Troop");

            var allowed = troop["allowed"].Select(x => (string)x).ToArray();
            Assert.Equal(new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" }, allowed);
        }

        [Fact]
        public void Schema_Json_Giu_Duoc_Tro_Toi_Dau_Cua_Truong_Tham_Chieu()
        {
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());
            var general = arr.First(t => (string)t["id"] == "general");
            var fid = general["fields"].First(f => (string)f["name"] == "FormationId");

            Assert.Equal("formation", (string)fid["refTarget"]);
        }
    }
}
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~WorkbenchApiTests`
Kỳ vọng: LỖI BIÊN DỊCH — namespace `Ctxd.Server.Workbench` chưa có.

- [ ] **Bước 3: Viết máy chủ**

`WorkbenchApi.SchemaJson()` — duyệt `ConfigSchema.All`, dựng JSON theo hợp đồng trên.
**Tên kiểu tiếng Việt phải lấy từ `ConfigDocGen`** (mở nó ra xem hàm dịch tên là gì; nếu hàm
đó `private` thì đổi thành `internal`/`public` — **đừng viết lại bảng dịch thứ hai**).

`WorkbenchHost.Start(port, webRoot, dataDir)`:
- `HttpListener` nghe `http://127.0.0.1:{port}/` — **chỉ 127.0.0.1**.
- `GET /` → `index.html`; `GET /<tên file>` → file trong `webRoot` (chỉ `.html`/`.css`/`.js`,
  đặt `Content-Type` đúng, **chặn `..` trong đường dẫn**).
- `GET /api/schema` → `SchemaJson()`, `Content-Type: application/json; charset=utf-8`.
- In ra địa chỉ để người dùng bấm, rồi chạy tới khi Ctrl+C.

`Server/Program.cs`: thêm `case "workbench": return Workbench();` — tự tìm thư mục `www`
(cạnh exe trước, không có thì lần ngược lên như `ResolveDataDir` đang làm), cổng mặc định
**5177**, cho phép `-- workbench 5180` để đổi cổng. Cập nhật bình luận `<summary>` liệt kê mode.

`Server/CtxdServer.csproj`: chép `Workbench/www/**` sang thư mục chạy:
```xml
  <ItemGroup>
    <None Include="Workbench\www\**\*" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
```

`index.html` ở task này chỉ cần một trang tối giản in "Bàn Công Cụ Config" và gọi
`/api/schema` rồi hiện số bảng đọc được — đủ để chứng minh cả hai đường (tĩnh + API) chạy.

- [ ] **Bước 4: Chạy test + chạy thật**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj` → 0 FAIL, tăng đúng +3.

Chạy máy chủ **ở nền** (đừng chặn phiên làm việc):
`dotnet run --project Server/CtxdServer.csproj -c Release -- workbench`
Rồi kiểm bằng `curl`:
- `curl -s http://127.0.0.1:5177/api/schema | head -c 200` → thấy JSON
- `curl -s http://127.0.0.1:5177/ | head -c 200` → thấy HTML
- `curl -s -o /dev/null -w "%{http_code}" http://127.0.0.1:5177/../Program.cs` → **không được** 200

**Tắt máy chủ bạn vừa bật khi xong.** Đừng đụng tiến trình nào khác của người dùng
(cổng 5005 là server game — KHÔNG đụng).

- [ ] **Bước 5: Commit**

```bash
git add Server/Workbench Server/Program.cs Server/CtxdServer.csproj Tests/CtxdSim.Tests/WorkbenchApiTests.cs
git commit -m "feat(workbench): máy chủ web cục bộ + điểm cuối bảng mô tả (một nguồn sự thật, không chép sang JS)"
```

---

### Task 2: Điểm cuối đọc/ghi dữ liệu + soát lỗi + kho ngoại hình

**Files:**
- Modify: `Server/Workbench/WorkbenchApi.cs`, `Server/Workbench/WorkbenchHost.cs`
- Test: `Tests/CtxdSim.Tests/WorkbenchApiTests.cs`

**Interfaces:**
- Produces: `WorkbenchApi.ListFiles(dataDir)` → JSON; `WorkbenchApi.ReadFile(dataDir, name)` →
  `string`; `WorkbenchApi.WriteFile(dataDir, name, content, out string error)` → `bool`;
  `WorkbenchApi.ValidateJson(dataDir, artIds)` → JSON; `WorkbenchApi.ArtJson(repoRoot)` → JSON

**Hợp đồng:**
- `GET /api/files` → `[{ "name":"roster.json", "type":"roster" }, …]`, `type` ∈
  `roster` | `formations` | `stages` | `scenario`.
- `GET /api/data?file=roster.json` → nội dung thô (`text/plain; charset=utf-8`).
- `POST /api/data?file=roster.json` (thân là nội dung mới) → `{"ok":true}` hoặc
  `{"ok":false,"error":"…"}`. **Sao lưu `.bak` trước khi ghi.** Từ chối tên file có `/`, `\`,
  `..`, hoặc không kết thúc `.json`.
- `GET /api/validate` → `[{ "level":"Error", "file":"roster.json",
  "path":"Generals[0].Troop", "message":"…", "suggestion":"ý bạn là ThuongBinh?" }, …]`
- `GET /api/art` → `{ "visualIds":["2","10",…], "fx":["eff/formation/att/top/1", …] }`.
  `visualIds` lấy từ tên file `Assets/Ctxd/Sample/Visuals/unit_*.asset`; `fx` lấy từ tên file
  `.prefab` dưới `Assets/Ctxd/Generated/FX/` (đường dẫn tương đối, bỏ đuôi).
  Thiếu thư mục → trả mảng rỗng, **không ném lỗi**.

- [ ] **Bước 1: Viết test thất bại**

Thêm vào `WorkbenchApiTests.cs` — test dựng thư mục tạm rồi tự dọn:

```csharp
        [Fact]
        public void Ghi_File_Tao_Ban_Sao_Luu_Truoc_Khi_Ghi_De()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ctxd_wb_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                string f = System.IO.Path.Combine(dir, "roster.json");
                System.IO.File.WriteAllText(f, "{\"Generals\":[]}");

                Assert.True(WorkbenchApi.WriteFile(dir, "roster.json", "{\"Generals\":[{\"Id\":\"x\"}]}", out var err), err);

                Assert.True(System.IO.File.Exists(f + ".bak"), "phải sao lưu .bak trước khi ghi đè");
                Assert.Contains("\"x\"", System.IO.File.ReadAllText(f));
                Assert.Contains("\"Generals\":[]", System.IO.File.ReadAllText(f + ".bak"));
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }

        [Theory]
        [InlineData("../Program.cs")]
        [InlineData("sub/roster.json")]
        [InlineData("roster.txt")]
        [InlineData("")]
        public void Ghi_File_TU_CHOI_Ten_Nguy_Hiem(string ten)
        {
            string dir = System.IO.Path.GetTempPath();
            Assert.False(WorkbenchApi.WriteFile(dir, ten, "{}", out _));
        }

        [Fact]
        public void Ghi_File_TU_CHOI_JSON_Hong_De_Khong_Pha_File_Dang_Chay()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ctxd_wb_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                string f = System.IO.Path.Combine(dir, "roster.json");
                System.IO.File.WriteAllText(f, "{\"Generals\":[]}");

                Assert.False(WorkbenchApi.WriteFile(dir, "roster.json", "{ hong hoc", out var err));
                Assert.False(string.IsNullOrEmpty(err));
                Assert.Equal("{\"Generals\":[]}", System.IO.File.ReadAllText(f));   // file cũ KHÔNG bị đụng
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }

        [Fact]
        public void Validate_Json_Tra_Ve_Mang_Rong_Khi_Du_Lieu_That_SACH()
        {
            string dir = Ctxd.Server.ScenarioLoader.ResolveDataDir();
            var arr = JArray.Parse(WorkbenchApi.ValidateJson(dir, null));
            Assert.Empty(arr);
        }
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test … --filter FullyQualifiedName~WorkbenchApiTests`
Kỳ vọng: LỖI BIÊN DỊCH — `WriteFile`/`ValidateJson` chưa có.

- [ ] **Bước 3: Viết các điểm cuối**

Chú ý ba điều:
1. **Kiểm JSON hợp lệ TRƯỚC khi ghi** (`JToken.Parse` trong `try`) — người dùng lưu một file
   hỏng là server game không nạp được nữa.
2. **Sao lưu `.bak` trước**, và chỉ ghi đè sau khi đã kiểm.
3. `ValidateJson` dùng lại `ConfigValidator` + đúng khối nạp mà `ConfigValidatorTests` đã viết
   (đọc `Tests/CtxdSim.Tests/ConfigValidatorTests.cs` khoảng dòng 388-440 lấy khuôn). Đừng
   viết lại luật nào.

Nối vào `WorkbenchHost` định tuyến cho 4 đường mới.

- [ ] **Bước 4: Chạy test + kiểm bằng curl**

Chạy: `dotnet test …` → 0 FAIL, tăng đúng +6.
Bật máy chủ ở nền rồi:
- `curl -s http://127.0.0.1:5177/api/files`
- `curl -s "http://127.0.0.1:5177/api/data?file=formations.json" | head -c 120`
- `curl -s http://127.0.0.1:5177/api/validate` → `[]`
- `curl -s http://127.0.0.1:5177/api/art | head -c 200`
Tắt máy chủ khi xong.

- [ ] **Bước 5: Commit**

```bash
git add Server/Workbench Tests/CtxdSim.Tests/WorkbenchApiTests.cs
git commit -m "feat(workbench): điểm cuối đọc/ghi dữ liệu (sao lưu + chặn JSON hỏng) + soát lỗi + kho art"
```

---

### Task 3: Khung trang + bộ sinh form từ bảng mô tả

**Files:**
- Rewrite: `Server/Workbench/www/index.html`
- Create: `Server/Workbench/www/app.css`, `Server/Workbench/www/core.js`
- Create: `.claude/launch.json`

**Nội dung `.claude/launch.json`** (để công cụ xem trước tự bật máy chủ được):
```json
{
  "version": "0.0.1",
  "configurations": [
    {
      "name": "workbench",
      "runtimeExecutable": "dotnet",
      "runtimeArgs": ["run", "--project", "Server/CtxdServer.csproj", "-c", "Release", "--", "workbench"],
      "port": 5177
    }
  ]
}
```

**Khung trang:** thanh trên cùng có tên công cụ + 4 nút tab + nút **Soát lỗi** + nút **Lưu**;
thân là vùng tab; dưới cùng là **khay kết quả soát lỗi** (ẩn khi rỗng, mỗi dòng bấm được để
nhảy tới chỗ sai).

**`core.js` phải có:**
- `api.schema()`, `api.files()`, `api.read(file)`, `api.write(file, text)`, `api.validate()`,
  `api.art()` — bọc `fetch`, ném lỗi có thông điệp tiếng Việt khi hỏng.
- `state` — giữ bảng mô tả, dữ liệu đang mở, cờ "đã sửa chưa".
- **`renderForm(typeSpec, obj, onChange)`** — bộ sinh form từ bảng mô tả. Đây là trái tim:
  mỗi trường vẽ đúng ô nhập theo `kind`:
  | kind | ô nhập |
  |---|---|
  | `Text` | ô chữ |
  | `Int` / `Number` | ô số |
  | `Bool` | hộp kiểm |
  | `Enum` | **danh sách thả xuống từ `allowed`** — không cho gõ tự do |
  | `Ref` | danh sách thả xuống lấy id từ file đích (`refTarget`) |
  | `ArtId` | danh sách thả xuống từ `/api/art` |
  | `List` | danh sách chuỗi thêm/xoá được; nếu có `allowed` thì mỗi dòng là danh sách thả xuống |
  | `Map` | các cặp khoá-giá trị; khoá là danh sách thả xuống nếu có `allowed` |
  | `Nested` | nút mở form con (đệ quy); `isList` thì thêm/xoá/đổi thứ tự được |
  - **Mỗi trường hiện `desc` làm chú thích** (biểu tượng `?` rê chuột hiện, hoặc dòng chữ nhạt
    dưới ô). Đây là chỗ 106 mô tả tiếng Việt phát huy tác dụng.
  - Trường `required` mà bỏ trống → viền đỏ.
- **Cảnh báo rời trang khi chưa lưu** (`beforeunload`).

**Kiểu dáng:** tối giản, chữ đủ to, tương phản rõ. Không framework. Không tải font ngoài.

- [ ] **Bước 1: Viết trang**

(Không có test tự động cho JS — nghiệm thu bằng trình duyệt ở bước 2.)

- [ ] **Bước 2: Nghiệm thu bằng trình duyệt**

Dùng công cụ xem trước: `preview_start` với tên `workbench`, rồi:
- `preview_snapshot` → thấy đủ 4 tab và các nút.
- `preview_console_logs` lọc lỗi → **0 lỗi**.
- `preview_screenshot` → nhìn bằng mắt xem có vỡ layout không.
- `preview_resize` mobile → không được tràn ngang.

- [ ] **Bước 3: Commit**

```bash
git add Server/Workbench/www .claude/launch.json
git commit -m "feat(workbench): khung trang 4 tab + bộ sinh form từ bảng mô tả (mọi nhãn lấy từ máy chủ)"
```

---

### Task 4: Tab Xếp Đội Hình — canvas kéo thả

**Files:**
- Create: `Server/Workbench/www/tab-formation.js`
- Modify: `index.html`, `app.css`

**Đây là tính năng chủ dự án yêu cầu đầu tiên.** Bố cục:

```
┌─ Thư viện ────┬─ Sân xếp (SVG) ─────────────┬─ Ô đang chọn ──┐
│ ▸ Mũi Tên     │       ↑ hướng địch          │ Binh chủng  ▼  │
│ ▸ Cánh Cung   │                             │ Hàng logic  0  │
│ ▸ Cánh Trái   │      ◻   ◻   ◻              │ X  -1.0        │
│ ▸ Cánh Phải   │        ◻   ◻                │ Y   0.0        │
│ ▸ Hàng Ngang  │                             │ □ Neo          │
│               │   lưới 0.5 · Alt = nhả tự do│ Ngoại hình ▼   │
│ [+ Tạo mới]   │                             │ Cỡ   1.0       │
│ [Nhân bản]    │                             │ Tỉ trọng 1.0   │
│ [Xoá]         │                             │ [Xoá ô]        │
└───────────────┴─────────────────────────────┴────────────────┘
 ( ) Thế chờ  (•) Thế chiến    [+ Ô] [Đối xứng ngang] [Dàn đều] [Hoàn tác] [Lưu]
```

**Yêu cầu hành vi:**
1. Ô vẽ bằng khối màu theo binh chủng + nhãn viết tắt (`Ky`/`Th`/`Cu`/`Xa`/`Mu`) và số hàng
   logic. Ô đang chọn có viền nổi bật.
2. **Kéo thả** bằng chuột. **Bám lưới 0.5**, giữ `Alt` để nhả tự do.
3. **Mũi tên "↑ hướng địch"** vẽ cố định trên canvas — thiếu nó là người dùng nhầm dấu `Y`.
4. **Công tắc Thế chờ ⇄ Thế chiến**: đổi giữa `X`/`Y` và `EX`/`EY` của **cùng bộ ô**
   (không thêm/bớt ô ở thế chiến). Thế còn lại vẽ **mờ chồng lên** để thấy quãng di chuyển.
   Ô chưa khai `EX`/`EY` thì hai thế trùng nhau; kéo ở thế chiến là tự sinh `EX`/`EY`.
5. **Đối xứng ngang**: soi gương nửa trái sang phải. Thao tác chiếm phần lớn thời gian khi xếp
   tay, nên phải có.
6. **Hoàn tác** ít nhất 20 bước.
7. Ô mới thêm đặt ở chỗ trống gần tâm, `Row` = hàng của ô đang chọn.
8. **Lưu** gọi `POST /api/data?file=formations.json` — máy chủ dùng `FormationLoader.ToJson`
   nên định dạng một-dòng-mỗi-ô được giữ.

**Toạ độ:** `X` sang phải là dương; `Y` **âm là về phía địch** (lên trên màn hình). Vẽ sao cho
người dùng thấy đúng trực giác đó — **đừng lật dấu ngầm**.

- [ ] **Bước 1: Viết tab**

- [ ] **Bước 2: Nghiệm thu bằng trình duyệt**

- `preview_start`, `preview_snapshot` → thấy danh sách đội hình thật từ `formations.json`.
- `preview_click` chọn `canhcung` → `preview_screenshot`: thấy 12 ô, hàng đầu thẳng.
- Bật **Thế chiến** → chụp lại: ô giữa mỗi hàng **nhô lên trên** (vì `EY = -0.55`).
- `preview_eval` kéo một ô rồi đọc lại trạng thái → toạ độ bám lưới 0.5.
- `preview_console_logs` lọc lỗi → **0 lỗi**.
- Bấm Lưu, rồi `git diff Server/data/formations.json` → **định dạng vẫn một dòng mỗi ô**.
  Sau khi kiểm xong `git checkout -- Server/data/formations.json` để trả về nguyên trạng.

- [ ] **Bước 3: Commit**

---

### Task 5: Tab Tướng & Chiến Pháp

**Files:** Create `Server/Workbench/www/tab-general.js`; modify `index.html`

- Cột trái: danh sách tướng từ `roster.json` (có ô lọc). Chọn file nguồn được
  (`roster.json` hoặc một `stage_*.json`).
- Cột phải: form sinh từ bảng `general` — mọi nhãn, mô tả, giá trị hợp lệ đều từ `/api/schema`.
- **Trình soạn chiến pháp**: `Skill1`/`Skill2` mở form con (bảng `tactic`). Trong đó `Program`
  là danh sách bước — mỗi bước một thẻ gồm ba cụm **Chọn ai** (`Scope`, `Rows`, `TroopFilter`)
  → **Điều kiện** (`Condition`, `CondValue`) → **Làm gì** (`Action`, `PowerScale`…).
  Thêm/xoá/đổi thứ tự bước.
- **Câu tóm tắt tiếng Việt** dưới mỗi bước, ví dụ: *"Đánh toàn bộ cung binh địch ở mọi hàng,
  sát thương ×1.8"*. Ghép từ giá trị đang chọn.
- Nút **Nhân bản tướng** (đổi `Id` rồi lưu thành tướng mới).

**Nghiệm thu:** chọn `guanyu` → thấy đúng chỉ số; đổi `Troop` chỉ chọn được trong 5 giá trị;
rê chuột vào `Resilience` hiện đúng mô tả (xác suất chia đôi sát thương chiến pháp); mở
`Skill2` thấy form con; console 0 lỗi.

---

### Task 6: Tab Màn Chơi & Địa Hình

**Files:** Create `Server/Workbench/www/tab-stage.js`; modify `index.html`

- Danh sách màn từ `stages.json`; chọn một màn → mở luôn `<Id>.json` tương ứng.
- Form thẻ màn (bảng `stage`) + form kịch bản (bảng `scenario`).
- Hai phe `Offense`/`Defense`: thêm tướng bằng cách **chọn từ roster** (không gõ tay), xoá,
  đổi thứ tự.
- **Cảnh báo lệch ngay trên màn hình** khi `Terrain`/`DefenseNation`/`EnemyCount` của thẻ màn
  không khớp kịch bản — dùng lại `/api/validate`, đừng tự tính.
- **Tạo màn mới**: sinh cả mục trong `stages.json` lẫn file `<Id>.json`, tránh lệch — đây là
  lỗi hay gặp nhất khi làm tay.

---

### Task 7: Tab FX & Ngoại Hình

**Files:** Create `Server/Workbench/www/tab-fx.js`; modify `index.html`

- Duyệt kho từ `/api/art`: danh sách `visualIds` (8 mã) và `fx` (303 prefab), có ô lọc và
  nhóm theo thư mục.
- Bấm một mã → hiện **những chỗ đang dùng nó** (tra trong roster + các stage).
- Gán nhanh: chọn tướng/ô rồi gán `VisualId` / `LowHpVisualId` / `LastRowMiddleVisualId`.
- **Không cần xem trước ảnh thật** (chủ dự án đã chốt) — hiện tên + nơi dùng là đủ.

---

### Task 8: Hoàn thiện + tài liệu

**Files:** modify `www/*`, `docs/formations-guide.md`, `docs/config-reference.md`

1. **Khay soát lỗi**: bấm một dòng lỗi → nhảy tới đúng tab + đúng bản ghi + tô sáng trường sai.
2. **Phím tắt**: `Ctrl+S` lưu, `Ctrl+Z` hoàn tác, `Delete` xoá ô đang chọn.
3. **Chỉ báo "chưa lưu"** trên thanh trên cùng.
4. **Trang chào** khi mới mở: 4 ô lớn dẫn vào 4 tab, kèm một dòng nói tab đó làm gì.
5. **Tài liệu**: thêm mục "Mở bàn công cụ" vào đầu `docs/formations-guide.md` — nói rõ gõ
   `dotnet run --project Server/CtxdServer.csproj -- workbench` rồi mở địa chỉ hiện ra. Viết
   cho người không biết lập trình. Thêm liên kết từ `docs/config-reference.md`.
6. Chạy `gendocs` lại nếu có đụng bảng mô tả (có test ép tài liệu khớp mã nguồn).

**Nghiệm thu cuối:** bật máy chủ, đi hết 4 tab bằng công cụ xem trước, chụp màn hình từng tab,
console 0 lỗi, và `git status Server/data/` sạch (không lỡ ghi đè dữ liệu thật).

---

## Tự soát kế hoạch

**Phủ spec:** 6.3 (tab đội hình) → Task 4; 6.4 (tướng & chiến pháp) → Task 5; 6.5 (màn chơi &
địa hình) → Task 6; 6.6 (FX) → Task 7; 6.2 (lõi dùng chung) → Task 1-3 (bộ sinh form thay cho
`ConfigField`, máy chủ thay cho `ConfigDoc`); 6.7 (soát lỗi) → Task 2 + 8.

**Khác spec có chủ ý:** spec viết `EditorWindow` trong Unity; nay là web cục bộ. Lý do: giữ
**một nguồn sự thật** cho bảng mô tả (trang tĩnh sẽ buộc chép 106 trường sang JavaScript),
lưu thẳng được vào file thật, dùng lại nguyên bộ soát lỗi đã test, và **kiểm chứng được bằng
trình duyệt** — thứ giao diện IMGUI gần như không cho làm. Chủ dự án đã đồng ý ("nếu mà editor
khó quá thì làm html cũng được").

**Nhất quán kiểu:** mọi điểm cuối trả `application/json; charset=utf-8` trừ `/api/data` trả
`text/plain`. `WriteFile` trả `bool` + `out string error`. Trang web không bao giờ tự khai
nhãn/giá trị hợp lệ — luôn từ `/api/schema`.
