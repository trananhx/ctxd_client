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
            // TODO Task 2: đổi lại NotEmpty khi có bảng đầu tiên
            Assert.NotNull(ConfigSchema.All);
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
