# Lõi Config (bảng mô tả trường + soát lỗi + sinh tài liệu) — Kế hoạch triển khai

> **Cho người/agent thực thi:** BẮT BUỘC dùng sub-skill `superpowers:subagent-driven-development`
> để làm từng task một. Các bước dùng checkbox (`- [ ]`).

**Mục tiêu:** Dựng "bộ não" của Bàn Công Cụ Config bằng **C# thuần** — bảng mô tả toàn bộ
trường config, bộ soát lỗi, và bộ sinh tài liệu. Không một dòng UnityEngine, nên kiểm thử
được offline bằng `dotnet test`.

**Kiến trúc:** Một bảng mô tả trường (`ConfigSchema`) khai một lần, dùng cho **ba việc**: sinh
giao diện (Đợt sau), soát lỗi, và xuất tài liệu. Bộ soát lỗi nhận dữ liệu qua tham số
(`ValidationInput`) chứ không tự đọc đĩa hay đụng Unity — nhờ vậy test chạy tất định và phần
phụ thuộc Unity (danh sách ngoại hình, danh sách FX) được **tiêm vào** từ ngoài.

**Tech Stack:** C# net8.0, xUnit, Newtonsoft.Json (đã có sẵn).

**Spec:** `docs/superpowers/specs/2026-08-16-config-workbench-design.md` (mục 6.2, 6.7)

## Ràng buộc toàn cục

- **Mốc chuẩn:** `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj` — đầu kế hoạch **183
  test xanh** trên `feature/config-workbench`. Nghiệm thu theo **ĐỘ TĂNG**, không dùng số tuyệt
  đối (số tuyệt đối đã sai 2 lần ở đợt trước vì nhánh nền dịch chuyển).
- **`Assets/Ctxd/Config/**` phải THUẦN C#** — tuyệt đối không `using UnityEngine` /
  `using UnityEditor`. Đây là điều kiện sống còn để `dotnet test` biên dịch được.
- Bình luận code **TIẾNG VIỆT**, bám văn phong file xung quanh (mở
  `Assets/Ctxd/Battle/Sim/Formation.cs` xem mẫu: dùng `── ... ──`, viết hoa để nhấn, giải thích
  *lý do* chứ không mô tả lại code).
- **Không đổi** `JsonSerializerSettings` toàn cục của `Wire.cs`.
- Không sửa hành vi dữ liệu đang chạy — kế hoạch này chỉ THÊM, không đổi gì sẵn có ngoài một
  dòng trong file dự án test.
- Commit sau mỗi task.

---

## Cấu trúc file

| File | Trách nhiệm | Loại |
|---|---|---|
| `Assets/Ctxd/Config/ConfigSchema.cs` | Mô hình `FieldSpec`/`TypeSpec` + sổ đăng ký `ConfigSchema` | Tạo |
| `Assets/Ctxd/Config/SchemaFormation.cs` | Khai trường của đội hình + ô | Tạo |
| `Assets/Ctxd/Config/SchemaGeneral.cs` | Khai trường của tướng | Tạo |
| `Assets/Ctxd/Config/SchemaTactic.cs` | Khai trường của chiến pháp + bước rule | Tạo |
| `Assets/Ctxd/Config/SchemaStage.cs` | Khai trường của màn chơi + kịch bản | Tạo |
| `Assets/Ctxd/Config/ConfigIssue.cs` | Mô hình lỗi + gợi ý "ý bạn là…" | Tạo |
| `Assets/Ctxd/Config/ConfigValidator.cs` | Bộ soát lỗi | Tạo |
| `Assets/Ctxd/Config/ConfigDocGen.cs` | Sinh `docs/config-reference.md` | Tạo |
| `Tests/CtxdSim.Tests/CtxdSim.Tests.csproj` | Thêm 1 dòng gom thư mục Config | Sửa |
| `Tests/CtxdSim.Tests/ConfigSchemaTests.cs` | Test bảng mô tả + đối chiếu reflection | Tạo |
| `Tests/CtxdSim.Tests/ConfigValidatorTests.cs` | Test bộ soát lỗi | Tạo |

Tách schema thành 4 file theo nhóm dữ liệu (thay vì một file 80 trường) vì mỗi nhóm sẽ được
soát riêng, và file 80 trường là file không ai đọc nổi.

---

### Task 1: Mô hình bảng mô tả trường + sổ đăng ký

**Files:**
- Create: `Assets/Ctxd/Config/ConfigSchema.cs`
- Modify: `Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
- Test: `Tests/CtxdSim.Tests/ConfigSchemaTests.cs`

**Interfaces:**
- Produces: `Ctxd.Config.FieldKind` (enum), `Ctxd.Config.FieldSpec`, `Ctxd.Config.TypeSpec`,
  `Ctxd.Config.ConfigSchema` (static: `IReadOnlyList<TypeSpec> All`, `TypeSpec Get(string id)`,
  `void Register(TypeSpec)`)

- [ ] **Bước 1: Viết test thất bại**

Tạo `Tests/CtxdSim.Tests/ConfigSchemaTests.cs`:

```csharp
using System.Linq;
using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>Bảng mô tả trường — khai một lần, dùng cho sinh form + soát lỗi + xuất tài liệu.</summary>
    public class ConfigSchemaTests
    {
        [Fact]
        public void FieldSpec_Mac_Dinh_La_Khong_Bat_Buoc()
        {
            var f = new FieldSpec { Name = "X", Kind = FieldKind.Number };
            Assert.False(f.Required);
            Assert.Null(f.Allowed);
            Assert.Null(f.RefTarget);
        }

        [Fact]
        public void TypeSpec_Tra_Duoc_Truong_Theo_Ten_Khong_Phan_Biet_Hoa_Thuong()
        {
            var t = new TypeSpec { Id = "thu", Name = "Thử" };
            t.Fields.Add(new FieldSpec { Name = "Troop", Kind = FieldKind.Enum });

            Assert.NotNull(t.Field("Troop"));
            Assert.NotNull(t.Field("troop"));
            Assert.Null(t.Field("khongco"));
        }

        [Fact]
        public void ConfigSchema_Dang_Ky_Va_Tra_Cuu_Duoc()
        {
            // ConfigSchema tự nạp mọi bảng khi truy cập lần đầu.
            Assert.NotEmpty(ConfigSchema.All);
            Assert.All(ConfigSchema.All, t => Assert.False(string.IsNullOrEmpty(t.Id)));
            Assert.All(ConfigSchema.All, t => Assert.NotEmpty(t.Fields));
        }

        [Fact]
        public void Moi_Truong_Deu_Co_Mo_Ta_Tieng_Viet()
        {
            // Bảng này VỪA LÀ tài liệu bàn giao — trường không có mô tả là trường vô dụng.
            foreach (var t in ConfigSchema.All)
                foreach (var f in t.Fields)
                    Assert.False(string.IsNullOrWhiteSpace(f.Desc), $"{t.Id}.{f.Name} thiếu mô tả");
        }

        [Fact]
        public void Truong_Kieu_Enum_Phai_Liet_Ke_Gia_Tri_Hop_Le()
        {
            foreach (var t in ConfigSchema.All)
                foreach (var f in t.Fields.Where(x => x.Kind == FieldKind.Enum))
                    Assert.True(f.Allowed != null && f.Allowed.Length > 0,
                        $"{t.Id}.{f.Name} là enum nhưng không khai giá trị hợp lệ");
        }

        [Fact]
        public void Truong_Kieu_Tham_Chieu_Phai_Khai_Tro_Toi_Dau()
        {
            foreach (var t in ConfigSchema.All)
                foreach (var f in t.Fields.Where(x => x.Kind == FieldKind.Ref))
                    Assert.False(string.IsNullOrEmpty(f.RefTarget),
                        $"{t.Id}.{f.Name} là tham chiếu nhưng không khai RefTarget");
        }

        [Fact]
        public void Khong_Co_Ten_Truong_Trung_Trong_Cung_Mot_Bang()
        {
            foreach (var t in ConfigSchema.All)
            {
                var dup = t.Fields.GroupBy(f => f.Name.ToLowerInvariant()).Where(g => g.Count() > 1).ToList();
                Assert.True(dup.Count == 0, $"{t.Id} có trường trùng tên: {string.Join(", ", dup.Select(g => g.Key))}");
            }
        }
    }
}
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~ConfigSchemaTests`
Kỳ vọng: LỖI BIÊN DỊCH — namespace `Ctxd.Config` chưa tồn tại.

- [ ] **Bước 3: Viết mô hình**

Tạo `Assets/Ctxd/Config/ConfigSchema.cs`:

```csharp
using System;
using System.Collections.Generic;

namespace Ctxd.Config
{
    /// <summary>Kiểu dữ liệu của một trường config — quyết định vẽ ô nhập nào và kiểm thế nào.</summary>
    public enum FieldKind
    {
        Text,       // chuỗi tự do
        Int,        // số nguyên
        Number,     // số thực
        Bool,       // đúng/sai
        Enum,       // chọn từ danh sách cố định (xem Allowed)
        Ref,        // trỏ tới Id của thứ khác (xem RefTarget)
        ArtId,      // trỏ tới một ngoại hình / sprite trong kho art
        List,       // danh sách giá trị đơn
        Nested,     // đối tượng lồng (mô tả bởi một TypeSpec khác, xem RefTarget)
    }

    /// <summary>
    /// Mô tả MỘT trường config. Đây là nguồn sự thật duy nhất, dùng cho ba việc:
    /// sinh ô nhập trong tool, kiểm tra dữ liệu, và xuất tài liệu bàn giao.
    /// Thêm trường mới vào DTO mà quên khai ở đây thì test đối chiếu sẽ ĐỎ.
    /// </summary>
    public sealed class FieldSpec
    {
        /// <summary>Tên khoá trong JSON — phải khớp CHÍNH XÁC tên field của DTO.</summary>
        public string Name;
        public FieldKind Kind;
        /// <summary>Mặc định hiển thị cho người đọc, vd "0 → 3", "null = theo binh chủng".</summary>
        public string Default = "";
        /// <summary>Mô tả TIẾNG VIỆT. Bắt buộc — bảng này chính là tài liệu bàn giao.</summary>
        public string Desc = "";
        /// <summary>Giá trị hợp lệ, chỉ dùng khi <see cref="Kind"/> = Enum.</summary>
        public string[] Allowed;
        /// <summary>Trỏ tới cái gì: "formation" | "general" | "stage" | "tactic" | id của TypeSpec lồng.</summary>
        public string RefTarget;
        /// <summary>Thiếu trường này là dữ liệu hỏng.</summary>
        public bool Required;
    }

    /// <summary>Mô tả một LOẠI đối tượng config (tướng, đội hình, ô, chiến pháp…).</summary>
    public sealed class TypeSpec
    {
        /// <summary>Khoá tra cứu, vd "formation", "cell", "general".</summary>
        public string Id;
        /// <summary>Tên tiếng Việt hiển thị cho người dùng.</summary>
        public string Name;
        /// <summary>File JSON chứa nó, vd "roster.json / stage_*.json".</summary>
        public string Owner = "";
        public readonly List<FieldSpec> Fields = new List<FieldSpec>();

        /// <summary>null nếu không có. Không phân biệt hoa thường vì Newtonsoft cũng vậy.</summary>
        public FieldSpec Field(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var f in Fields)
                if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }
    }

    /// <summary>
    /// Sổ đăng ký mọi bảng mô tả. Tự nạp khi truy cập lần đầu — nơi gọi không phải nhớ gọi Init.
    /// </summary>
    public static class ConfigSchema
    {
        private static readonly List<TypeSpec> _all = new List<TypeSpec>();
        private static bool _loaded;

        public static IReadOnlyList<TypeSpec> All { get { EnsureLoaded(); return _all; } }

        public static TypeSpec Get(string id)
        {
            EnsureLoaded();
            foreach (var t in _all)
                if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        /// <summary>Các file Schema*.cs gọi hàm này lúc nạp. Trùng Id thì ghi đè.</summary>
        public static void Register(TypeSpec spec)
        {
            if (spec == null || string.IsNullOrEmpty(spec.Id)) return;
            for (int i = 0; i < _all.Count; i++)
                if (string.Equals(_all[i].Id, spec.Id, StringComparison.OrdinalIgnoreCase)) { _all[i] = spec; return; }
            _all.Add(spec);
        }

        /// <summary>Nạp mọi bảng. Gọi tường minh từng file thay vì quét reflection — thứ tự tất định,
        /// và thiếu bảng nào thì lỗi biên dịch chứ không im lặng thiếu lúc chạy.</summary>
        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;   // đặt TRƯỚC để các Register bên dưới không đệ quy vô hạn
            SchemaFormation.Register();
            SchemaGeneral.Register();
            SchemaTactic.Register();
            SchemaStage.Register();
        }
    }
}
```

**Lưu ý:** bốn lời gọi `Schema*.Register()` sẽ chưa biên dịch được cho tới Task 2-5. Để Task 1
chạy được, **tạm thời** tạo 4 file rỗng, mỗi file một class với hàm `Register()` thân rỗng:

```csharp
// Assets/Ctxd/Config/SchemaFormation.cs (và tương tự cho 3 file kia)
namespace Ctxd.Config
{
    /// <summary>Bảng mô tả trường của ĐỘI HÌNH — điền ở Task 2.</summary>
    internal static class SchemaFormation
    {
        internal static void Register() { }
    }
}
```

Sửa `Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`, thêm ngay dưới dòng gom `Battle\Sim`:

```xml
    <Compile Include="..\..\Assets\Ctxd\Config\**\*.cs" />
```

- [ ] **Bước 4: Chạy test**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL. Ba test đầu XANH. Bốn test cuối (`Moi_Truong_Deu_Co_Mo_Ta…` v.v.) cũng xanh
**một cách tầm thường** vì bảng còn rỗng — đó là chủ ý, chúng sẽ có răng từ Task 2.

**Lưu ý:** test `ConfigSchema_Dang_Ky_Va_Tra_Cuu_Duoc` có `Assert.NotEmpty(ConfigSchema.All)`
sẽ ĐỎ vì chưa bảng nào đăng ký. Ở Task 1, **tạm đổi** assert đó thành
`Assert.NotNull(ConfigSchema.All);` kèm bình luận `// TODO Task 2: đổi lại NotEmpty khi có bảng đầu tiên`
— và Task 2 BẮT BUỘC đổi lại.

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Config Tests/CtxdSim.Tests/CtxdSim.Tests.csproj Tests/CtxdSim.Tests/ConfigSchemaTests.cs
git commit -m "feat(config): mô hình bảng mô tả trường (FieldSpec/TypeSpec/ConfigSchema) — thuần C#, test offline"
```

---

### Task 2: Bảng mô tả trường của ĐỘI HÌNH và Ô

**Files:**
- Modify: `Assets/Ctxd/Config/SchemaFormation.cs`
- Test: `Tests/CtxdSim.Tests/ConfigSchemaTests.cs` (thêm test đối chiếu reflection)

**Interfaces:**
- Consumes: `FieldSpec`, `TypeSpec`, `ConfigSchema.Register` (Task 1)
- Produces: bảng `"formation"` và `"cell"` trong `ConfigSchema`

- [ ] **Bước 1: Viết test thất bại**

Đổi `Assert.NotNull(ConfigSchema.All)` ở Task 1 trở lại thành `Assert.NotEmpty(ConfigSchema.All)`
và xoá dòng TODO. Rồi thêm vào `ConfigSchemaTests.cs`:

```csharp
        [Fact]
        public void Bang_Doi_Hinh_Phu_HET_Field_Cua_FormationDto()
        {
            // Chống trôi: thêm field vào DTO mà quên khai bảng thì test này ĐỎ.
            var t = ConfigSchema.Get("formation");
            Assert.NotNull(t);
            foreach (var f in typeof(Ctxd.Server.FormationDto).GetFields())
                Assert.True(t.Field(f.Name) != null, $"FormationDto.{f.Name} chưa được khai trong bảng 'formation'");
            foreach (var f in t.Fields)
                Assert.True(typeof(Ctxd.Server.FormationDto).GetField(f.Name) != null,
                    $"bảng 'formation' khai trường '{f.Name}' không có thật trong FormationDto");
        }

        [Fact]
        public void Bang_O_Phu_HET_Field_Cua_FormationCellDto()
        {
            var t = ConfigSchema.Get("cell");
            Assert.NotNull(t);
            foreach (var f in typeof(Ctxd.Server.FormationCellDto).GetFields())
                Assert.True(t.Field(f.Name) != null, $"FormationCellDto.{f.Name} chưa được khai trong bảng 'cell'");
            foreach (var f in t.Fields)
                Assert.True(typeof(Ctxd.Server.FormationCellDto).GetField(f.Name) != null,
                    $"bảng 'cell' khai trường '{f.Name}' không có thật trong FormationCellDto");
        }

        [Fact]
        public void Truong_Troop_Cua_O_Liet_Ke_Dung_5_Binh_Chung()
        {
            var f = ConfigSchema.Get("cell").Field("Troop");
            Assert.Equal(FieldKind.Enum, f.Kind);
            Assert.Equal(new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" }, f.Allowed);
            Assert.DoesNotContain("BoBinh", f.Allowed);   // bẫy kinh điển: bộ binh = ThuongBinh
        }
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~ConfigSchemaTests`
Kỳ vọng: FAIL — `ConfigSchema.Get("formation")` trả null.

- [ ] **Bước 3: Điền bảng**

Ghi đè `Assets/Ctxd/Config/SchemaFormation.cs`. Mọi trường phải khớp **chính xác** tên field
trong `Server/FormationLoader.cs` (`FormationDto` dòng ~47, `FormationCellDto` dòng ~18):

```csharp
namespace Ctxd.Config
{
    /// <summary>Bảng mô tả trường của ĐỘI HÌNH và Ô — nguồn cho form, soát lỗi, và tài liệu.</summary>
    internal static class SchemaFormation
    {
        /// <summary>5 binh chủng. KHÔNG có "BoBinh" — bộ binh là ThuongBinh (bẫy kinh điển).</summary>
        internal static readonly string[] Troops = { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" };

        internal static void Register()
        {
            var f = new TypeSpec { Id = "formation", Name = "Đội hình", Owner = "formations.json" };
            f.Fields.Add(new FieldSpec { Name = "Id", Kind = FieldKind.Text, Required = true,
                Desc = "Khoá duy nhất. Tướng trỏ tới đội hình này bằng đúng chuỗi đó ở trường FormationId." });
            f.Fields.Add(new FieldSpec { Name = "Name", Kind = FieldKind.Text, Default = "= Id",
                Desc = "Tên hiển thị cho người đọc." });
            f.Fields.Add(new FieldSpec { Name = "Desc", Kind = FieldKind.Text,
                Desc = "Mô tả một dòng — ghi cho người sau hiểu ý đồ đội hình." });
            f.Fields.Add(new FieldSpec { Name = "NormalAtkMult", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Nhân vào sát thương thường của tướng. ≤ 0 coi như KHÔNG KHAI (về 1.0) + cảnh báo." });
            f.Fields.Add(new FieldSpec { Name = "NormalDefMult", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Nhân vào phòng thủ thường. ≤ 0 coi như không khai." });
            f.Fields.Add(new FieldSpec { Name = "TacticAtkMult", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Nhân vào sát thương chiến pháp. ≤ 0 coi như không khai." });
            f.Fields.Add(new FieldSpec { Name = "TacticDefMult", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Nhân vào phòng thủ chiến pháp. ≤ 0 coi như không khai." });
            f.Fields.Add(new FieldSpec { Name = "FavouredTroops", Kind = FieldKind.List, Default = "không khai",
                Desc = "Binh chủng hợp đội hình này. Hiện chỉ là gợi ý cho người config, CHƯA ảnh hưởng số liệu." });
            f.Fields.Add(new FieldSpec { Name = "Cells", Kind = FieldKind.Nested, RefTarget = "cell", Required = true,
                Desc = "Danh sách ô. Mỗi ô là một túi máu và một chỗ đứng. Rỗng = đội hình vô hiệu (server cảnh báo rồi bỏ qua)." });
            ConfigSchema.Register(f);

            var c = new TypeSpec { Id = "cell", Name = "Ô đội hình", Owner = "formations.json → Cells" };
            c.Fields.Add(new FieldSpec { Name = "X", Kind = FieldKind.Number, Default = "0",
                Desc = "Lệch NGANG. Âm = sang trái. Đơn vị = 1 khoảng cách nhóm." });
            c.Fields.Add(new FieldSpec { Name = "Y", Kind = FieldKind.Number, Default = "0",
                Desc = "Lệch NÔNG/SÂU so với VẠCH CỦA HÀNG MÌNH (không phải toạ độ tuyệt đối). ÂM = nhô về phía địch." });
            c.Fields.Add(new FieldSpec { Name = "EX", Kind = FieldKind.Number, Default = "= X",
                Desc = "Lệch ngang KHI GIÁP LÁ CÀ (hàng đã lên tuyến đầu). Bỏ trống = đứng yên." });
            c.Fields.Add(new FieldSpec { Name = "EY", Kind = FieldKind.Number, Default = "= Y",
                Desc = "Lệch sâu khi giáp lá cà. Đây là chỗ đặt độ cong của thế cánh cung." });
            c.Fields.Add(new FieldSpec { Name = "Row", Kind = FieldKind.Int, Default = "0",
                Desc = "Hàng LOGIC cho luật đánh (hàng 0 chịu đòn trước). KHÔNG quyết định chỗ đứng — chỗ đứng là X/Y." });
            c.Fields.Add(new FieldSpec { Name = "Neo", Kind = FieldKind.Bool, Default = "false",
                Desc = "true = X/Y là toạ độ TUYỆT ĐỐI, ô không chiếm slot chiều sâu và luôn ở thế giao tranh (dùng cho hàng cánh)." });
            c.Fields.Add(new FieldSpec { Name = "Troop", Kind = FieldKind.Enum, Allowed = Troops, Default = "theo binh chủng tướng",
                Desc = "Binh chủng riêng của ô. Bỏ trống = dùng binh chủng của tướng." });
            c.Fields.Add(new FieldSpec { Name = "VisualId", Kind = FieldKind.ArtId, Default = "theo binh chủng",
                Desc = "Ngoại hình riêng của ô (unitId của UnitVisualDefinition, vd \"43\")." });
            c.Fields.Add(new FieldSpec { Name = "Scale", Kind = FieldKind.Number, Default = "0 → 1×",
                Desc = "Phóng to ô. Nhân lên cỡ lính chung của sân." });
            c.Fields.Add(new FieldSpec { Name = "SpriteCols", Kind = FieldKind.Int, Default = "0 → 3",
                Desc = "Số CỘT sprite trong ô. Đặt 1 cùng SpriteRows=1 để ô thành đúng MỘT hình." });
            c.Fields.Add(new FieldSpec { Name = "SpriteRows", Kind = FieldKind.Int, Default = "0 → 2",
                Desc = "Số HÀNG sprite trong ô. Đặt SpriteCols lớn + SpriteRows=1 để dàn lính thành một dải." });
            c.Fields.Add(new FieldSpec { Name = "Weight", Kind = FieldKind.Number, Default = "0 → 1",
                Desc = "Tỉ trọng chia binh. Mọi ô bỏ trống = chia đều. Khai 2 và 1 nghĩa là ô đầu nhận gấp đôi." });
            ConfigSchema.Register(c);
        }
    }
}
```

- [ ] **Bước 4: Chạy test**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL. Nếu test đối chiếu reflection ĐỎ vì thiếu/thừa trường thì **sửa bảng cho khớp
DTO**, không sửa test.

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Config/SchemaFormation.cs Tests/CtxdSim.Tests/ConfigSchemaTests.cs
git commit -m "feat(config): bảng mô tả trường đội hình + ô, có test đối chiếu reflection chống trôi"
```

---

### Task 3: Bảng mô tả trường của TƯỚNG

**Files:**
- Modify: `Assets/Ctxd/Config/SchemaGeneral.cs`
- Test: `Tests/CtxdSim.Tests/ConfigSchemaTests.cs`

**Interfaces:**
- Produces: bảng `"general"` trong `ConfigSchema`

- [ ] **Bước 1: Viết test thất bại**

```csharp
        [Fact]
        public void Bang_Tuong_Phu_HET_Field_Cua_GeneralDto()
        {
            var t = ConfigSchema.Get("general");
            Assert.NotNull(t);
            foreach (var f in typeof(Ctxd.Server.GeneralDto).GetFields())
                Assert.True(t.Field(f.Name) != null, $"GeneralDto.{f.Name} chưa được khai trong bảng 'general'");
            foreach (var f in t.Fields)
                Assert.True(typeof(Ctxd.Server.GeneralDto).GetField(f.Name) != null,
                    $"bảng 'general' khai trường '{f.Name}' không có thật trong GeneralDto");
        }

        [Fact]
        public void FormationId_Cua_Tuong_La_Tham_Chieu_Toi_Doi_Hinh()
        {
            var f = ConfigSchema.Get("general").Field("FormationId");
            Assert.Equal(FieldKind.Ref, f.Kind);
            Assert.Equal("formation", f.RefTarget);
        }
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~Bang_Tuong`
Kỳ vọng: FAIL — bảng `"general"` chưa có.

- [ ] **Bước 3: Điền bảng**

Ghi `Assets/Ctxd/Config/SchemaGeneral.cs`. **Mở `Server/ScenarioLoader.cs` đọc class
`GeneralDto` và khai ĐỦ MỌI field public** — test reflection sẽ bắt nếu thiếu. Dùng đúng khuôn
`new FieldSpec { … }` như Task 2, mô tả tiếng Việt cho từng trường.

Các trường và gợi ý mô tả (bám doc-comment sẵn có trong `ScenarioLoader.cs`):
`Id`(bắt buộc) · `DisplayName` · `Troop`(Enum, dùng `SchemaFormation.Troops`) ·
`NormalAtk`/`NormalDef`/`TacticAtk`/`TacticDef`/`Strategy`/`Resilience` (Number) ·
`TroopCapacity`(Int) · `Rows`(Int — *ghi rõ: nếu dùng `FormationId` thì số hàng thật do đội hình
quyết, nhưng màn "Chọn tướng" vẫn đọc trường này nên phải sửa cho khớp*) · `Level`(Int) ·
`FiveStar`/`CanAwaken`/`StartAwakened`(Bool) · `Skill1`/`Skill2`(Nested → `"tactic"`) ·
`Formation`(List — *đường cũ, dùng FormationId thay thế*) ·
`FormationId`(**Ref → "formation"**) · `GroupsPerRow`/`SpriteCols`/`SpriteRows`(Int) ·
`UnitScale`(Number) · `VisualId`(ArtId) · `RowShape`(Enum: `HangNgang`,`CanhCung`,`CanhTrai`,`CanhPhai`
— *đường cũ, ghi rõ là đã có thư viện thay thế*) · `RowShapes`(List) · `EngageRows`(Int) ·
`LowHpVisualId`(ArtId) · `LowHpPct`(Number) · `LastRowMiddleSingle`(Bool) ·
`LastRowMiddleVisualId`(ArtId) · `LastRowMiddleScale`(Number) · `Deputy`(Nested → `"general"`
— *ghi rõ: không dùng chung được với FormationId*) · `TerrainBonus`(List) ·
`CounterVsTroop`(List) · `Skill2Variants`(List).

- [ ] **Bước 4: Chạy test**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL.

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Config/SchemaGeneral.cs Tests/CtxdSim.Tests/ConfigSchemaTests.cs
git commit -m "feat(config): bảng mô tả trường tướng — 30+ trường, đối chiếu reflection với GeneralDto"
```

---

### Task 4: Bảng mô tả CHIẾN PHÁP và BƯỚC RULE

**Files:**
- Modify: `Assets/Ctxd/Config/SchemaTactic.cs`
- Test: `Tests/CtxdSim.Tests/ConfigSchemaTests.cs`

- [ ] **Bước 1: Viết test thất bại**

```csharp
        [Fact]
        public void Bang_Chien_Phap_Va_Buoc_Rule_Phu_HET_Field()
        {
            foreach (var (id, dto) in new (string, System.Type)[]
                     { ("tactic", typeof(Ctxd.Server.TacticDto)), ("rulestep", typeof(Ctxd.Server.RuleStepDto)) })
            {
                var t = ConfigSchema.Get(id);
                Assert.NotNull(t);
                foreach (var f in dto.GetFields())
                    Assert.True(t.Field(f.Name) != null, $"{dto.Name}.{f.Name} chưa khai trong bảng '{id}'");
                foreach (var f in t.Fields)
                    Assert.True(dto.GetField(f.Name) != null, $"bảng '{id}' khai '{f.Name}' không có thật");
            }
        }

        [Fact]
        public void Cac_Enum_Cua_Rule_Engine_Duoc_Liet_Ke_Day_Du()
        {
            var t = ConfigSchema.Get("rulestep");
            Assert.Contains("EnemyActive", t.Field("Scope").Allowed);
            Assert.Contains("AllyAll", t.Field("Scope").Allowed);
            Assert.Contains("FrontRow", t.Field("Rows").Allowed);
            Assert.Contains("AllRows", t.Field("Rows").Allowed);
            Assert.Contains("Damage", t.Field("Action").Allowed);
            Assert.Contains("Buff", t.Field("Action").Allowed);
        }
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~Bang_Chien_Phap`
Kỳ vọng: FAIL.

- [ ] **Bước 3: Điền bảng**

Ghi `Assets/Ctxd/Config/SchemaTactic.cs`, hai bảng `"tactic"` và `"rulestep"`. **Mở
`Server/ScenarioLoader.cs` đọc `TacticDto` và `RuleStepDto`**, khai đủ mọi field public.

Giá trị hợp lệ của các enum — **đọc từ `Assets/Ctxd/Battle/Sim/Enums.cs` để lấy chính xác**,
đừng chép từ trí nhớ:
- `TacticDto.Kind`: `Damage`, `AoeDamage`, `Confusion`, `InstantTo1Hp`, `Pushback`, `Buff`,
  `Heal`, `Fire`, `Rule`
- `RuleStepDto.Scope` (`TargetScope`): `EnemyActive`, `EnemyAll`, `AllySelf`, `AllyActive`, `AllyAll`
- `RuleStepDto.Rows` (`RowMode`): `FrontRow`, `FrontNRows`, `AllRows`, `RowIndex`
- `RuleStepDto.Condition` (`ConditionKind`): `Always`, `TargetHpBelowPct`, `TargetHpAbovePct`,
  `ActorMoraleFull`, `TerrainIs`, `TargetTroopPresent`, `Chance`
- `RuleStepDto.Action` (`ActionKind`): `Damage`, `InstantKill`, `SetToHpPct`, `Confuse`,
  `Pushback`, `Heal`, `Buff`
- `RuleStepDto.Dist` (`Distribution`): `EvenByHp`, `FocusFrontFirst`

Trong mô tả của `Kind`, ghi rõ: **khai `Program` thì `Kind` bị bỏ qua** (server tự đặt thành
`Rule`).

- [ ] **Bước 4: Chạy test**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL.

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Config/SchemaTactic.cs Tests/CtxdSim.Tests/ConfigSchemaTests.cs
git commit -m "feat(config): bảng mô tả chiến pháp + bước rule, liệt kê đủ 5 enum của rule-engine"
```

---

### Task 5: Bảng mô tả MÀN CHƠI và KỊCH BẢN

**Files:**
- Modify: `Assets/Ctxd/Config/SchemaStage.cs`
- Test: `Tests/CtxdSim.Tests/ConfigSchemaTests.cs`

- [ ] **Bước 1: Viết test thất bại**

```csharp
        [Fact]
        public void Bang_Man_Choi_Va_Kich_Ban_Phu_HET_Field()
        {
            foreach (var (id, dto) in new (string, System.Type)[]
                     { ("stage", typeof(Ctxd.Battle.Sim.Net.StageInfo)), ("scenario", typeof(Ctxd.Server.ScenarioDto)) })
            {
                var t = ConfigSchema.Get(id);
                Assert.NotNull(t);
                foreach (var f in dto.GetFields())
                    Assert.True(t.Field(f.Name) != null, $"{dto.Name}.{f.Name} chưa khai trong bảng '{id}'");
                foreach (var f in t.Fields)
                    Assert.True(dto.GetField(f.Name) != null, $"bảng '{id}' khai '{f.Name}' không có thật");
            }
        }

        [Fact]
        public void Dia_Hinh_Liet_Ke_Dung_6_Gia_Tri()
        {
            var f = ConfigSchema.Get("scenario").Field("Terrain");
            Assert.Equal(new[] { "Plain", "Mountain", "Forest", "Water", "City", "Pass" }, f.Allowed);
        }
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~Bang_Man_Choi`
Kỳ vọng: FAIL.

- [ ] **Bước 3: Điền bảng**

Ghi `Assets/Ctxd/Config/SchemaStage.cs`, hai bảng:
- `"stage"` cho `StageInfo` (đọc từ `Assets/Ctxd/Battle/Sim/Net/Protocol.cs`) — trường `Id`
  phải ghi rõ: **`Id` chính là tên file `<Id>.json` trong `Server/data/`**.
- `"scenario"` cho `ScenarioDto` (`Server/ScenarioLoader.cs`) — `Offense`/`Defense`/
  `OffenseReserve`/`DefenseReserve` là `Nested` → `"general"`.

`Terrain` dùng đúng 6 giá trị của enum `Terrain` trong `Assets/Ctxd/Battle/Sim/Enums.cs`.
Trong mô tả `EnableCityTower` ghi rõ **chỉ có tác dụng khi `Terrain` = `City`**.

- [ ] **Bước 4: Chạy test**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL. Đến đây bảng mô tả đã phủ **toàn bộ bề mặt config**.

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Config/SchemaStage.cs Tests/CtxdSim.Tests/ConfigSchemaTests.cs
git commit -m "feat(config): bảng mô tả màn chơi + kịch bản — bảng mô tả nay phủ hết bề mặt config"
```

---

### Task 6: Mô hình lỗi + gợi ý "ý bạn là…"

**Files:**
- Create: `Assets/Ctxd/Config/ConfigIssue.cs`
- Test: `Tests/CtxdSim.Tests/ConfigValidatorTests.cs`

**Interfaces:**
- Produces: `Ctxd.Config.IssueLevel` (enum `Error`, `Warning`), `Ctxd.Config.ConfigIssue`
  (fields `Level, File, Path, Message, Suggestion`),
  `Ctxd.Config.Suggest.Closest(string typo, IEnumerable<string> candidates)` → `string` (null nếu
  không có ứng viên nào đủ gần)

- [ ] **Bước 1: Viết test thất bại**

Tạo `Tests/CtxdSim.Tests/ConfigValidatorTests.cs`:

```csharp
using System.Collections.Generic;
using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>Bộ soát lỗi — liều thuốc cho căn bệnh fallback im lặng của ScenarioLoader.</summary>
    public class ConfigValidatorTests
    {
        [Fact]
        public void Goi_Y_Bat_Duoc_Loi_Go_Sai_Gan_Giong()
        {
            var troops = new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" };
            Assert.Equal("ThuongBinh", Suggest.Closest("ThuongBin", troops));
            Assert.Equal("ThuongBinh", Suggest.Closest("thuongbinh", troops));
            Assert.Equal("CungBinh", Suggest.Closest("CungBjnh", troops));
        }

        [Fact]
        public void Goi_Y_Im_Lang_Khi_Go_Qua_Xa()
        {
            var troops = new[] { "KyBinh", "ThuongBinh" };
            Assert.Null(Suggest.Closest("con voi bay", troops));
            Assert.Null(Suggest.Closest("", troops));
            Assert.Null(Suggest.Closest("KyBinh", new string[0]));
        }

        [Fact]
        public void BoBinh_Duoc_Goi_Y_Thanh_ThuongBinh()
        {
            // Bẫy kinh điển của dự án: TroopType KHÔNG có BoBinh.
            var troops = new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" };
            Assert.Equal("ThuongBinh", Suggest.Closest("BoBinh", troops));
        }
    }
}
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~ConfigValidatorTests`
Kỳ vọng: LỖI BIÊN DỊCH — `Suggest` chưa tồn tại.

- [ ] **Bước 3: Viết mô hình + gợi ý**

Tạo `Assets/Ctxd/Config/ConfigIssue.cs`:

```csharp
using System;
using System.Collections.Generic;

namespace Ctxd.Config
{
    public enum IssueLevel { Error, Warning }

    /// <summary>Một phát hiện của bộ soát lỗi. <see cref="Path"/> đủ để tool nhảy tới đúng chỗ sai.</summary>
    public sealed class ConfigIssue
    {
        public IssueLevel Level;
        /// <summary>File chứa lỗi, vd "roster.json".</summary>
        public string File = "";
        /// <summary>Đường dẫn trong file, vd "Generals[0].Troop".</summary>
        public string Path = "";
        public string Message = "";
        /// <summary>Gợi ý sửa, vd "ý bạn là ThuongBinh?". Rỗng nếu không đoán được.</summary>
        public string Suggestion = "";

        public override string ToString()
            => $"[{(Level == IssueLevel.Error ? "LỖI" : "cảnh báo")}] {File}:{Path} — {Message}"
             + (string.IsNullOrEmpty(Suggestion) ? "" : $" ({Suggestion})");
    }

    /// <summary>
    /// Đoán ý người gõ sai. Đây là thứ cứu người được bàn giao khỏi ngồi mò hàng giờ:
    /// server hiện nay im lặng nuốt enum sai, còn ở đây ta nói thẳng "ý bạn là X phải không".
    /// </summary>
    public static class Suggest
    {
        /// <summary>Ứng viên gần nhất, hoặc null nếu không cái nào đủ gần.
        /// Ngưỡng: khoảng cách ≤ 1/3 độ dài ứng viên — đủ rộng để bắt lỗi gõ, đủ hẹp để không đoán bừa.</summary>
        public static string Closest(string typo, IEnumerable<string> candidates)
        {
            if (string.IsNullOrEmpty(typo) || candidates == null) return null;
            string best = null; int bestD = int.MaxValue;
            foreach (var c in candidates)
            {
                if (string.IsNullOrEmpty(c)) continue;
                int d = Distance(typo.ToLowerInvariant(), c.ToLowerInvariant());
                if (d < bestD) { bestD = d; best = c; }
            }
            if (best == null) return null;
            int limit = Math.Max(1, best.Length / 3);
            return bestD <= limit ? best : null;
        }

        /// <summary>Khoảng cách chỉnh sửa Levenshtein — hai hàng đệm, không dựng cả ma trận.</summary>
        private static int Distance(string a, string b)
        {
            if (a == b) return 0;
            if (a.Length == 0) return b.Length;
            if (b.Length == 0) return a.Length;

            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;

            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                var t = prev; prev = cur; cur = t;
            }
            return prev[b.Length];
        }
    }
}
```

- [ ] **Bước 4: Chạy test**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL. **Nếu test `BoBinh_Duoc_Goi_Y_Thanh_ThuongBinh` ĐỎ** thì nới ngưỡng trong
`Closest` (vd `best.Length / 2`) cho tới khi nó xanh mà `Goi_Y_Im_Lang_Khi_Go_Qua_Xa` vẫn xanh —
hai test đó là hai đầu của cùng một cái cân.

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Config/ConfigIssue.cs Tests/CtxdSim.Tests/ConfigValidatorTests.cs
git commit -m "feat(config): mô hình lỗi + gợi ý 'ý bạn là…' bằng khoảng cách chỉnh sửa"
```

---

### Task 7: Bộ soát lỗi

**Files:**
- Create: `Assets/Ctxd/Config/ConfigValidator.cs`
- Test: `Tests/CtxdSim.Tests/ConfigValidatorTests.cs`

**Interfaces:**
- Consumes: `ConfigSchema`, `ConfigIssue`, `Suggest` (Task 1-6); các DTO trong `Ctxd.Server`
- Produces: `Ctxd.Config.ValidationInput` (fields `Roster`, `Formations`, `Stages`, `Scenarios`,
  `KnownVisualIds`, `KnownStageFiles`), `Ctxd.Config.ConfigValidator.Validate(ValidationInput)`
  → `List<ConfigIssue>`

**Quyết định thiết kế:** bộ soát lỗi **không tự đọc đĩa và không đụng Unity**. Mọi thứ nó cần
được tiêm qua `ValidationInput`. Nhờ vậy test chạy tất định, và phần chỉ Unity biết (danh sách
ngoại hình có thật) do tab Editor cung cấp ở đợt sau.

- [ ] **Bước 1: Viết test thất bại**

Thêm vào `ConfigValidatorTests.cs`:

```csharp
        static ValidationInput Input()
        {
            var lib = new Ctxd.Server.FormationLibraryDto();
            var f = new Ctxd.Server.FormationDto { Id = "muiten", Name = "Mũi Tên" };
            f.Cells.Add(new Ctxd.Server.FormationCellDto { X = 0f, Y = 0f, Row = 0 });
            lib.Formations.Add(f);

            return new ValidationInput
            {
                Formations = lib,
                Roster = new List<Ctxd.Server.GeneralDto>(),
                Stages = new List<Ctxd.Battle.Sim.Net.StageInfo>(),
                Scenarios = new Dictionary<string, Ctxd.Server.ScenarioDto>(),
                KnownVisualIds = new HashSet<string> { "10", "43", "102" },
                KnownStageFiles = new HashSet<string> { "stage_khanhvang" },
            };
        }

        [Fact]
        public void Bat_Duoc_Binh_Chung_Go_Sai_Va_Goi_Y_Dung()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto { Id = "x", Troop = "BoBinh", TroopCapacity = 9000 });

            var issues = ConfigValidator.Validate(input);

            var hit = issues.Find(i => i.Path.Contains("Troop") && i.Level == IssueLevel.Error);
            Assert.NotNull(hit);
            Assert.Contains("ThuongBinh", hit.Suggestion);
        }

        [Fact]
        public void Bat_Duoc_Tham_Chieu_Doi_Hinh_Hong()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto { Id = "x", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "khongcothat" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.Contains("FormationId"));
        }

        [Fact]
        public void Bat_Duoc_Ngoai_Hinh_Khong_Co_Trong_Kho()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto { Id = "x", Troop = "KyBinh", TroopCapacity = 9000, VisualId = "999" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Path.Contains("VisualId"));
        }

        [Fact]
        public void Canh_Bao_Khi_Khai_Ca_FormationId_Lan_Deputy()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto
            {
                Id = "x", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "muiten",
                Deputy = new Ctxd.Server.GeneralDto { Id = "pho", Troop = "ThuongBinh", TroopCapacity = 4000 },
            });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Message.Contains("Deputy"));
        }

        [Fact]
        public void Canh_Bao_Khi_Khai_Ca_FormationId_Lan_RowShape()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto
            { Id = "x", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "muiten", RowShape = "CanhCung" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Message.Contains("RowShape"));
        }

        [Fact]
        public void Bat_Duoc_Doi_Hinh_Khong_Co_O_Nao()
        {
            var input = Input();
            input.Formations.Formations.Add(new Ctxd.Server.FormationDto { Id = "rong", Name = "Rỗng" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.Contains("rong"));
        }

        [Fact]
        public void Bat_Duoc_Id_Doi_Hinh_Trung_Nhau()
        {
            var input = Input();
            var dup = new Ctxd.Server.FormationDto { Id = "muiten", Name = "Trùng" };
            dup.Cells.Add(new Ctxd.Server.FormationCellDto());
            input.Formations.Formations.Add(dup);

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Message.Contains("trùng"));
        }

        [Fact]
        public void Bat_Duoc_Man_Choi_Thieu_File()
        {
            var input = Input();
            input.Stages.Add(new Ctxd.Battle.Sim.Net.StageInfo { Id = "stage_khongcothat", Name = "Màn ma" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Message.Contains("stage_khongcothat"));
        }

        [Fact]
        public void Du_Lieu_Sach_Thi_KHONG_Bao_Gi_Ca()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto
            { Id = "ok", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "muiten", VisualId = "43" });
            input.Stages.Add(new Ctxd.Battle.Sim.Net.StageInfo { Id = "stage_khanhvang", Name = "Khăn Vàng" });

            var issues = ConfigValidator.Validate(input);

            Assert.Empty(issues);
        }
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~ConfigValidatorTests`
Kỳ vọng: LỖI BIÊN DỊCH — `ValidationInput`/`ConfigValidator` chưa có.

- [ ] **Bước 3: Viết bộ soát lỗi**

Tạo `Assets/Ctxd/Config/ConfigValidator.cs`. Yêu cầu hành vi:

1. **Enum sai** — với mọi trường `FieldKind.Enum` trong bảng mô tả, nếu giá trị khai không nằm
   trong `Allowed` (so không phân biệt hoa thường) → `Error`, kèm `Suggestion` từ
   `Suggest.Closest`. Áp cho: `GeneralDto.Troop`, `GeneralDto.RowShape`, `FormationCellDto.Troop`,
   `TacticDto.Kind`, `RuleStepDto.*`, `ScenarioDto.Terrain`.
2. **Tham chiếu hỏng** — `GeneralDto.FormationId` không có trong `Formations` → `Error` + gợi ý.
3. **Ngoại hình thiếu** — mọi trường `FieldKind.ArtId` (`VisualId`, `LowHpVisualId`,
   `LastRowMiddleVisualId`, và `VisualId` của ô) có giá trị nhưng không nằm trong
   `KnownVisualIds` → `Error` + gợi ý. **Bỏ qua kiểm này khi `KnownVisualIds` là null** (nơi gọi
   không cung cấp được danh sách, vd chạy ngoài Unity).
4. **Khai thừa** — khai `FormationId` cùng lúc với `RowShape`/`RowShapes`/`Formation` → `Warning`
   ("đội hình thư viện thắng, các trường kia bị bỏ qua"). Khai `FormationId` cùng `Deputy` →
   `Warning` ("phó tướng sẽ bị bỏ qua").
5. **Đội hình rỗng** — `Cells` null hoặc rỗng → `Error` (server sẽ rơi về khối vuông).
6. **Id trùng / Id rỗng** trong `Formations` → `Error`.
7. **Màn chơi thiếu file** — `StageInfo.Id` không có trong `KnownStageFiles` → `Error`.
8. **Lệch cấu trúc** — `Formation` (đường cũ) khai N hàng nhưng `Rows` khác N → `Warning`.

Đệ quy vào `Deputy`, `Skill1`/`Skill2`, `Skill2Variants`, `Program`, và các tướng trong
`Scenarios`. `Path` phải đủ để nhảy tới chỗ sai, vd `Generals[3].Skill2.Program[0].Scope`.

**Sạch thì trả về danh sách RỖNG** — test cuối khoá điều này, đừng trả cảnh báo vu vơ.

- [ ] **Bước 4: Chạy test**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj`
Kỳ vọng: 0 FAIL.

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Config/ConfigValidator.cs Tests/CtxdSim.Tests/ConfigValidatorTests.cs
git commit -m "feat(config): bộ soát lỗi — 8 loại phát hiện, gợi ý sửa, dữ liệu sạch thì im lặng"
```

---

### Task 8: Sinh tài liệu tra cứu

**Files:**
- Create: `Assets/Ctxd/Config/ConfigDocGen.cs`
- Create: `docs/config-reference.md` (do lệnh sinh ra)
- Modify: `Server/Program.cs` (thêm chế độ `gendocs`)
- Test: `Tests/CtxdSim.Tests/ConfigSchemaTests.cs`

**Interfaces:**
- Produces: `Ctxd.Config.ConfigDocGen.ToMarkdown()` → `string`

- [ ] **Bước 1: Viết test thất bại**

```csharp
        [Fact]
        public void Tai_Lieu_Sinh_Ra_Co_Du_Moi_Bang_Va_Moi_Truong()
        {
            var md = ConfigDocGen.ToMarkdown();

            Assert.False(string.IsNullOrWhiteSpace(md));
            foreach (var t in ConfigSchema.All)
            {
                Assert.Contains(t.Name, md);
                foreach (var f in t.Fields)
                    Assert.Contains("`" + f.Name + "`", md);
            }
        }

        [Fact]
        public void Tai_Lieu_Liet_Ke_Gia_Tri_Hop_Le_Cua_Enum()
        {
            var md = ConfigDocGen.ToMarkdown();
            Assert.Contains("ThuongBinh", md);
            Assert.Contains("CanhCung", md);
            Assert.Contains("EnemyActive", md);
        }
```

- [ ] **Bước 2: Chạy test để chắc chắn nó ĐỎ**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj --filter FullyQualifiedName~Tai_Lieu`
Kỳ vọng: LỖI BIÊN DỊCH — `ConfigDocGen` chưa có.

- [ ] **Bước 3: Viết bộ sinh tài liệu**

Tạo `Assets/Ctxd/Config/ConfigDocGen.cs` — duyệt `ConfigSchema.All`, mỗi bảng một mục `##` với
bảng markdown 5 cột: `Trường | Kiểu | Mặc định | Giá trị hợp lệ | Ý nghĩa`. Kiểu hiển thị bằng
tiếng Việt (`Text`→"chữ", `Int`→"số nguyên", `Number`→"số", `Bool`→"đúng/sai", `Enum`→"chọn",
`Ref`→"trỏ tới", `ArtId`→"ngoại hình", `List`→"danh sách", `Nested`→"lồng"). Cột "Giá trị hợp lệ"
liệt kê `Allowed` dạng `` `A` · `B` ``, hoặc với `Ref` thì ghi "Id của <RefTarget>".

Đầu file ghi rõ **tài liệu này SINH TỰ ĐỘNG, đừng sửa tay** và nêu lệnh sinh lại.

Thêm chế độ vào `Server/Program.cs` — trong `switch (mode)`, thêm `case "gendocs": return GenDocs();`
và hàm ghi `ConfigDocGen.ToMarkdown()` ra `docs/config-reference.md` (đường dẫn tính từ
`ScenarioLoader.ResolveDataDir()` lùi hai cấp, hoặc tìm thư mục `docs` bằng cách đi ngược lên từ
`AppContext.BaseDirectory`). Cập nhật bình luận `<summary>` liệt kê mode ở đầu class.

- [ ] **Bước 4: Chạy test và sinh tài liệu thật**

Chạy: `dotnet test Tests/CtxdSim.Tests/CtxdSim.Tests.csproj` → 0 FAIL.
Chạy: `dotnet run --project Server/CtxdServer.csproj -c Release -- gendocs`
Kỳ vọng: in đường dẫn file đã ghi. **Dùng `-c Release`** (bản Debug có thể bị server đang chạy
khoá). **Không tắt tiến trình nào của người dùng.**

Mở `docs/config-reference.md` đọc bằng mắt: có đủ 8 bảng không, mô tả có đọc được không.

- [ ] **Bước 5: Commit**

```bash
git add Assets/Ctxd/Config/ConfigDocGen.cs Server/Program.cs docs/config-reference.md Tests/CtxdSim.Tests/ConfigSchemaTests.cs
git commit -m "feat(config): sinh docs/config-reference.md từ bảng mô tả + lệnh gendocs"
```

---

## Tự soát kế hoạch

**Phủ spec:** mục 6.2 (`ConfigSchema`) → Task 1-5; (`ConfigValidator`) → Task 6-7; mục 6.7
(soát lỗi) → Task 7; (xuất tài liệu) → Task 8.

**Chưa phủ (thuộc kế hoạch sau):** `ConfigDoc` (đọc/ghi JSON) — cố ý hoãn, vì
`FormationLoader.Load`/`ToJson` đã làm việc đó cho đội hình, và ba mảng còn lại sẽ dùng lại
khuôn đó ở kế hoạch EditorWindow. `ConfigField`/`ArtPicker`/4 tab → kế hoạch sau.

**Nhất quán kiểu:** `FieldSpec.Allowed` là `string[]`; `TypeSpec.Fields` là `List<FieldSpec>`;
`ConfigValidator.Validate` trả `List<ConfigIssue>`; `Suggest.Closest` trả `string` (null khi
không đoán được). `ValidationInput.KnownVisualIds`/`KnownStageFiles` là `HashSet<string>`, cho
phép null nghĩa là "bỏ qua kiểm này".
