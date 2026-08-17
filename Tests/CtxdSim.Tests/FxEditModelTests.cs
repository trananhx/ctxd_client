using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>
    /// Tra cứu và GÁN mã ngoại hình — phần logic của tab FX. Người dùng sắp dựa vào con số "mã này
    /// đang được dùng ở N chỗ" để bấm gán đè lên dữ liệu thật, nên đếm sót một chỗ nghĩa là họ tưởng
    /// mã cũ không còn ai dùng.
    /// </summary>
    public class FxEditModelTests
    {
        static Dictionary<string, JObject> Kho(params (string ten, string json)[] file)
        {
            var ra = new Dictionary<string, JObject>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var f in file) ra[f.ten] = JObject.Parse(f.json);
            return ra;
        }

        // ---------- tên trường lấy từ BẢNG MÔ TẢ ----------

        /// <summary>Không một tên trường nào được gõ tay vào tab FX. Khai thêm một ô mã hình thứ tư
        /// vào bảng mô tả là cả tab tự biết — vừa tra được, vừa gán được.</summary>
        [Fact]
        public void Ten_Truong_Ma_Hinh_Doc_Tu_Bang_Mo_Ta()
        {
            var trong_bang = ConfigSchema.All
                .SelectMany(s => s.Fields)
                .Where(f => f.Kind == FieldKind.ArtId)
                .Select(f => f.Name)
                .Distinct(System.StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, System.StringComparer.OrdinalIgnoreCase)
                .ToArray();

            Assert.Equal(trong_bang, FxEditModel.TenTruongMaHinh().ToArray());
            Assert.Contains("VisualId", trong_bang);
            Assert.Contains("LowHpVisualId", trong_bang);
            Assert.Contains("LastRowMiddleVisualId", trong_bang);
        }

        /// <summary>Ba ô mã hình của TƯỚNG phải giữ nguyên THỨ TỰ KHAI trong bảng — thứ tự ấy là thứ
        /// tự người viết bảng sắp cho dễ đọc, không phải ngẫu nhiên.</summary>
        [Fact]
        public void Truong_Ma_Hinh_Cua_Mot_Loai_Giu_Thu_Tu_Khai()
        {
            var cua_tuong = FxEditModel.TruongMaHinhCua("general").Select(f => f.Name).ToArray();
            Assert.Equal(new[] { "VisualId", "LowHpVisualId", "LastRowMiddleVisualId" }, cua_tuong);

            Assert.Equal(new[] { "VisualId" }, FxEditModel.TruongMaHinhCua("cell").Select(f => f.Name));
            Assert.Empty(FxEditModel.TruongMaHinhCua("stage"));
            Assert.Empty(FxEditModel.TruongMaHinhCua("khong_co_loai_nay"));
        }

        // ---------- mã này đang dùng ở đâu ----------

        [Fact]
        public void Tim_Noi_Dung_Bat_Ca_Ba_O_Ma_Hinh()
        {
            var kho = Kho(("roster.json",
                "{ \"Generals\": [ { \"Id\": \"guanyu\", \"VisualId\": \"10\", \"LowHpVisualId\": \"33\" },"
              + "                  { \"Id\": \"zhangfei\", \"LastRowMiddleVisualId\": \"10\" } ] }"));

            var noi = FxEditModel.TimNoiDung(kho, "10");
            Assert.Equal(new[]
            {
                "roster.json:Generals[0](guanyu).VisualId",
                "roster.json:Generals[1](zhangfei).LastRowMiddleVisualId",
            }, noi.ToArray());

            Assert.Single(FxEditModel.TimNoiDung(kho, "33"));
            Assert.Empty(FxEditModel.TimNoiDung(kho, "999"));
        }

        /// <summary>Quét JSON THÔ nên bắt được cả chỗ LỒNG SÂU — ô của một đội hình, phó tướng của một
        /// tướng trong file kịch bản — mà không phải kể tên từng đường.</summary>
        [Fact]
        public void Tim_Noi_Dung_Bat_Ca_Cho_Long_Sau()
        {
            var kho = Kho(
                ("formations.json",
                 "{ \"Formations\": [ { \"Id\": \"muiten\", \"Cells\": [ { \"X\": 0, \"VisualId\": \"43\" } ] } ] }"),
                ("stage_quando.json",
                 "{ \"Defense\": [ { \"Id\": \"yuanshao\", \"Deputy\": { \"Id\": \"pho\", \"VisualId\": \"43\" } } ] }"));

            var noi = FxEditModel.TimNoiDung(kho, "43");
            Assert.Equal(new[]
            {
                "formations.json:Formations[0](muiten).Cells[0].VisualId",
                "stage_quando.json:Defense[0](yuanshao).Deputy(pho).VisualId",
            }, noi.ToArray());
        }

        /// <summary>Thứ tự ỔN ĐỊNH (file theo tên, trong file theo thứ tự khai): danh sách này đi
        /// thẳng lên màn hình, nhảy lung tung giữa hai lần bấm là mất tin cậy.</summary>
        [Fact]
        public void Thu_Tu_On_Dinh_Theo_Ten_File()
        {
            var kho = Kho(
                ("zz.json", "{ \"Generals\": [ { \"Id\": \"z\", \"VisualId\": \"2\" } ] }"),
                ("aa.json", "{ \"Generals\": [ { \"Id\": \"a\", \"VisualId\": \"2\" } ] }"));

            var noi = FxEditModel.TimNoiDung(kho, "2");
            Assert.StartsWith("aa.json:", noi[0]);
            Assert.StartsWith("zz.json:", noi[1]);
        }

        /// <summary>So mã KHÔNG phân biệt hoa thường — bộ soát lỗi tra kho art kiểu đó, nên bộ đếm
        /// phải hiểu giống hệt nó.</summary>
        [Fact]
        public void So_Ma_Khong_Phan_Biet_Hoa_Thuong()
        {
            var kho = Kho(("roster.json", "{ \"Generals\": [ { \"Id\": \"a\", \"VisualId\": \"Unit_A\" } ] }"));
            Assert.Single(FxEditModel.TimNoiDung(kho, "unit_a"));
        }

        [Fact]
        public void Kho_Rong_Hay_Ma_Rong_Thi_Tra_Danh_Sach_Rong()
        {
            Assert.Empty(FxEditModel.TimNoiDung(null, "10"));
            Assert.Empty(FxEditModel.TimNoiDung(new Dictionary<string, JObject>(), "10"));
            Assert.Empty(FxEditModel.TimNoiDung(Kho(("a.json", "{}")), ""));
            Assert.Empty(FxEditModel.DemNoiDung(null));
        }

        // ---------- đếm cả kho một lần ----------

        [Fact]
        public void Dem_Noi_Dung_Khop_Voi_Tung_Lan_Tim()
        {
            var kho = Kho(("roster.json",
                "{ \"Generals\": [ { \"Id\": \"a\", \"VisualId\": \"10\" },"
              + "                  { \"Id\": \"b\", \"VisualId\": \"10\", \"LowHpVisualId\": \"33\" } ] }"));

            var dem = FxEditModel.DemNoiDung(kho);
            Assert.Equal(2, dem["10"]);
            Assert.Equal(1, dem["33"]);
            Assert.False(dem.ContainsKey("999"));

            foreach (var cap in dem)
                Assert.Equal(cap.Value, FxEditModel.TimNoiDung(kho, cap.Key).Count);
        }

        /// <summary>Mã đang dùng mà kho art KHÔNG có: nếu tab FX không chào nó ra thì nó vô hình ở tab
        /// này, và người dùng đinh ninh mọi mã trong file đều có hình thật.</summary>
        [Fact]
        public void Ma_La_Dang_Dung_Hien_Ra_Duoc()
        {
            var kho = Kho(("roster.json",
                "{ \"Generals\": [ { \"Id\": \"a\", \"VisualId\": \"10\" },"
              + "                  { \"Id\": \"b\", \"VisualId\": \"khong_co_that\" } ] }"));

            var la = FxEditModel.MaLaDangDung(kho, new HashSet<string> { "10", "33" });
            Assert.Equal(new[] { "khong_co_that" }, la.ToArray());

            // null = CHƯA GOM ĐƯỢC kho art, không phải "kho rỗng" → không vu cho ai.
            Assert.Empty(FxEditModel.MaLaDangDung(kho, null));
        }

        // ---------- gán ----------

        [Fact]
        public void Gan_Ghi_Dung_O_Va_Bao_Co_Doi_Hay_Khong()
        {
            var g = JObject.Parse("{ \"Id\": \"guanyu\" }");
            var f = ConfigSchema.Get("general").Field("VisualId");
            string loi;

            Assert.True(FxEditModel.Gan(g, f, "10", out loi));
            Assert.Equal("", loi);
            Assert.Equal("10", (string)g["VisualId"]);

            // Gán lại đúng cái đang có: KHÔNG tính là đổi — cái chấm "● chưa lưu" mà sáng vô cớ thì
            // người dùng quen mắt và bỏ qua cả lần báo thật.
            Assert.False(FxEditModel.Gan(g, f, "10", out loi));
            Assert.Equal("", loi);
        }

        /// <summary>Mã rỗng = XOÁ khoá, đúng quy ước "bỏ trống = dùng mặc định" của cả bộ config —
        /// chứ không ghi vào file một chuỗi rỗng mà người đọc sau lại tưởng là cố ý.</summary>
        [Fact]
        public void Gan_Ma_Rong_Thi_Xoa_Han_Khoa()
        {
            var g = JObject.Parse("{ \"Id\": \"guanyu\", \"VisualId\": \"10\" }");
            var f = ConfigSchema.Get("general").Field("VisualId");
            string loi;

            Assert.True(FxEditModel.Gan(g, f, "", out loi));
            Assert.Null(g["VisualId"]);
            Assert.Equal("", loi);
        }

        /// <summary>Giữ nguyên CÁCH GÕ KHOÁ đang có trong file: file gõ "visualid" thường vẫn chạy
        /// được trong game, mà ghi thêm "VisualId" là file có HAI khoá cùng nghĩa và không ai đoán
        /// được cái nào thắng lúc nạp.</summary>
        [Fact]
        public void Gan_Giu_Nguyen_Cach_Go_Khoa_Dang_Co()
        {
            var g = JObject.Parse("{ \"Id\": \"guanyu\", \"visualid\": \"10\" }");
            string loi;
            FxEditModel.Gan(g, ConfigSchema.Get("general").Field("VisualId"), "33", out loi);

            Assert.Equal("33", (string)g["visualid"]);
            Assert.Null(g["VisualId"]);
        }

        [Fact]
        public void Gan_Vao_Truong_KHONG_PHAI_Ma_Hinh_Thi_Tu_Choi()
        {
            var g = new JObject();
            string loi;

            Assert.False(FxEditModel.Gan(g, ConfigSchema.Get("general").Field("Troop"), "10", out loi));
            Assert.Contains("không phải một ô mã hình", loi);
            Assert.Empty(g.Properties());

            Assert.False(FxEditModel.Gan(g, null, "10", out loi));
            Assert.NotEqual("", loi);

            Assert.False(FxEditModel.Gan(null, ConfigSchema.Get("general").Field("VisualId"), "10", out loi));
            Assert.NotEqual("", loi);
        }
    }
}
