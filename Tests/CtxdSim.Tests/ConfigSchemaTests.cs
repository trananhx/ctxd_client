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
    }
}
