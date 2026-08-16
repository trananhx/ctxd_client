# Thư Viện Đội Hình (Sim + Server + Client Render) — Kế hoạch triển khai

> **Cho người/agent thực thi:** BẮT BUỘC dùng sub-skill `superpowers:subagent-driven-development`
> (khuyến nghị) hoặc `superpowers:executing-plans` để làm từng task một. Các bước dùng cú
> pháp checkbox (`- [ ]`) để theo dõi.

**Mục tiêu:** Bỏ enum `RowShape` khỏi đường dữ liệu đội hình — thay bằng thư viện
`Server/data/formations.json` gồm các ô có toạ độ tự do, để thêm dáng đội hình mới chỉ
cần sửa JSON, không sửa code.

**Kiến trúc:** Ô đội hình (`FormationCell`) mang `X`/`Y` là **độ lệch so với vạch hàng**
(giữ được hành vi hàng sau dồn lên) và `EX`/`EY` là chỗ đứng khi giáp lá cà. Server
dựng `List<Row>` từ ô, gắn offset lên `Group`; wire chở thêm 5 trường mặc-định-rỗng;
client đọc offset thì bỏ qua nhánh enum cũ. Hàng logic (`Row`) tách rời chỗ đứng nên
**sim không đổi hành vi** — 121 test hiện có là lưới an toàn.

**Tech Stack:** C# (net8.0 cho sim/server, Unity 6000.2.8f1 cho client), xUnit,
Newtonsoft.Json.

**Spec:** `docs/superpowers/specs/2026-08-16-config-workbench-design.md`

## Ràng buộc toàn cục

- **Mốc chuẩn:** `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj` phải **luôn**
  xanh. Mốc chuẩn trên `main` @67c7897: **121 test**. Không được để đỏ qua đêm.
- **Nghiệm thu test đọc theo ĐỘ TĂNG, không theo con số tuyệt đối.** Mỗi task ghi rõ
  "tăng đúng +N". Con số tuyệt đối trong ngoặc chỉ để tham khảo và đã sai 2 lần vì nhánh
  nền dịch chuyển — nếu tổng lệch nhưng ĐỘ TĂNG đúng và 0 FAIL thì task vẫn đạt; hãy báo
  lại con số thật thay vì cố sửa cho khớp.
- **Wire là append-only.** Không đổi thứ tự/giá trị enum đã có. Không đổi
  `JsonSerializerSettings` toàn cục của `Wire` (`NullValueHandling.Ignore`,
  `Formatting.None`) — chỉ dùng `[JsonProperty(DefaultValueHandling = …)]` **theo từng
  trường**. (Bài học từ `FxPhase`.)
- **Không phá tương thích ngược.** Tướng không khai `FormationId` phải cho ra kết quả
  **giống hệt** hiện tại, kể cả byte JSON trên wire.
- **Không dùng static mutable state** cho thư viện đội hình — xUnit chạy song song theo
  class, static sẽ gây race. Truyền `FormationLibrary` qua tham số.
- Mã nguồn sim dùng chung 3 nơi (`Assets/Ctxd/Battle/Sim/**`): Unity, `Server`,
  `Tests`. **Không được `using UnityEngine`** trong thư mục đó.
- Bình luận trong code viết **tiếng Việt**, theo đúng văn phong file xung quanh.
- Commit sau mỗi task.

---

## Cấu trúc file

| File | Trách nhiệm | Loại |
|---|---|---|
| `Assets/Ctxd/Battle/Sim/FormationLibrary.cs` | Mô hình ô/đội hình/thư viện — thuần dữ liệu, không JSON, không Unity | Tạo mới |
| `Assets/Ctxd/Battle/Sim/Formation.cs` | Thêm offset lên `Group`; thêm `FormationBuilder.FromCells` | Sửa |
| `Assets/Ctxd/Battle/Sim/Net/Snapshots.cs` | `GroupSnapshot` chở offset | Sửa |
| `Server/FormationLoader.cs` | DTO JSON + đọc `formations.json` + 4 preset dựng sẵn | Tạo mới |
| `Server/ScenarioLoader.cs` | `GeneralDto.FormationId`, nối vào `ToCombatant`/`ToSetup` | Sửa |
| `Server/data/formations.json` | Thư viện đội hình (dữ liệu) | Tạo mới |
| `Server/Program.cs`, `Server/ClientConnection.cs` | Nạp thư viện rồi truyền vào `ToSetup` | Sửa |
| `Tests/CtxdSim.Tests/CtxdSim.Tests.csproj` | Biên dịch thêm `Server/FormationLoader.cs` | Sửa |
| `Tests/CtxdSim.Tests/FormationLibraryTests.cs` | Test mô hình + dựng hàng + chia binh | Tạo mới |
| `Tests/CtxdSim.Tests/FormationWireTests.cs` | Test wire + chống hồi quy byte | Tạo mới |
| `Tests/CtxdSim.Tests/FormationPresetTests.cs` | Test 4 preset khớp công thức enum cũ | Tạo mới |
| `Assets/Ctxd/Battle/BattleSideField.cs` | Render theo offset | Sửa |

Tách `FormationLibrary.cs` khỏi `Formation.cs` vì hai trách nhiệm khác nhau: một bên là
*mô tả đội hình do người dùng soạn*, một bên là *cấu trúc chiến đấu lúc chạy*.
`Formation.cs` hiện 153 dòng, nhồi thêm cả mô hình thư viện sẽ thành file làm quá nhiều
việc.

---

### Task 1: Mô hình ô đội hình trong Sim

**Files:**
- Create: `Assets/Ctxd/Battle/Sim/FormationLibrary.cs`
- Modify: `Assets/Ctxd/Battle/Sim/Formation.cs` (class `Group`, class `Row`)
- Test: `Tests/CtxdSim.Tests/FormationLibraryTests.cs`

**Interfaces:**
- Produces: `Ctxd.Battle.Sim.FormationCell` (fields `X, Y, Ex, Ey, Row, Neo, Troop,
  VisualId, Scale, SpriteCols, SpriteRows, Weight`), `Ctxd.Battle.Sim.FormationSpec`
  (fields `Id, Name, Desc, NormalAtkMult, NormalDefMult, TacticAtkMult, TacticDefMult,
  FavouredTroops, Cells`), `Ctxd.Battle.Sim.FormationLibrary` (methods
  `void Add(FormationSpec)`, `FormationSpec Get(string id)`, property `int Count`).
  `Group` thêm `float Ox, Oy; bool Neo; float? Ex, Ey;`. `Row` thêm `bool Free;`

- [ ] **Bước 1: Viết test thất bại**

Tạo `Tests/CtxdSim.Tests/FormationLibraryTests.cs`:

```csharp
using Xunit;
using Ctxd.Battle.Sim;

namespace Ctxd.Tests
{
    /// <summary>Thư viện đội hình data-driven — thay enum RowShape bằng ô có toạ độ.</summary>
    public class FormationLibraryTests
    {
        [Fact]
        public void Library_Tra_Duoc_Theo_Id_Khong_Phan_Biet_Hoa_Thuong()
        {
            var lib = new FormationLibrary();
            lib.Add(new FormationSpec { Id = "muiten", Name = "Mũi Tên" });

            Assert.Equal(1, lib.Count);
            Assert.Equal("Mũi Tên", lib.Get("muiten").Name);
            Assert.Equal("Mũi Tên", lib.Get("MuiTen").Name);
            Assert.Null(lib.Get("khongco"));
            Assert.Null(lib.Get(null));
        }

        [Fact]
        public void Library_Bo_Qua_Spec_Rong_Va_Thieu_Id()
        {
            var lib = new FormationLibrary();
            lib.Add(null);
            lib.Add(new FormationSpec { Id = "" });
            Assert.Equal(0, lib.Count);
        }

        [Fact]
        public void Cell_Mac_Dinh_Deu_La_Khong_Khai()
        {
            var c = new FormationCell();
            Assert.Equal(0f, c.X);
            Assert.Equal(0f, c.Y);
            Assert.Null(c.Ex);
            Assert.Null(c.Ey);
            Assert.False(c.Neo);
            Assert.Null(c.Troop);        // null = lấy binh chủng của tướng
            Assert.Equal(0f, c.Weight);  // 0 = chia đều
        }

        [Fact]
        public void Group_Mac_Dinh_Khong_Co_Offset()
        {
            var g = new Group();
            Assert.Equal(0f, g.Ox);
            Assert.Equal(0f, g.Oy);
            Assert.False(g.Neo);
            Assert.Null(g.Ex);
            Assert.Null(g.Ey);
            Assert.False(new Row().Free);   // hàng dựng kiểu cũ KHÔNG phải data-driven
        }

        [Fact]
        public void FormationSpec_He_So_Thuong_Mac_Dinh_La_1()
        {
            var s = new FormationSpec();
            Assert.Equal(1f, s.NormalAtkMult);
            Assert.Equal(1f, s.NormalDefMult);
            Assert.Equal(1f, s.TacticAtkMult);
            Assert.Equal(1f, s.TacticDefMult);
            Assert.Empty(s.Cells);
        }
    }
}
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~FormationLibraryTests`
Kỳ vọng: LỖI BIÊN DỊCH — `FormationLibrary`, `FormationSpec`, `FormationCell` chưa tồn tại.

- [ ] **Bước 3: Viết mô hình**

Tạo `Assets/Ctxd/Battle/Sim/FormationLibrary.cs`:

```csharp
using System;
using System.Collections.Generic;

namespace Ctxd.Battle.Sim
{
    /// <summary>
    /// Một Ô trong đội hình — vừa là MỘT TÚI MÁU (dựng ra <see cref="Group"/>), vừa là chỗ đứng của nó.
    /// <para><see cref="X"/>/<see cref="Y"/> là ĐỘ LỆCH so với vạch hàng, KHÔNG phải toạ độ tuyệt đối:
    /// nhờ vậy hàng sau vẫn DỒN LÊN khi hàng trước chết (client tính vạch hàng theo slot hàng còn sống).
    /// <see cref="Ex"/>/<see cref="Ey"/> là chỗ đứng khi GIÁP LÁ CÀ; null = đứng yên khi giao tranh.</para>
    /// </summary>
    public sealed class FormationCell
    {
        /// <summary>Lệch NGANG. Đơn vị = 1 khoảng cách nhóm (groupSpacing của sân).</summary>
        public float X;
        /// <summary>Lệch NÔNG/SÂU so với vạch hàng. Âm = nhô về phía địch.</summary>
        public float Y;
        /// <summary>Chỗ đứng khi hàng này đang giao tranh. null = giữ nguyên X/Y.</summary>
        public float? Ex, Ey;

        /// <summary>Hàng LOGIC — chỉ dùng cho luật đánh (hàng 0 chịu đòn trước). KHÔNG quy định chỗ đứng.</summary>
        public int Row;

        /// <summary>true → X/Y là toạ độ TUYỆT ĐỐI, ô không chiếm slot chiều sâu và luôn ở thế giao tranh.
        /// Đây là cách tái hiện hàng CÁNH trái/phải mà không cần enum.</summary>
        public bool Neo;

        /// <summary>null = dùng binh chủng của tướng.</summary>
        public TroopType? Troop;
        /// <summary>null = art theo binh chủng (UnitVisualDefinition.unitId, vd "43").</summary>
        public string VisualId;
        /// <summary>0 = 1× (nhân lên unitScale của sân).</summary>
        public float Scale;
        /// <summary>0 = mặc định 3×2 = 6 sprite.</summary>
        public int SpriteCols, SpriteRows;
        /// <summary>Tỉ trọng chia binh lực. 0 = 1. Cả đội hình đều bỏ trống → chia ĐỀU (giống hành vi cũ).</summary>
        public float Weight;
    }

    /// <summary>
    /// Một đội hình trong thư viện. SỐ Ô LÀ CỐ ĐỊNH — mỗi ô là một túi máu, nên "thế chiến" chỉ
    /// đổi được CHỖ ĐỨNG (Ex/Ey), không đẻ thêm/gộp bớt ô giữa trận.
    /// </summary>
    public sealed class FormationSpec
    {
        public string Id, Name, Desc;

        /// <summary>Hệ số nhân chỉ số khi dùng đội hình này. 1 = không thưởng.</summary>
        public float NormalAtkMult = 1f, NormalDefMult = 1f, TacticAtkMult = 1f, TacticDefMult = 1f;

        /// <summary>Binh chủng hợp đội hình (gợi ý cho UI/tool; chưa ảnh hưởng số liệu).</summary>
        public List<TroopType> FavouredTroops;

        public readonly List<FormationCell> Cells = new List<FormationCell>();
    }

    /// <summary>Tra đội hình theo Id. Thư viện rỗng = mọi tướng đi đường cũ (Rows/Formation/RowShape).</summary>
    public sealed class FormationLibrary
    {
        private readonly Dictionary<string, FormationSpec> _byId =
            new Dictionary<string, FormationSpec>(StringComparer.OrdinalIgnoreCase);

        public int Count => _byId.Count;

        /// <summary>Thêm/ghi đè theo Id. Bỏ qua spec null hoặc thiếu Id (dữ liệu hỏng không được làm sập server).</summary>
        public void Add(FormationSpec spec)
        {
            if (spec == null || string.IsNullOrEmpty(spec.Id)) return;
            _byId[spec.Id] = spec;
        }

        /// <summary>null nếu không có — nơi gọi phải rơi về đường cũ, KHÔNG ném lỗi.</summary>
        public FormationSpec Get(string id)
            => (!string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out var s)) ? s : null;
    }
}
```

Sửa `Assets/Ctxd/Battle/Sim/Formation.cs` — thêm vào cuối class `Group`, ngay sau dòng
`public string VisualId;`:

```csharp
        // ── Đội hình data-driven: chỗ đứng do DỮ LIỆU quyết, thay cho enum RowShape. ──
        // Ox/Oy là ĐỘ LỆCH so với vạch hàng (không tuyệt đối) → hàng sau vẫn dồn lên khi hàng trước chết.
        // Ex/Ey là chỗ đứng khi hàng ĐANG giao tranh; null = đứng yên. Neo = toạ độ tuyệt đối, không chiếm slot.
        public float Ox, Oy;
        public bool Neo;
        public float? Ex, Ey;
```

Và thêm vào class `Row` (ngay dưới `public RowShape Shape = RowShape.HangNgang;`):

```csharp
        /// <summary>true = hàng này dựng từ THƯ VIỆN (ô có toạ độ) → client đặt quân theo Ox/Oy,
        /// bỏ qua hoàn toàn <see cref="Shape"/>. Cờ tường minh, KHÔNG suy ra bằng cách dò offset khác 0:
        /// một ô đặt đúng gốc {X:0,Y:0} là hợp lệ (tướng một hình đơn) và sẽ bị nhận nhầm.</summary>
        public bool Free;
```

- [ ] **Bước 4: Chạy test để chắc chắn nó XANH**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~FormationLibraryTests`
Kỳ vọng: 5 test PASS.

Rồi chạy toàn bộ: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL, tổng test **tăng đúng +5** (121 → 126).

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Battle/Sim/FormationLibrary.cs Assets/Ctxd/Battle/Sim/Formation.cs Tests/CtxdSim.Tests/FormationLibraryTests.cs
git commit -m "feat(sim): mô hình ô đội hình data-driven (FormationCell/Spec/Library) + offset trên Group"
```

---

### Task 2: Dựng hàng từ ô — `FormationBuilder.FromCells`

**Files:**
- Modify: `Assets/Ctxd/Battle/Sim/Formation.cs` (class `FormationBuilder`)
- Test: `Tests/CtxdSim.Tests/FormationLibraryTests.cs` (thêm test)

**Interfaces:**
- Consumes: `FormationSpec`, `FormationCell`, `Group.Ox/Oy/Neo/Ex/Ey` (Task 1)
- Produces: `FormationBuilder.FromCells(FormationSpec spec, int totalTroops,
  TroopType fallbackTroop, GroupStyle style = null) → List<Row>`

- [ ] **Bước 1: Viết test thất bại**

Thêm vào `Tests/CtxdSim.Tests/FormationLibraryTests.cs` (trong cùng class):

```csharp
        static FormationSpec ChuV()
        {
            var s = new FormationSpec { Id = "chuv", Name = "Chữ V" };
            s.Cells.Add(new FormationCell { X = -1f, Y = 0f,    Row = 0 });
            s.Cells.Add(new FormationCell { X =  0f, Y = -0.8f, Row = 0 });
            s.Cells.Add(new FormationCell { X =  1f, Y = 0f,    Row = 0 });
            s.Cells.Add(new FormationCell { X = -0.5f, Y = 1f,  Row = 1, Troop = TroopType.CungBinh });
            s.Cells.Add(new FormationCell { X =  0.5f, Y = 1f,  Row = 1, Troop = TroopType.CungBinh });
            return s;
        }

        [Fact]
        public void FromCells_Gom_O_Theo_Hang_Logic_Va_Giu_Thu_Tu()
        {
            var rows = FormationBuilder.FromCells(ChuV(), 10000, TroopType.ThuongBinh);

            Assert.Equal(2, rows.Count);
            Assert.True(rows[0].Free);        // hàng dựng từ thư viện → client dùng toạ độ
            Assert.True(rows[1].Free);
            Assert.Equal(3, rows[0].Groups.Count);
            Assert.Equal(2, rows[1].Groups.Count);
            // ô cùng hàng giữ đúng thứ tự khai báo
            Assert.Equal(-1f, rows[0].Groups[0].Ox);
            Assert.Equal(0f,  rows[0].Groups[1].Ox);
            Assert.Equal(1f,  rows[0].Groups[2].Ox);
            Assert.Equal(-0.8f, rows[0].Groups[1].Oy);
            // binh chủng: ô không khai → của tướng; ô khai → theo ô
            Assert.Equal(TroopType.ThuongBinh, rows[0].Groups[0].Troop);
            Assert.Equal(TroopType.CungBinh,   rows[1].Groups[0].Troop);
        }

        [Fact]
        public void FromCells_Hang_Logic_Sap_Xep_Tang_Dan_Du_Khai_Lon_Xon()
        {
            var s = new FormationSpec { Id = "lonxon" };
            s.Cells.Add(new FormationCell { X = 0f, Row = 2 });
            s.Cells.Add(new FormationCell { X = 1f, Row = 0 });
            s.Cells.Add(new FormationCell { X = 2f, Row = 1 });

            var rows = FormationBuilder.FromCells(s, 3000, TroopType.KyBinh);

            Assert.Equal(3, rows.Count);
            Assert.Equal(1f, rows[0].Groups[0].Ox);   // Row 0
            Assert.Equal(2f, rows[1].Groups[0].Ox);   // Row 1
            Assert.Equal(0f, rows[2].Groups[0].Ox);   // Row 2
        }

        [Fact]
        public void FromCells_Khong_Khai_Weight_Chia_Binh_GIONG_HET_FromLayout()
        {
            // Chống hồi quy: đường mới không được đổi cách chia binh so với đường cũ.
            const int total = 10000;
            var layout = new List<List<TroopType>>
            {
                new List<TroopType> { TroopType.ThuongBinh, TroopType.ThuongBinh, TroopType.ThuongBinh },
                new List<TroopType> { TroopType.ThuongBinh, TroopType.ThuongBinh },
            };
            var cu = FormationBuilder.FromLayout(layout, total);

            var spec = new FormationSpec { Id = "y-het" };
            spec.Cells.Add(new FormationCell { Row = 0 });
            spec.Cells.Add(new FormationCell { Row = 0 });
            spec.Cells.Add(new FormationCell { Row = 0 });
            spec.Cells.Add(new FormationCell { Row = 1 });
            spec.Cells.Add(new FormationCell { Row = 1 });
            var moi = FormationBuilder.FromCells(spec, total, TroopType.ThuongBinh);

            Assert.Equal(cu.Count, moi.Count);
            for (int r = 0; r < cu.Count; r++)
                for (int g = 0; g < cu[r].Groups.Count; g++)
                    Assert.Equal(cu[r].Groups[g].MaxSoldiers, moi[r].Groups[g].MaxSoldiers);
        }

        [Fact]
        public void FromCells_O_Neo_Va_The_Chien_Len_Group()
        {
            var s = new FormationSpec { Id = "neo" };
            s.Cells.Add(new FormationCell { X = -2.4f, Y = 0f, Row = 0, Neo = true });
            s.Cells.Add(new FormationCell { X = 0f, Y = 0f, Row = 0, Ex = 0f, Ey = -0.55f });

            var rows = FormationBuilder.FromCells(s, 2000, TroopType.KyBinh);

            Assert.True(rows[0].Groups[0].Neo);
            Assert.Null(rows[0].Groups[0].Ex);
            Assert.False(rows[0].Groups[1].Neo);
            Assert.Equal(-0.55f, rows[0].Groups[1].Ey);
        }

        [Fact]
        public void FromCells_O_De_Len_Style_Cua_Tuong()
        {
            var s = new FormationSpec { Id = "de" };
            s.Cells.Add(new FormationCell { Row = 0 });                                          // theo style
            s.Cells.Add(new FormationCell { Row = 0, Scale = 1.5f, VisualId = "43",
                                           SpriteCols = 1, SpriteRows = 1 });                    // ô đè
            var style = new GroupStyle { Scale = 1.1f, VisualId = "10", SpriteCols = 3, SpriteRows = 2 };

            var rows = FormationBuilder.FromCells(s, 2000, TroopType.KyBinh, style);

            Assert.Equal(1.1f, rows[0].Groups[0].Scale);
            Assert.Equal("10", rows[0].Groups[0].VisualId);
            Assert.Equal(1.5f, rows[0].Groups[1].Scale);
            Assert.Equal("43", rows[0].Groups[1].VisualId);
            Assert.Equal(1, rows[0].Groups[1].SpriteCols);
        }

        [Fact]
        public void FromCells_Spec_Rong_Tra_Ve_Rong_Khong_Nem_Loi()
        {
            Assert.Empty(FormationBuilder.FromCells(null, 1000, TroopType.KyBinh));
            Assert.Empty(FormationBuilder.FromCells(new FormationSpec { Id = "x" }, 1000, TroopType.KyBinh));
        }
```

Thêm `using System.Collections.Generic;` vào đầu file test nếu chưa có.

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~FormationLibraryTests`
Kỳ vọng: LỖI BIÊN DỊCH — `FormationBuilder.FromCells` chưa tồn tại.

- [ ] **Bước 3: Viết `FromCells`**

Thêm vào class `FormationBuilder` trong `Assets/Ctxd/Battle/Sim/Formation.cs`, đặt ngay
sau `FromLayout` (trước `NewGroup`):

```csharp
        /// <summary>
        /// Dựng đội hình từ THƯ VIỆN (danh sách ô có toạ độ) — đường data-driven thay cho enum RowShape.
        /// Ô được gom theo <see cref="FormationCell.Row"/> (hàng LOGIC, sắp tăng dần); ô cùng hàng giữ
        /// đúng thứ tự khai báo để kết quả TẤT ĐỊNH (test dựa vào tính tất định này).
        /// </summary>
        /// <param name="fallbackTroop">Binh chủng của tướng — dùng cho ô không khai Troop.</param>
        public static List<Row> FromCells(FormationSpec spec, int totalTroops, TroopType fallbackTroop, GroupStyle style = null)
        {
            var rows = new List<Row>();
            if (spec == null || spec.Cells == null || spec.Cells.Count == 0) return rows;

            var cells = new List<FormationCell>(spec.Cells.Count);
            foreach (var c in spec.Cells) if (c != null) cells.Add(c);
            if (cells.Count == 0) return rows;

            var share = SplitTroops(cells, Math.Max(1, totalTroops));

            var order = new List<int>();
            var byRow = new Dictionary<int, Row>();
            for (int i = 0; i < cells.Count; i++)
            {
                var c = cells[i];
                if (!byRow.TryGetValue(c.Row, out var row))
                {
                    row = new Row { Free = true };   // đánh dấu: client đặt quân theo toạ độ
                    byRow[c.Row] = row;
                    order.Add(c.Row);
                }
                row.Groups.Add(NewCellGroup(c, share[i], fallbackTroop, style));
            }
            order.Sort();
            foreach (var r in order) rows.Add(byRow[r]);
            return rows;
        }

        /// <summary>Chia binh cho từng ô. KHÔNG ô nào khai Weight → chia đều y hệt <see cref="FromLayout"/>
        /// (đây là chống hồi quy: đổi cách chia sẽ làm lệch mọi màn đang chạy).</summary>
        private static int[] SplitTroops(List<FormationCell> cells, int totalTroops)
        {
            int n = cells.Count;
            var outv = new int[n];

            bool anyWeight = false;
            double totalW = 0;
            for (int i = 0; i < n; i++)
            {
                float w = cells[i].Weight;
                if (w > 0f) anyWeight = true;
                totalW += w > 0f ? w : 1f;
            }

            if (!anyWeight)
            {
                int per = Math.Max(1, totalTroops / n);
                int remainder = Math.Max(0, totalTroops - per * n);
                for (int i = 0; i < n; i++)
                {
                    outv[i] = per + (remainder > 0 ? 1 : 0);
                    if (remainder > 0) remainder--;
                }
                return outv;
            }

            int assigned = 0;
            for (int i = 0; i < n; i++)
            {
                double w = cells[i].Weight > 0f ? cells[i].Weight : 1f;
                // LÀM TRÒN, không cắt cụt: 3000 × (2/3) ra 1999.9999999999998, cắt cụt sẽ thành 1999
                // và tỉ trọng 2:1 người dùng gõ vào lại hiện ra 2001:999.
                outv[i] = Math.Max(1, (int)Math.Round(totalTroops * (w / totalW)));
                assigned += outv[i];
            }
            // Dồn phần dư/thiếu vào ô ĐẦU để tổng luôn khớp TroopCapacity và kết quả tất định.
            outv[0] = Math.Max(1, outv[0] + (totalTroops - assigned));
            return outv;
        }

        /// <summary>Một ô → một nhóm. Style của TƯỚNG làm nền, khai báo trên Ô đè lên.</summary>
        private static Group NewCellGroup(FormationCell c, int soldiers, TroopType fallbackTroop, GroupStyle style)
        {
            var g = new Group
            {
                Troop = c.Troop ?? fallbackTroop,
                MaxSoldiers = soldiers, Soldiers = soldiers,
                Ox = c.X, Oy = c.Y, Ex = c.Ex, Ey = c.Ey, Neo = c.Neo,
            };
            if (style != null)
            {
                if (style.SpriteCols > 0) g.SpriteCols = style.SpriteCols;
                if (style.SpriteRows > 0) g.SpriteRows = style.SpriteRows;
                if (style.Scale > 0f) g.Scale = style.Scale;
                if (!string.IsNullOrEmpty(style.VisualId)) g.VisualId = style.VisualId;
            }
            if (c.SpriteCols > 0) g.SpriteCols = c.SpriteCols;
            if (c.SpriteRows > 0) g.SpriteRows = c.SpriteRows;
            if (c.Scale > 0f) g.Scale = c.Scale;
            if (!string.IsNullOrEmpty(c.VisualId)) g.VisualId = c.VisualId;
            return g;
        }
```

- [ ] **Bước 4: Chạy test để chắc chắn nó XANH**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL, tổng test **tăng đúng +6** (126 → 132).

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Battle/Sim/Formation.cs Tests/CtxdSim.Tests/FormationLibraryTests.cs
git commit -m "feat(sim): FormationBuilder.FromCells — dựng hàng từ ô, chia binh giữ tương thích FromLayout"
```

---

### Task 3: Chia binh theo tỉ trọng (`Weight`)

**Files:**
- Test: `Tests/CtxdSim.Tests/FormationLibraryTests.cs` (thêm test)

Phần cài đặt đã nằm trong `SplitTroops` ở Task 2; task này **chỉ chốt hành vi bằng
test**. Tách riêng vì đây là hợp đồng dễ vỡ nhất khi ai đó tối ưu lại vòng chia.

- [ ] **Bước 1: Viết test**

```csharp
        [Fact]
        public void FromCells_Weight_Chia_Binh_Theo_Ti_Trong_Va_Tong_Luon_Khop()
        {
            var s = new FormationSpec { Id = "lech" };
            s.Cells.Add(new FormationCell { Row = 0, Weight = 3f });
            s.Cells.Add(new FormationCell { Row = 0, Weight = 1f });

            var rows = FormationBuilder.FromCells(s, 8000, TroopType.KyBinh);

            int a = rows[0].Groups[0].MaxSoldiers, b = rows[0].Groups[1].MaxSoldiers;
            Assert.Equal(8000, a + b);                 // tổng KHÔNG được rơi rụng
            Assert.Equal(6000, a);
            Assert.Equal(2000, b);
        }

        [Fact]
        public void FromCells_Weight_Khai_Mot_Phan_Thi_O_Con_Lai_Tinh_La_1()
        {
            var s = new FormationSpec { Id = "monot" };
            s.Cells.Add(new FormationCell { Row = 0, Weight = 2f });
            s.Cells.Add(new FormationCell { Row = 0 });              // = 1

            var rows = FormationBuilder.FromCells(s, 3000, TroopType.KyBinh);

            Assert.Equal(3000, rows[0].Groups[0].MaxSoldiers + rows[0].Groups[1].MaxSoldiers);
            Assert.Equal(2000, rows[0].Groups[0].MaxSoldiers);
            Assert.Equal(1000, rows[0].Groups[1].MaxSoldiers);
        }

        [Fact]
        public void FromCells_Moi_O_Luon_Co_It_Nhat_1_Quan()
        {
            var s = new FormationSpec { Id = "tihon" };
            for (int i = 0; i < 10; i++) s.Cells.Add(new FormationCell { Row = 0 });

            var rows = FormationBuilder.FromCells(s, 3, TroopType.KyBinh);

            foreach (var g in rows[0].Groups) Assert.True(g.MaxSoldiers >= 1);
        }
```

- [ ] **Bước 2: Chạy test**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~FormationLibraryTests`
Kỳ vọng: 0 FAIL, tổng test **tăng đúng +3** (132 → 135). **Nếu ĐỎ** thì sửa `SplitTroops`,
không sửa test — con số trong test là hợp đồng.

- [ ] **Bước 3: Commit**

```bash
git add Tests/CtxdSim.Tests/FormationLibraryTests.cs
git commit -m "test(sim): chốt hợp đồng chia binh theo tỉ trọng Weight"
```

---

### Task 4: Wire — chở offset qua `GroupSnapshot`

**Files:**
- Modify: `Assets/Ctxd/Battle/Sim/Net/Snapshots.cs`
- Test: `Tests/CtxdSim.Tests/FormationWireTests.cs`

**Interfaces:**
- Consumes: `Group.Ox/Oy/Neo/Ex/Ey` (Task 1)
- Produces: `GroupSnapshot.Ox, Oy, Neo, Ex, Ey`; `RowSnapshot.Free`

- [ ] **Bước 1: Viết test thất bại**

Tạo `Tests/CtxdSim.Tests/FormationWireTests.cs`:

```csharp
using Xunit;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;

namespace Ctxd.Tests
{
    /// <summary>Offset đội hình đi được ra wire, và KHÔNG làm phình JSON của đội hình cũ.</summary>
    public class FormationWireTests
    {
        [Fact]
        public void Offset_Song_Sot_Qua_Round_Trip()
        {
            var spec = new FormationSpec { Id = "w" };
            spec.Cells.Add(new FormationCell { X = -1.25f, Y = 0.5f, Row = 0, Ex = -0.75f, Ey = -0.6f });
            spec.Cells.Add(new FormationCell { X = 2.4f, Y = 0f, Row = 0, Neo = true });

            var rows = FormationBuilder.FromCells(spec, 4000, TroopType.KyBinh);
            var snap = new RowSnapshot { Free = rows[0].Free };
            foreach (var g in rows[0].Groups)
                snap.Groups.Add(new GroupSnapshot
                {
                    Troop = g.Troop, MaxSoldiers = g.MaxSoldiers, Soldiers = g.Soldiers,
                    SpriteCols = g.SpriteCols, SpriteRows = g.SpriteRows, Scale = g.Scale, VisualId = g.VisualId,
                    Ox = g.Ox, Oy = g.Oy, Neo = g.Neo, Ex = g.Ex, Ey = g.Ey,
                });

            var back = Wire.Deserialize<RowSnapshot>(Wire.Serialize(snap));

            Assert.True(back.Free);            // cờ data-driven phải sống sót qua wire
            Assert.Equal(-1.25f, back.Groups[0].Ox);
            Assert.Equal(0.5f,   back.Groups[0].Oy);
            Assert.Equal(-0.75f, back.Groups[0].Ex);
            Assert.Equal(-0.6f,  back.Groups[0].Ey);
            Assert.False(back.Groups[0].Neo);
            Assert.True(back.Groups[1].Neo);
            Assert.Null(back.Groups[1].Ex);
        }

        [Fact]
        public void Doi_Hinh_Cu_Khong_Sinh_Them_Mot_Ky_Tu_Nao_Tren_Wire()
        {
            // Chống hồi quy quan trọng nhất: thêm trường KHÔNG được làm phình gói tin cũ.
            var snap = new GroupSnapshot
            {
                Troop = TroopType.ThuongBinh, MaxSoldiers = 100, Soldiers = 100,
                SpriteCols = 3, SpriteRows = 2, Scale = 1f,
            };
            string json = Wire.Serialize(snap);

            Assert.DoesNotContain("\"Ox\"", json);
            Assert.DoesNotContain("\"Oy\"", json);
            Assert.DoesNotContain("\"Neo\"", json);
            Assert.DoesNotContain("\"Ex\"", json);
            Assert.DoesNotContain("\"Ey\"", json);

            // hàng dựng kiểu cũ cũng không được sinh thêm khoá nào
            Assert.DoesNotContain("\"Free\"", Wire.Serialize(new RowSnapshot()));
        }
    }
}
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~FormationWireTests`
Kỳ vọng: LỖI BIÊN DỊCH — `GroupSnapshot.Ox` chưa tồn tại.

- [ ] **Bước 3: Thêm trường vào wire**

Sửa `Assets/Ctxd/Battle/Sim/Net/Snapshots.cs`, thêm vào cuối class `GroupSnapshot`:

```csharp
        // ── Đội hình data-driven: chỗ đứng do dữ liệu quyết (thay enum RowShape). ──
        // DefaultValueHandling theo TỪNG TRƯỜNG — TUYỆT ĐỐI không đổi settings toàn cục của Wire
        // (bài học FxPhase). Ex/Ey là float? nên đã được NullValueHandling.Ignore sẵn có bỏ qua.
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public float Ox;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public float Oy;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public bool Neo;
        public float? Ex, Ey;
```

Và thêm vào class `RowSnapshot` (cùng file, ngay dưới `public RowShape Shape;`):

```csharp
        /// <summary>true = hàng dựng từ thư viện đội hình → client đặt quân theo Ox/Oy, bỏ qua Shape.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public bool Free;
```

Sửa hàm dựng `GroupSnapshot` từ `Group` (tìm chỗ `RowsFrom` / nơi map `Group` →
`GroupSnapshot` trong cùng file) để chép 5 trường mới:

```csharp
                Ox = g.Ox, Oy = g.Oy, Neo = g.Neo, Ex = g.Ex, Ey = g.Ey,
```

và ở chỗ map `Row` → `RowSnapshot` (cùng hàm `RowsFrom`) chép thêm:

```csharp
                Free = row.Free,
```

- [ ] **Bước 4: Chạy test để chắc chắn nó XANH**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL, tổng test **tăng đúng +2** (135 → 137). **Đặc biệt kiểm** các test wire cũ
(`FormationShapeTests`, `PersistentFxTests`) vẫn xanh.

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Battle/Sim/Net/Snapshots.cs Tests/CtxdSim.Tests/FormationWireTests.cs
git commit -m "feat(wire): GroupSnapshot chở Ox/Oy/Neo/Ex/Ey — omit khi mặc định, gói tin cũ giữ nguyên byte"
```

---

### Task 5: Server — đọc `formations.json` và nối vào tướng

**Files:**
- Create: `Server/FormationLoader.cs`
- Create: `Server/data/formations.json`
- Modify: `Server/ScenarioLoader.cs` (`GeneralDto.FormationId`, `ToCombatant`, `ToSetup`)
- Modify: `Server/Program.cs:70`, `Server/ClientConnection.cs:58`
- Modify: `Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
- Test: `Tests/CtxdSim.Tests/FormationLibraryTests.cs` (thêm test)

**Interfaces:**
- Consumes: `FormationLibrary`, `FormationSpec`, `FormationBuilder.FromCells` (Task 1-2)
- Produces: `Ctxd.Server.FormationLoader.Load(string dir, List<string> warnings = null)
  → FormationLibrary`; `ScenarioLoader.LoadFormations() → FormationLibrary`;
  `GeneralDto.FormationId` (string); `GeneralDto.ToCombatant(Faction, string,
  FormationLibrary lib = null)`; `ScenarioDto.ToSetup(FormationLibrary lib = null)`

- [ ] **Bước 1: Viết test thất bại**

Thêm vào `Tests/CtxdSim.Tests/FormationLibraryTests.cs`:

```csharp
        [Fact]
        public void GeneralDto_FormationId_Dung_Thu_Vien_Thay_Cho_Duong_Cu()
        {
            var lib = new FormationLibrary();
            lib.Add(ChuV());

            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "gv", Troop = "ThuongBinh", TroopCapacity = 10000, Rows = 4, FormationId = "chuv",
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Equal("chuv", c.FormationId);
            Assert.Equal(2, c.Formation.Count);             // đội hình quyết số hàng, KHÔNG phải Rows=4
            Assert.Equal(2, c.Rows);
            Assert.Equal(-0.8f, c.Formation[0].Groups[1].Oy);
            Assert.Equal(10000, c.MaxTroops);
        }

        [Fact]
        public void FormationId_Tro_Sai_Thi_Roi_Ve_Duong_Cu_Khong_Nem_Loi()
        {
            var lib = new FormationLibrary();
            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "sai", Troop = "KyBinh", TroopCapacity = 9000, Rows = 3, FormationId = "khongton_tai",
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Equal(3, c.Rows);            // giữ nguyên Rows khai tay
            Assert.Empty(c.Formation);          // BattleRunner.BuildSide sẽ dựng uniform như cũ
        }

        [Fact]
        public void Khong_Khai_FormationId_Thi_Hanh_Vi_Y_Het_Truoc_Day()
        {
            var dto = new Ctxd.Server.GeneralDto { Id = "cu", Troop = "KyBinh", TroopCapacity = 9000, Rows = 2 };
            var c = dto.ToCombatant(Faction.Offense, "off0");

            Assert.Null(c.FormationId);
            Assert.Null(c.Style);
            Assert.Empty(c.Formation);
            Assert.Equal(2, c.Rows);
        }
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~FormationLibraryTests`
Kỳ vọng: LỖI BIÊN DỊCH — `GeneralDto.FormationId` chưa tồn tại; `ToCombatant` chưa nhận
3 tham số.

- [ ] **Bước 3: Viết loader + nối dây**

Tạo `Server/FormationLoader.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;

namespace Ctxd.Server
{
    /// <summary>Một ô trong formations.json. Tên trường = tên khoá JSON (PascalCase), theo đúng lối các DTO khác.</summary>
    public sealed class FormationCellDto
    {
        public float X, Y;
        public float? EX, EY;
        public int Row;
        public bool Neo;
        public string Troop;
        public string VisualId;
        public float Scale;
        public int SpriteCols, SpriteRows;
        public float Weight;

        public FormationCell ToCell(string formationId, List<string> warnings)
        {
            TroopType? troop = null;
            if (!string.IsNullOrEmpty(Troop))
            {
                if (Enum.TryParse<TroopType>(Troop, true, out var t)) troop = t;
                else warnings?.Add($"đội hình '{formationId}': binh chủng '{Troop}' không hợp lệ — dùng binh chủng của tướng.");
            }
            return new FormationCell
            {
                X = X, Y = Y, Ex = EX, Ey = EY, Row = Row, Neo = Neo,
                Troop = troop, VisualId = VisualId, Scale = Scale,
                SpriteCols = SpriteCols, SpriteRows = SpriteRows, Weight = Weight,
            };
        }
    }

    public sealed class FormationDto
    {
        public string Id, Name, Desc;
        public double NormalAtkMult = 1, NormalDefMult = 1, TacticAtkMult = 1, TacticDefMult = 1;
        public List<string> FavouredTroops;
        public List<FormationCellDto> Cells = new List<FormationCellDto>();

        public FormationSpec ToSpec(List<string> warnings)
        {
            var spec = new FormationSpec
            {
                Id = Id, Name = string.IsNullOrEmpty(Name) ? Id : Name, Desc = Desc,
                NormalAtkMult = (float)NormalAtkMult, NormalDefMult = (float)NormalDefMult,
                TacticAtkMult = (float)TacticAtkMult, TacticDefMult = (float)TacticDefMult,
            };
            if (FavouredTroops != null)
            {
                spec.FavouredTroops = new List<TroopType>();
                foreach (var s in FavouredTroops)
                    if (Enum.TryParse<TroopType>(s, true, out var t)) spec.FavouredTroops.Add(t);
                    else warnings?.Add($"đội hình '{Id}': FavouredTroops có '{s}' không hợp lệ — bỏ qua.");
            }
            if (Cells != null)
                foreach (var c in Cells) if (c != null) spec.Cells.Add(c.ToCell(Id, warnings));
            return spec;
        }
    }

    public sealed class FormationLibraryDto
    {
        public List<FormationDto> Formations = new List<FormationDto>();
    }

    /// <summary>Đọc thư viện đội hình từ data/formations.json. KHÔNG cache — sửa file xong,
    /// trận SAU là ăn ngay, không phải khởi động lại server.</summary>
    public static class FormationLoader
    {
        public const string FileName = "formations.json";

        /// <summary>Thiếu file → thư viện rỗng (mọi tướng đi đường cũ). Không bao giờ ném lỗi.</summary>
        public static FormationLibrary Load(string dir, List<string> warnings = null)
        {
            var lib = new FormationLibrary();
            if (string.IsNullOrEmpty(dir)) return lib;
            string path = Path.Combine(dir, FileName);
            if (!File.Exists(path)) return lib;

            FormationLibraryDto dto;
            try { dto = Wire.Deserialize<FormationLibraryDto>(File.ReadAllText(path)); }
            catch (Exception e)
            {
                Console.WriteLine($"[server] '{path}' hỏng — bỏ qua thư viện đội hình: {e.Message}");
                return lib;
            }
            if (dto?.Formations == null) return lib;
            foreach (var f in dto.Formations) if (f != null) lib.Add(f.ToSpec(warnings));
            Console.WriteLine($"[server] nạp {lib.Count} đội hình từ '{path}'.");
            return lib;
        }
    }
}
```

Sửa `Server/ScenarioLoader.cs`:

1. Trong `GeneralDto`, thêm ngay dưới `public List<List<string>> Formation;`:

```csharp
        /// <summary>Trỏ tới một Id trong data/formations.json. Khai trường này thì Formation/Rows/RowShape
        /// bị bỏ qua — thư viện quyết cả số hàng lẫn chỗ đứng.</summary>
        public string FormationId;
```

2. Đổi chữ ký `ToCombatant` và chèn nhánh thư viện. Thay dòng
   `public Combatant ToCombatant(Faction faction, string runtimeId)` thành:

```csharp
        public Combatant ToCombatant(Faction faction, string runtimeId, FormationLibrary lib = null)
```

   Trong thân hàm, ngay sau khối `var c = new Combatant { … };` (trước
   `if (Formation != null && Formation.Count > 0)`), chèn:

```csharp
            // ── Đường DATA-DRIVEN: đội hình lấy từ thư viện. Thắng mọi khai báo cũ. ──
            var spec = lib?.Get(FormationId);
            if (spec != null)
            {
                c.FormationId = spec.Id;
                c.Formation.AddRange(FormationBuilder.FromCells(spec, cap, troop, c.Style));
                c.SyncTroops();
                if (c.Formation.Count > 0) c.Rows = c.Formation.Count;
                ApplyFormationBonus(c, spec);
                return FinishCombatant(c);
            }
            if (!string.IsNullOrEmpty(FormationId))
                Console.WriteLine($"[server] cảnh báo: tướng '{Id}' trỏ FormationId '{FormationId}' không có trong thư viện — dùng đường cũ.");
```

   Trong đó `FinishCombatant` là phần đuôi sẵn có (TerrainBonus / CounterVsTroop /
   Skill2Variants / `return c`) tách thành hàm riêng để hai nhánh dùng chung. Tách bằng
   cách cắt nguyên khối từ `if (TerrainBonus != null …)` tới trước `return c;` sang:

```csharp
        /// <summary>Phần đuôi dùng chung cho cả đường thư viện lẫn đường cũ.</summary>
        private Combatant FinishCombatant(Combatant c)
        {
            if (TerrainBonus != null && TerrainBonus.Count > 0)
            {
                c.TerrainBonus = new Dictionary<int, double>();
                foreach (var kv in TerrainBonus)
                    if (Enum.TryParse<Terrain>(kv.Key, true, out var ter)) c.TerrainBonus[(int)ter] = kv.Value;
                    else Console.WriteLine($"[server] cảnh báo: TerrainBonus của '{Id}' có địa hình '{kv.Key}' không hợp lệ — bỏ qua.");
            }

            if (CounterVsTroop != null && CounterVsTroop.Count > 0)
            {
                c.CounterVsTroop = new Dictionary<int, double>();
                foreach (var kv in CounterVsTroop)
                    if (Enum.TryParse<TroopType>(kv.Key, true, out var tt)) c.CounterVsTroop[(int)tt] = kv.Value;
                    else Console.WriteLine($"[server] cảnh báo: CounterVsTroop của '{Id}' có binh chủng '{kv.Key}' không hợp lệ — bỏ qua.");
            }

            if (Skill2Variants != null && Skill2Variants.Count > 0)
            {
                c.Skill2Variants = new List<TacticSpec>();
                foreach (var sv in Skill2Variants) if (sv != null) c.Skill2Variants.Add(sv.ToSpec());
            }
            return c;
        }
```

   và ở cuối `ToCombatant` đổi `return c;` thành `return FinishCombatant(c);`.

   `ApplyFormationBonus` viết ở Task 6 — **tạm thời** khai một hàm rỗng để Task 5 biên
   dịch được:

```csharp
        /// <summary>Hệ số thưởng chỉ số của đội hình — cài ở Task 6.</summary>
        private static void ApplyFormationBonus(Combatant c, FormationSpec spec) { }
```

3. Đổi `ScenarioDto.ToSetup()` thành `ToSetup(FormationLibrary lib = null)` và truyền
   `lib` xuống **mọi** lời gọi `ToCombatant` bên trong (kể cả trong `AddWithDeputy` —
   thêm tham số `FormationLibrary lib` cho hàm đó).

4. Thêm vào `static class ScenarioLoader`:

```csharp
        /// <summary>Thư viện đội hình từ data/formations.json. Đọc mới mỗi lần gọi (không cache)
        /// nên sửa file xong là trận SAU ăn ngay.</summary>
        public static FormationLibrary LoadFormations() => FormationLoader.Load(ResolveDataDir());
```

Sửa hai nơi gọi `ToSetup()`:
- `Server/ClientConnection.cs:58` (đường chạy THẬT) →
  `_session = new BattleSession(dto.ToSetup(ScenarioLoader.LoadFormations()));`
- `Server/Program.cs:70` (nằm trong `SelfTest()`) →
  `var session = new BattleSession(dto.ToSetup(ScenarioLoader.LoadFormations()));`

Sửa `Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`, thêm sau dòng `ScenarioLoader.cs`:

```xml
    <Compile Include="..\..\Server\FormationLoader.cs" />
```

Tạo `Server/data/formations.json` (tối thiểu — 4 preset sinh ở Task 7):

```json
{
  "Formations": [
    {
      "Id": "muiten",
      "Name": "Mũi Tên Xung Phá",
      "Desc": "Nhọn đầu, xoè đuôi — phá trận chính diện",
      "Cells": [
        { "X":  0.0, "Y": -0.8, "Row": 0 },
        { "X": -1.0, "Y":  0.0, "Row": 0 },
        { "X":  1.0, "Y":  0.0, "Row": 0 },
        { "X": -2.0, "Y":  1.0, "Row": 1, "Troop": "CungBinh" },
        { "X":  2.0, "Y":  1.0, "Row": 1, "Troop": "CungBinh" }
      ]
    }
  ]
}
```

- [ ] **Bước 4: Chạy test để chắc chắn nó XANH**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL, tổng test **tăng đúng +3** (137 → 140).

Rồi chạy tự kiểm của server: `dotnet run --project Server/CtxdServer.csproj -- selftest`
Kỳ vọng: chạy xong không lỗi, có dòng `[server] nạp 1 đội hình từ …formations.json.`

- [ ] **Bước 5: Commit**

```bash
git add Server/FormationLoader.cs Server/data/formations.json Server/ScenarioLoader.cs Server/Program.cs Server/ClientConnection.cs Tests/CtxdSim.Tests/CtxdSim.Tests.csproj Tests/CtxdSim.Tests/FormationLibraryTests.cs
git commit -m "feat(server): nạp formations.json và nối FormationId vào tướng (rơi về đường cũ khi trỏ sai)"
```

---

### Task 6: Hệ số thưởng chỉ số của đội hình

**Files:**
- Modify: `Server/ScenarioLoader.cs` (`ApplyFormationBonus` + `AddWithDeputy`)
- Test: `Tests/CtxdSim.Tests/FormationLibraryTests.cs` (thêm test)
- Track: `Assets/Ctxd/Battle/Sim/FormationLibrary.cs.meta` (sót từ Task 1)

**Interfaces:**
- Consumes: `FormationSpec.NormalAtkMult/NormalDefMult/TacticAtkMult/TacticDefMult`,
  `Combatant.Stats` (`GeneralStats`: `NormalAtk, NormalDef, TacticAtk, TacticDef,
  Strategy, Resilience`)

> **Task này ĐÃ ĐƯỢC MỞ RỘNG** so với bản kế hoạch đầu, do bản soát Task 5 phát hiện 3 việc
> phải xử cùng chỗ. Xem "Task 6 — Phần mở rộng" ngay sau các bước của task gốc.

- [ ] **Bước 1: Viết test thất bại**

```csharp
        [Fact]
        public void Doi_Hinh_Nhan_He_So_Len_Chi_So_Tuong()
        {
            var spec = ChuV();
            spec.NormalAtkMult = 1.10f;
            spec.NormalDefMult = 0.95f;
            var lib = new FormationLibrary();
            lib.Add(spec);

            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "b", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "chuv",
                NormalAtk = 600, NormalDef = 400, TacticAtk = 500, TacticDef = 300,
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Equal(660, c.Stats.NormalAtk, 3);
            Assert.Equal(380, c.Stats.NormalDef, 3);
            Assert.Equal(500, c.Stats.TacticAtk, 3);   // không khai → giữ nguyên
            Assert.Equal(300, c.Stats.TacticDef, 3);
        }

        [Fact]
        public void He_So_1_Thi_Chi_So_Khong_Doi()
        {
            var lib = new FormationLibrary();
            lib.Add(ChuV());   // mọi Mult = 1
            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "n", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "chuv", NormalAtk = 600,
            };
            Assert.Equal(600, dto.ToCombatant(Faction.Offense, "off0", lib).Stats.NormalAtk, 3);
        }
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~Doi_Hinh_Nhan_He_So`
Kỳ vọng: FAIL — kỳ vọng 660 nhưng nhận 600 (hàm còn rỗng).

- [ ] **Bước 3: Cài `ApplyFormationBonus`**

Thay hàm rỗng ở Task 5 trong `Server/ScenarioLoader.cs`:

```csharp
        /// <summary>Hệ số thưởng chỉ số của đội hình (阵法). Nhân lên chỉ số GỐC, trước mọi hệ số khác.</summary>
        private static void ApplyFormationBonus(Combatant c, FormationSpec spec)
        {
            if (spec == null) return;
            var s = c.Stats;
            s.NormalAtk *= spec.NormalAtkMult;
            s.NormalDef *= spec.NormalDefMult;
            s.TacticAtk *= spec.TacticAtkMult;
            s.TacticDef *= spec.TacticDefMult;
            c.Stats = s;   // GeneralStats là struct — phải gán lại
        }
```

- [ ] **Bước 4: Chạy test để chắc chắn nó XANH**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng (SAU MỞ RỘNG): 0 FAIL, tổng test **tăng đúng +6** (140 → 146) — 2 test hệ số
của task gốc cộng 4 test ở phần mở rộng.

- [ ] **Bước 5: Commit**

```bash
git add Server/ScenarioLoader.cs Tests/CtxdSim.Tests/FormationLibraryTests.cs
git commit -m "feat(server): đội hình nhân hệ số thưởng lên chỉ số tướng"
```

---

### Task 6 - Phần mở rộng (từ bản soát Task 5)

#### 6E-1. Hệ số nhỏ hơn hoặc bằng 0 coi như KHÔNG KHAI (dùng 1.0) + cảnh báo

Mọi trường số trong lược đồ này đều theo quy ước "0 = dùng mặc định" (`Scale`, `UnitScale`,
`LowHpPct`, `GroupsPerRow`, `SpriteCols`...). Hệ số nhân phải theo đúng quy ước đó, nếu không
người soạn dữ liệu gõ `"NormalAtkMult": 0` với ý "không thưởng" sẽ **xoá sạch sát thương**
của tướng — lỗi thầm lặng và rất dễ mắc.

Trong `ApplyFormationBonus`:

```csharp
        /// <summary>Hệ số thưởng chỉ số của đội hình. Nhân lên chỉ số GỐC, trước mọi hệ số khác.
        /// Hệ số &lt;= 0 coi như KHÔNG KHAI (dùng 1.0) — theo đúng quy ước "0 = mặc định" của cả lược
        /// đồ; nếu không, gõ 0 với ý "không thưởng" sẽ xoá sạch chỉ số của tướng.</summary>
        private static void ApplyFormationBonus(Combatant c, FormationSpec spec)
        {
            if (spec == null) return;
            var s = c.Stats;
            s.NormalAtk *= Mult(spec.NormalAtkMult, spec.Id, "NormalAtkMult");
            s.NormalDef *= Mult(spec.NormalDefMult, spec.Id, "NormalDefMult");
            s.TacticAtk *= Mult(spec.TacticAtkMult, spec.Id, "TacticAtkMult");
            s.TacticDef *= Mult(spec.TacticDefMult, spec.Id, "TacticDefMult");
            c.Stats = s;   // GeneralStats là struct — phải gán lại
        }

        private static float Mult(float v, string formationId, string field)
        {
            if (v > 0f) return v;
            Console.WriteLine($"[server] cảnh báo: đội hình '{formationId}' có {field} = {v} (<= 0) — coi như không khai, dùng 1.0.");
            return 1f;
        }
```

#### 6E-2. FormationId THẮNG Deputy (đội hình thư viện không bị phó tướng phá)

`AddWithDeputy` (`Server/ScenarioLoader.cs:358-375`) khi tướng có phó tướng sẽ
`main.Formation.Clear()` rồi dựng lại **uniform** — xoá sạch hình học của thư viện, trong khi
`main.FormationId` vẫn còn. Kết quả: gói tin nói "đang dùng Mũi Tên Xung Phá" mà quân lại đứng
thành khối vuông, và tướng vẫn ăn hệ số thưởng của đội hình nó không còn đứng.

Dữ liệu hiện tại KHÔNG có tướng nào vừa khai `FormationId` vừa có `Deputy`
(kiểm 2026-08-16: chỉ `scenario.json` dùng `Deputy`, cho `zhaoyun`, không khai `FormationId`)
— nên sửa chỗ này **không đổi hành vi của bất kỳ màn nào đang chạy**.

Sửa `AddWithDeputy`, thay dòng `if (g.Deputy != null && main.Rows > 1)` bằng:

```csharp
            // Đội hình thư viện THẮNG phó tướng: tách phó tướng sẽ dựng lại uniform và xoá sạch
            // hình học của thư viện, trong khi FormationId vẫn còn -> gói tin nói dối. Thà bỏ phó
            // tướng và nói to, còn hơn âm thầm vẽ sai đội hình mà người config vừa xếp.
            if (g.Deputy != null && !string.IsNullOrEmpty(main.FormationId))
                Console.WriteLine($"[server] cảnh báo: tướng '{g.Id}' khai cả FormationId '{main.FormationId}' lẫn Deputy — BỎ QUA phó tướng để giữ đội hình.");

            if (g.Deputy != null && main.Rows > 1 && string.IsNullOrEmpty(main.FormationId))
```

#### 6E-3. Theo dõi file .meta sót từ Task 1

`Assets/Ctxd/Battle/Sim/FormationLibrary.cs.meta` chưa được git theo dõi (Unity sinh ra sau khi
Task 1 commit xong). Mọi `.meta` anh em trong thư mục đều đã được theo dõi; thiếu nó thì máy
khác sinh mã định danh khác. Chỉ cần `git add` kèm vào commit của task này.

#### 6E-4. Bốn test bổ sung

Thêm vào `FormationLibraryTests.cs` (ngoài 2 test hệ số của task gốc):

```csharp
        [Fact]
        public void Duong_Thu_Vien_VAN_Giu_Thien_Phu_Va_Khac_Che()
        {
            // Bất biến sống còn: nhánh thư viện phải chạy qua FinishCombatant. Nếu ai đó sửa
            // nhánh này mà quên gọi, tướng sẽ MẤT SẠCH thiên phú địa hình + khắc chế — im lặng.
            var lib = new FormationLibrary();
            lib.Add(ChuV());
            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "tp", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "chuv",
                TerrainBonus = new Dictionary<string, double> { { "City", 0.25 } },
                CounterVsTroop = new Dictionary<string, double> { { "CungBinh", 0.15 } },
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.NotNull(c.TerrainBonus);
            Assert.Equal(0.25, c.TerrainBonus[(int)Terrain.City], 3);
            Assert.NotNull(c.CounterVsTroop);
            Assert.Equal(0.15, c.CounterVsTroop[(int)TroopType.CungBinh], 3);
        }

        [Fact]
        public void He_So_Nho_Hon_Hoac_Bang_0_Coi_Nhu_Khong_Khai()
        {
            var spec = ChuV();
            spec.NormalAtkMult = 0f;      // người soạn gõ 0 với ý "không thưởng"
            spec.NormalDefMult = -2f;     // gõ nhầm dấu
            var lib = new FormationLibrary();
            lib.Add(spec);
            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "z", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "chuv",
                NormalAtk = 600, NormalDef = 400,
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Equal(600, c.Stats.NormalAtk, 3);   // KHÔNG bị xoá về 0
            Assert.Equal(400, c.Stats.NormalDef, 3);   // KHÔNG bị lật dấu
        }

        [Fact]
        public void FormationId_Thang_Deputy_Va_Giu_Nguyen_Doi_Hinh()
        {
            var lib = new FormationLibrary();
            lib.Add(ChuV());
            var sc = new Ctxd.Server.ScenarioDto();
            sc.Offense.Add(new Ctxd.Server.GeneralDto
            {
                Id = "cd", Troop = "KyBinh", TroopCapacity = 9000, Rows = 4, FormationId = "chuv",
                Deputy = new Ctxd.Server.GeneralDto { Id = "pho", Troop = "ThuongBinh", TroopCapacity = 4000 },
            });
            var setup = sc.ToSetup(lib);

            Assert.Single(setup.OffenseLineup);                        // phó tướng bị bỏ qua
            Assert.Equal(2, setup.OffenseLineup[0].Formation.Count);   // đội hình thư viện còn nguyên
            Assert.True(setup.OffenseLineup[0].Formation[0].Free);
        }

        [Fact]
        public void Khong_Khai_FormationId_Thi_Deputy_Van_Tach_Nhu_Cu()
        {
            // Chống hồi quy: dữ liệu hiện có (scenario.json — Triệu Vân + Quan Bình) không được đổi.
            var sc = new Ctxd.Server.ScenarioDto();
            sc.Offense.Add(new Ctxd.Server.GeneralDto
            {
                Id = "zv", Troop = "KyBinh", TroopCapacity = 12000, Rows = 4,
                Deputy = new Ctxd.Server.GeneralDto { Id = "qb", Troop = "ThuongBinh", TroopCapacity = 4000 },
            });
            var setup = sc.ToSetup();

            Assert.Equal(2, setup.OffenseLineup.Count);   // vẫn tách thành 2 đơn vị
            Assert.Equal(3, setup.OffenseLineup[0].Rows); // chủ tướng mất 1 hàng cho phó
            Assert.Equal(1, setup.OffenseLineup[1].Rows);
        }
```

File test cần `using System.Collections.Generic;` — kiểm và thêm nếu thiếu.

---

### Task 7: Bốn dáng cũ thành preset trong thư viện

**Files:**
- Modify: `Server/FormationLoader.cs` (thêm `FormationPresets`)
- Modify: `Server/data/formations.json`
- Test: `Tests/CtxdSim.Tests/FormationPresetTests.cs`

**Interfaces:**
- Produces: `Ctxd.Server.FormationPresets.Build(string id, int rows, int groupsPerRow,
  float bowDepth = 0.55f, float wingOffset = 2.4f) → FormationDto`, và
  `FormationPresets.All(int rows, int groupsPerRow) → List<FormationDto>` với các id
  `"hangngang"`, `"canhcung"`, `"canhtrai"`, `"canhphai"`.

Đây là **chống hồi quy quan trọng nhất**: chứng minh mô hình ô tái hiện đúng công thức
enum cũ trong `BattleSideField.cs:190-202`.

- [ ] **Bước 1: Viết test thất bại**

Tạo `Tests/CtxdSim.Tests/FormationPresetTests.cs`:

```csharp
using System;
using Xunit;
using Ctxd.Battle.Sim;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>4 dáng enum cũ tái hiện bằng ô có toạ độ — công thức phải khớp BattleSideField.cs:190-202.</summary>
    public class FormationPresetTests
    {
        const float Bow = 0.55f, Wing = 2.4f;

        static FormationSpec Spec(string id, int rows, int groups)
            => FormationPresets.Build(id, rows, groups, Bow, Wing).ToSpec(null);

        [Fact]
        public void HangNgang_Trai_Deu_Quanh_Truc_Giua()
        {
            var s = Spec("hangngang", 2, 3);
            Assert.Equal(6, s.Cells.Count);
            // hàng 0: X = gi - (n-1)/2 → -1, 0, 1
            Assert.Equal(-1f, s.Cells[0].X, 4);
            Assert.Equal( 0f, s.Cells[1].X, 4);
            Assert.Equal( 1f, s.Cells[2].X, 4);
            Assert.Equal(0f, s.Cells[0].Y, 4);
            Assert.Null(s.Cells[0].Ex);          // không đổi thế
            Assert.Equal(0, s.Cells[0].Row);
            Assert.Equal(1, s.Cells[3].Row);
        }

        [Fact]
        public void CanhCung_Chi_CONG_O_THE_CHIEN_Con_The_Cho_Van_Thang()
        {
            var s = Spec("canhcung", 1, 3);
            // thế chờ: thẳng hàng, y hệt HangNgang
            for (int i = 0; i < 3; i++) Assert.Equal(0f, s.Cells[i].Y, 4);
            // thế chiến: parabol, tâm nhô về phía địch (âm)
            // mid = 1; t = (gi-mid)/max(1,mid) → -1, 0, 1;  EY = -Bow*(1-t²)
            Assert.Equal(0f,    s.Cells[0].Ey.Value, 4);
            Assert.Equal(-Bow,  s.Cells[1].Ey.Value, 4);
            Assert.Equal(0f,    s.Cells[2].Ey.Value, 4);
            Assert.Equal(s.Cells[1].X, s.Cells[1].Ex.Value, 4);   // EX = X (không lệch ngang)
        }

        [Fact]
        public void CanhTrai_Va_CanhPhai_La_O_NEO_Hai_Ben_Hong()
        {
            var trai = Spec("canhtrai", 1, 3);
            var phai = Spec("canhphai", 1, 3);

            foreach (var c in trai.Cells) { Assert.True(c.Neo); Assert.Equal(-Wing, c.X, 4); }
            foreach (var c in phai.Cells) { Assert.True(c.Neo); Assert.Equal( Wing, c.X, 4); }
            // các nhóm xếp lùi dần: Y = gi * 0.8
            Assert.Equal(0f,   trai.Cells[0].Y, 4);
            Assert.Equal(0.8f, trai.Cells[1].Y, 4);
            Assert.Equal(1.6f, trai.Cells[2].Y, 4);
        }

        [Fact]
        public void All_Sinh_Du_Bon_Preset()
        {
            var all = FormationPresets.All(4, 3);
            Assert.Equal(4, all.Count);
            Assert.Contains(all, f => f.Id == "hangngang");
            Assert.Contains(all, f => f.Id == "canhcung");
            Assert.Contains(all, f => f.Id == "canhtrai");
            Assert.Contains(all, f => f.Id == "canhphai");
        }

        [Fact]
        public void Preset_Dung_Duoc_Ngay_Qua_FromCells()
        {
            var rows = FormationBuilder.FromCells(Spec("canhcung", 2, 3), 12000, TroopType.CungBinh);
            Assert.Equal(2, rows.Count);
            Assert.Equal(3, rows[0].Groups.Count);
            Assert.Equal(-Bow, rows[0].Groups[1].Ey.Value, 4);
            Assert.Equal(12000, rows[0].Soldiers + rows[1].Soldiers);
        }
    }
}
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~FormationPresetTests`
Kỳ vọng: LỖI BIÊN DỊCH — `FormationPresets` chưa tồn tại.

- [ ] **Bước 3: Viết `FormationPresets`**

Thêm vào cuối `Server/FormationLoader.cs` (trong namespace `Ctxd.Server`):

```csharp
    /// <summary>
    /// Sinh 4 đội hình tái hiện đúng enum RowShape cũ. Công thức chép từ
    /// Assets/Ctxd/Battle/BattleSideField.cs:190-202 — giữ ở MỘT chỗ để không chép tay ra JSON sai số.
    /// </summary>
    public static class FormationPresets
    {
        public const float DefaultBowDepth = 0.55f;
        public const float DefaultWingOffset = 2.4f;

        public static List<FormationDto> All(int rows, int groupsPerRow)
            => new List<FormationDto>
            {
                Build("hangngang", rows, groupsPerRow),
                Build("canhcung",  rows, groupsPerRow),
                Build("canhtrai",  rows, groupsPerRow),
                Build("canhphai",  rows, groupsPerRow),
            };

        public static FormationDto Build(string id, int rows, int groupsPerRow,
                                         float bowDepth = DefaultBowDepth, float wingOffset = DefaultWingOffset)
        {
            rows = Math.Max(1, rows);
            groupsPerRow = Math.Max(1, groupsPerRow);
            var dto = new FormationDto { Id = id, Name = NameOf(id), Desc = DescOf(id) };
            bool wing = id == "canhtrai" || id == "canhphai";
            float side = id == "canhtrai" ? -wingOffset : wingOffset;
            int rowCount = wing ? 1 : rows;          // cánh là MỘT cột bên hông, không nhiều hàng

            for (int r = 0; r < rowCount; r++)
                for (int gi = 0; gi < groupsPerRow; gi++)
                {
                    var cell = new FormationCellDto { Row = r };
                    if (wing)
                    {
                        // BattleSideField: target = groupAxis*(sideSign*wingOffset) + rowAxis*(gi*0.8)
                        cell.Neo = true;
                        cell.X = side;
                        cell.Y = gi * 0.8f;
                    }
                    else
                    {
                        // BattleSideField: target = rowAxis*rowSlot + groupAxis*(gi - (n-1)/2)
                        cell.X = gi - (groupsPerRow - 1) * 0.5f;
                        cell.Y = 0f;
                        if (id == "canhcung" && groupsPerRow > 1 && bowDepth > 0f)
                        {
                            // chỉ hàng ĐANG giao tranh mới cong → nằm ở EX/EY
                            float mid = (groupsPerRow - 1) * 0.5f;
                            float t = (gi - mid) / Math.Max(1f, mid);
                            cell.EX = cell.X;
                            cell.EY = -(bowDepth * (1f - t * t));
                        }
                    }
                    dto.Cells.Add(cell);
                }
            return dto;
        }

        static string NameOf(string id)
        {
            switch (id)
            {
                case "hangngang": return "Hàng Ngang";
                case "canhcung":  return "Cánh Cung";
                case "canhtrai":  return "Cánh Trái";
                case "canhphai":  return "Cánh Phải";
                default:          return id;
            }
        }

        static string DescOf(string id)
        {
            switch (id)
            {
                case "hangngang": return "Dàn thẳng, trải đều quanh trục giữa.";
                case "canhcung":  return "Thế chờ dàn thẳng; giáp lá cà thì tâm hàng nhô lên thành cung.";
                case "canhtrai":  return "Cột quân neo bên hông TRÁI, luôn giao tranh.";
                case "canhphai":  return "Cột quân neo bên hông PHẢI, luôn giao tranh.";
                default:          return "";
            }
        }
    }
```

- [ ] **Bước 4: Chạy test để chắc chắn nó XANH**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL, tổng test **tăng đúng +5** (146 → 151).

- [ ] **Bước 5: Ghi 4 preset vào `formations.json`**

Công thức phải nằm ở MỘT chỗ, không chép tay ra JSON. Thêm một chế độ vào
`Server/Program.cs` — trong `switch (mode)` (dòng 22-27), thêm một `case` trước
`default`:

```csharp
                case "genformations": return GenFormations();
```

và thêm hàm sau vào class `Program`:

```csharp
        /// <summary>Ghi 4 preset ra data/formations.json, GIỮ NGUYÊN các đội hình người dùng đã tự soạn.</summary>
        private static int GenFormations()
        {
            var dto = new FormationLibraryDto();
            dto.Formations.AddRange(FormationPresets.All(4, 3));

            string outPath = Path.Combine(ScenarioLoader.ResolveDataDir(), FormationLoader.FileName);
            if (File.Exists(outPath))
            {
                var existing = Wire.Deserialize<FormationLibraryDto>(File.ReadAllText(outPath));
                if (existing?.Formations != null)
                    foreach (var f in existing.Formations)
                        if (f != null && !dto.Formations.Exists(x => x.Id == f.Id)) dto.Formations.Add(f);
            }

            File.WriteAllText(outPath, JsonConvert.SerializeObject(dto, Formatting.Indented));
            Console.WriteLine($"[server] đã ghi {dto.Formations.Count} đội hình vào '{outPath}'.");
            return 0;
        }
```

Thêm `using Newtonsoft.Json;` vào `Program.cs` (`System.IO` đã có sẵn ở dòng 3).
Cập nhật luôn bình luận `<summary>` liệt kê các mode ở đầu class (dòng 11-16), thêm
dòng `///   genformations      — ghi 4 preset đội hình ra data/formations.json.`

Chạy: `dotnet run --project Server/CtxdServer.csproj -- genformations`
Kỳ vọng: in `đã ghi 5 đội hình` (4 preset + `muiten` giữ lại).

Kiểm lại: `dotnet run --project Server/CtxdServer.csproj -- selftest`
Kỳ vọng: `[server] nạp 5 đội hình từ …`.

- [ ] **Bước 6: Commit**

```bash
git add Server/FormationLoader.cs Server/Program.cs Server/data/formations.json Tests/CtxdSim.Tests/FormationPresetTests.cs
git commit -m "feat(server): 4 preset đội hình tái hiện enum RowShape cũ + lệnh genformations"
```

---

### Task 8: Client render theo offset

**Files:**
- Modify: `Assets/Ctxd/Battle/BattleSideField.cs:158-205`

**Interfaces:**
- Consumes: `GroupSnapshot.Ox/Oy/Neo/Ex/Ey` (Task 4)

Task này **không có test tự động** (cần Unity runtime). Nghiệm thu bằng biên dịch sạch
+ chạy thật.

- [ ] **Bước 1: Sửa vòng tính slot chiều sâu**

Trong `ApplyStateInternal`, thay khối dòng 158-166:

```csharp
            var rowSlotOf = new Dictionary<int, int>();
            int slot = 0;
            for (int r = 0; r < snap.Formation.Count; r++)
            {
                var shape = snap.Formation[r].Shape;
                if (shape == Sim.RowShape.CanhTrai || shape == Sim.RowShape.CanhPhai) continue;
                int s = 0;
                // Ô NEO không chiếm slot chiều sâu (đứng bên hông) — giống hàng cánh của đường cũ.
                foreach (var g in snap.Formation[r].Groups) if (!g.Neo) s += g.Soldiers;
                // (hàng data-driven toàn ô Neo → s = 0 → không vào rowSlotOf; mọi chỗ tra phải TryGetValue)
                if (s > 0) { rowSlotOf[r] = slot; slot++; }
            }
```

- [ ] **Bước 2: Sửa khối tính `target`**

Thay khối dòng 183-205 (từ `bool wing = …` tới hết `else { … }`):

```csharp
                    // ── Đội hình DATA-DRIVEN: chỗ đứng do dữ liệu quyết, bỏ qua hoàn toàn nhánh enum. ──
                    // Nhận diện bằng CỜ row.Free, KHÔNG dò offset khác 0: {X:0,Y:0} là toạ độ hợp lệ
                    // (tướng một hình đơn đứng giữa) và sẽ bị nhận nhầm là "chưa khai".
                    int rowSlot;
                    Vector2 target;
                    bool arc = false;
                    if (row.Free)
                    {
                        // TryGetValue chứ KHÔNG rowSlotOf[r]: hàng toàn ô Neo không có slot → tra thẳng sẽ ném lỗi.
                        rowSlot = (!g.Neo && rowSlotOf.TryGetValue(r, out var s0)) ? s0 : 0;
                        bool engaged = rowSlot == 0;                       // giáp lá cà → dùng thế chiến
                        float ox = engaged && g.Ex.HasValue ? g.Ex.Value : g.Ox;
                        float oy = engaged && g.Ey.HasValue ? g.Ey.Value : g.Oy;
                        target = _groupAxis * ox + _rowAxis * (rowSlot + oy);
                    }
                    else
                    {
                        bool wing = row.Shape == Sim.RowShape.CanhTrai || row.Shape == Sim.RowShape.CanhPhai;
                        rowSlot = wing ? 0 : rowSlotOf[r];   // cánh luôn "giao tranh"
                        if (wing)
                        {
                            float sideSign = row.Shape == Sim.RowShape.CanhTrai ? -1f : 1f;
                            target = _groupAxis * (sideSign * _layout.wingOffset) + _rowAxis * (gi * 0.8f);
                        }
                        else
                        {
                            target = _rowAxis * rowSlot + _groupAxis * (gi - (row.Groups.Count - 1) * 0.5f);
                            if (row.Shape == Sim.RowShape.CanhCung && rowSlot == 0 && row.Groups.Count > 1 && _layout.bowDepth > 0f)
                            {
                                float mid = (row.Groups.Count - 1) * 0.5f;
                                float tt = (gi - mid) / Mathf.Max(1f, mid);
                                target -= _rowAxis * (_layout.bowDepth * (1f - tt * tt));
                                arc = true;
                            }
                        }
                    }
```

Xoá khai báo `Vector2 target;` và `bool arc = false;` cũ ở dòng 185-186 (đã gộp vào
trên), và bỏ dòng `int rowSlot = wing ? 0 : rowSlotOf[r];` cũ.

**Cẩn thận:** đường cũ vẫn dùng `rowSlotOf[r]` trực tiếp — đúng, vì hàng không-cánh
luôn có slot khi còn quân. Không đổi thành `TryGetValue` ở nhánh cũ để giữ nguyên hành
vi (kể cả hành vi ném lỗi nếu có bug ở nơi khác).

- [ ] **Bước 3: Kiểm tra Unity biên dịch sạch**

Trong Unity (nhớ chọn đúng instance `ctxd_client`), gọi `refresh_unity` rồi
`read_console` lọc lỗi.
Kỳ vọng: 0 lỗi biên dịch.

- [ ] **Bước 4: Chạy thật**

1. Sửa `Server/data/roster.json`, thêm `"FormationId": "canhcung"` vào tướng `guanyu`
   và **xoá** `"RowShape": "CanhCung"` của tướng đó.
2. Chạy server: `dotnet run --project Server/CtxdServer.csproj -- server`
3. Trong Unity mở scene `Assets/Ctxd/Scenes/BattleServer.unity`, bấm Play, đánh một trận
   có `guanyu`.

Kỳ vọng quan sát được:
- **VỊ TRÍ CÁC NHÓM**: hàng đầu của Quan Vũ cong hình cánh cung, hàng sau thẳng.
- Giết sạch hàng đầu → hàng sau dồn lên **và** chuyển sang thế cong.
- Console client 0 lỗi.

> **KHÁC BIỆT CÓ CHỦ Ý — đừng đi "sửa" nó.** Đường data-driven đặt `arc = false` (thiết kế
> §5.3), nên lính *bên trong* một nhóm vẫn xếp khối `SpriteCols × SpriteRows` thay vì dàn dọc
> đường cung như đường enum cũ (`arcMode`). Nghĩa là **vị trí các NHÓM** khớp đường cũ, còn
> **cách xếp lính TRONG nhóm** thì không — và đó là chủ ý. Muốn dàn lính dọc cung thì khai
> `SpriteCols` lớn + `SpriteRows: 1` ở cấp ô. Nếu thấy khác biệt này, ghi vào báo cáo là xong,
> KHÔNG được bê logic `arcMode` sang mô hình mới.

Đổi `FormationId` sang `"muiten"` và chạy lại: quân phải xếp hình mũi tên (một ô nhô
lên trước, hai ô cung binh xoè sau).

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Battle/BattleSideField.cs Server/data/roster.json
git commit -m "feat(battle): client xếp quân theo TOẠ ĐỘ từ dữ liệu — enum RowShape thành đường tương thích"
```

---

## Tự soát kế hoạch

**Phủ spec:** mục 3.1 → Task 1-2; 3.2 (Y là độ lệch) → Task 2 + Task 8; 3.3 (hàng logic
tách rời) → Task 2; 3.4 (thế chờ/thế chiến) → Task 2, 4, 7, 8; 3.5 (JSON là nguồn sự
thật) → Task 5; mục 4 (lược đồ) → Task 5; 4.1 (chia binh) → Task 2-3; 4.2 (4 preset) →
Task 7; 5.1 (server) → Task 5-6; 5.2 (wire) → Task 4; 5.3 (client) → Task 8; 5.4 (tương
thích ngược) → Task 5 + Task 4.

**Chưa phủ (thuộc kế hoạch sau):** mục 6 (bộ công cụ 4 tab), 6.7 (soát lỗi + xuất tài
liệu). Đó là các Đợt 2-4, sẽ có kế hoạch riêng viết sau khi Đợt 1 hạ cánh — lúc đó giao
diện của lõi đã là thật chứ không phải phỏng đoán.

**Nhất quán kiểu:** `FormationCell.Ex/Ey` (`float?`) ↔ `Group.Ex/Ey` (`float?`) ↔
`GroupSnapshot.Ex/Ey` (`float?`) ↔ `FormationCellDto.EX/EY` (`float?`, tên viết hoa vì
là khoá JSON). `FormationSpec.*Mult` là `float`, `FormationDto.*Mult` là `double` (JSON
số thực), ép kiểu trong `ToSpec`. `GeneralStats` là **struct** nên `ApplyFormationBonus`
phải gán lại `c.Stats`.
