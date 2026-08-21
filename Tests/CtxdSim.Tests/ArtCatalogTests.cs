using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Kho ứng viên cho các ô "chọn từ danh sách". Gom sai ở đây thì người dùng KHÔNG biết: họ chỉ
    /// thấy cái tên mình cần không có trong danh sách, rồi gõ tay ra một giá trị khác.
    /// </summary>
    public class ArtCatalogTests
    {
        static FieldSpec Truong(string loai, string ten) => ConfigSchema.Get(loai).Field(ten);

        [Fact]
        public void Kho_Rong_Van_Cho_Enum_Chon_Tu_Bang_Mo_Ta()
        {
            var f = Truong("general", "Troop");
            Assert.Equal(f.Allowed, ArtCatalog.Rong.UngVien(f).ToArray());

            // Nhưng Ref/ArtId thì rỗng — nơi gọi PHẢI rơi về ô gõ tay, không khoá người dùng lại.
            Assert.Empty(ArtCatalog.Rong.UngVien(Truong("general", "FormationId")));
            Assert.Empty(ArtCatalog.Rong.UngVien(Truong("general", "VisualId")));
        }

        [Fact]
        public void Gom_Id_Tu_Cac_File_Theo_Dung_Loai()
        {
            var cacFile = new Dictionary<string, JObject>
            {
                ["formations.json"] = JObject.Parse(
                    "{ \"Formations\": [ { \"Id\": \"canhcung\" }, { \"Id\": \"muiten\" } ] }"),
                ["roster.json"] = JObject.Parse(
                    "{ \"Generals\": [ { \"Id\": \"guanyu\", \"MainTactic\": { \"Id\": \"wushen\" } }, "
                  + "{ \"Id\": \"zhaoyun\", \"MainTactic\": { \"Id\": \"volley\" }, "
                  + "\"TacticVariants\": [ { \"Id\": \"wushen_nui\" } ] } ] }"),
                ["stages.json"] = JObject.Parse("{ \"Stages\": [ { \"Id\": \"stage_quando\" } ] }"),
            };

            var kho = new ArtCatalog().GomTuCacFile(cacFile);

            Assert.Equal(new[] { "canhcung", "muiten" }, kho.IdCua("formation").ToArray());
            Assert.Equal(new[] { "guanyu", "zhaoyun" }, kho.IdCua("general").ToArray());
            Assert.Equal(new[] { "stage_quando" }, kho.IdCua("stage").ToArray());
            // Chiến pháp khai LỒNG trong tướng, ở cả hai ô MainTactic / TacticVariants.
            Assert.Equal(new[] { "volley", "wushen", "wushen_nui" }, kho.IdCua("tactic").ToArray());
        }

        /// <summary>Danh sách nhảy thứ tự giữa hai lần mở cửa sổ thì người dùng bấm nhầm mục ngay
        /// bên cạnh mục mình định bấm — nên phải sắp xếp, và phải bỏ trùng.</summary>
        [Fact]
        public void Sap_Thu_Tu_Va_Bo_Trung_Khong_Phan_Biet_Hoa_Thuong()
        {
            var kho = new ArtCatalog().ThemMaNgoaiHinh(new[] { "102", "10", "  ", null, "2", "10", "  102  " });
            Assert.Equal(new[] { "10", "102", "2" }, kho.MaNgoaiHinh.ToArray());

            var k2 = new ArtCatalog().ThemId("general", new[] { "guanyu", "GuanYu" });
            Assert.Single(k2.IdCua("general"));
        }

        [Fact]
        public void Loai_Chua_Gom_Duoc_Thi_Tra_Danh_Sach_Rong_Chu_Khong_Nem()
        {
            var kho = new ArtCatalog();
            Assert.Empty(kho.IdCua("formation"));
            Assert.Empty(kho.IdCua(null));
            Assert.Empty(kho.UngVien(null));
            Assert.Empty(kho.GomTuCacFile(null).IdCua("general"));
        }

        /// <summary>File hỏng / thư mục sai KHÔNG được làm sập việc gom — cửa sổ Editor vẫn phải mở
        /// lên được để người dùng còn sửa lại đường dẫn.</summary>
        [Fact]
        public void Thu_Muc_Khong_Co_Thi_Ra_Kho_Rong()
        {
            var kho = ArtCatalog.Doc("D:/khong-he-co-thu-muc-nay-2026", new[] { "102" });
            Assert.Equal(new[] { "102" }, kho.MaNgoaiHinh.ToArray());
            Assert.Empty(kho.IdCua("general"));
        }

        // ---------- dữ liệu THẬT ----------

        /// <summary>Đọc đúng thư mục dữ liệu thật của dự án. Một bộ gom chỉ chạy trên dữ liệu bịa là
        /// bộ gom chưa ai dùng thử.</summary>
        [Fact]
        public void Doc_Thu_Muc_Du_Lieu_THAT()
        {
            var kho = ArtCatalog.Doc(ScenarioLoader.ResolveDataDir(), null);

            Assert.Contains("canhcung", kho.IdCua("formation"));
            Assert.Contains("guanyu", kho.IdCua("general"));
            Assert.Contains("wushen", kho.IdCua("tactic"));
            Assert.Contains("stage_khanhvang", kho.IdCua("stage"));

            // Tướng trong file KỊCH BẢN cũng phải gom được — chiến pháp của quân địch nằm ở đó.
            Assert.Contains("zhangjiao", kho.IdCua("general"));

            // Và ô nhập FormationId phải chào đúng danh sách đó.
            Assert.Contains("canhcung", kho.UngVien(Truong("general", "FormationId")));
        }
    }
}
