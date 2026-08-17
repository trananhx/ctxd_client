using System.IO;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Gói / mở PHIÊN SỬA MÀN CHƠI. Thứ này chỉ chạy đúng vào lúc KHÔNG ai nhìn — Unity biên dịch lại
    /// script và vứt sạch đối tượng C# trong Editor — nên nếu nó hỏng thì hỏng trong im lặng, và cả
    /// một kịch bản trận vừa dựng biến mất không một lời.
    /// </summary>
    public class StageEditSessionTests
    {
        static StageEditModel MoThat()
        {
            string loi;
            var m = StageEditModel.Open(
                File.ReadAllText(Path.Combine(ScenarioLoader.ResolveDataDir(), "stages.json")), out loi);
            Assert.True(m != null, loi);
            return m;
        }

        // ---------- gói ----------

        /// <summary>Tài liệu SẠCH thì không gói: đọc lại từ đĩa ra đúng thế, mà gói thừa lại tạo cớ
        /// hỏi một câu xung đột hoàn toàn vô lý khi người dùng chẳng sửa gì.</summary>
        [Fact]
        public void Khong_Co_Gi_Chua_Luu_Thi_Khong_Goi()
        {
            Assert.Null(StageEditSession.Pack(null, "", "a", "b"));
            Assert.Null(StageEditSession.Pack(MoThat(), "", "a", "b"));
        }

        [Fact]
        public void Rac_Thi_Mo_Ra_Null_Chu_Khong_Nem()
        {
            Assert.Null(StageEditSession.Unpack(null));
            Assert.Null(StageEditSession.Unpack(""));
            Assert.Null(StageEditSession.Unpack("{ không phải json"));
            Assert.Null(StageEditSession.Unpack("{}"));            // không có Stages → vô dụng
        }

        // ---------- gói CẢ HAI FILE ----------

        /// <summary>Một màn nằm ở hai chỗ. Gói mỗi thẻ thì kịch bản bốc hơi, gói mỗi kịch bản thì cái
        /// thẻ vừa tạo bốc hơi — mà thẻ không có kịch bản đúng là cái bẫy tab này sinh ra để chặn.</summary>
        [Fact]
        public void Goi_Roi_Mo_Lai_Ra_DU_CA_HAI_FILE()
        {
            var m = MoThat();
            m.Selected = 1;
            m.MoKichBan("stage_quando.json", JObject.Parse("{ \"Terrain\": \"Pass\", \"Seed\": 7 }"), "");
            m.DangMo.Obj["Name"] = "Tên vừa gõ";
            m.DanhDauSuaThe();
            m.KichBan["Seed"] = 999;
            m.DanhDauSuaKichBan();

            var p = StageEditSession.Unpack(StageEditSession.Pack(m, "quan", "dauS", "dauK"));
            Assert.NotNull(p);

            var lai = p.DungLaiMoHinh();
            Assert.NotNull(lai);
            Assert.Equal("stage_quando", lai.DangMo.Id);
            Assert.Equal("Tên vừa gõ", (string)lai.DangMo.Obj["Name"]);
            Assert.Equal("stage_quando.json", lai.FileKichBan);
            Assert.Equal(999, (int)lai.KichBan["Seed"]);
            Assert.True(lai.BanThe);
            Assert.True(lai.BanKichBan);
            Assert.Equal("quan", p.Loc);
        }

        /// <summary>Màn VỪA TẠO chưa kịp Lưu: mất cờ "chưa có trên đĩa" là lần Lưu sau chỉ ghi thẻ
        /// màn, và cả trận đánh vừa dựng bốc hơi.</summary>
        [Fact]
        public void Man_Vua_Tao_Giu_Nguyen_Co_CHUA_CO_TREN_DIA()
        {
            var m = MoThat();
            string loi;
            int i = m.ThemMan("stage_moi", out loi);
            m.Selected = i;
            m.KichBan["Seed"] = 42;

            var lai = StageEditSession.Unpack(StageEditSession.Pack(m, "", "dauS", "")).DungLaiMoHinh();
            Assert.Equal("stage_moi", lai.DangMo.Id);
            Assert.True(lai.KichBanChuaCoTrenDia);
            Assert.Equal("stage_moi.json", lai.FileKichBan);
            Assert.Equal(42, (int)lai.KichBan["Seed"]);
            Assert.True(lai.Dirty);
        }

        /// <summary>Lúc gói KHÔNG mở được kịch bản nào (thiếu file / file hỏng) vẫn là ảnh chụp dùng
        /// được — thẻ màn vừa sửa vẫn phải sống.</summary>
        [Fact]
        public void Khong_Co_Kich_Ban_Van_Goi_Duoc_The_Man()
        {
            var m = MoThat();
            m.Selected = 0;
            m.DangMo.Obj["EnemyCount"] = 9;
            m.DanhDauSuaThe();

            var lai = StageEditSession.Unpack(StageEditSession.Pack(m, "", "dauS", "")).DungLaiMoHinh();
            Assert.NotNull(lai);
            Assert.Null(lai.KichBan);
            Assert.Equal(9, (int)lai.DangMo.Obj["EnemyCount"]);
            Assert.True(lai.BanThe);
        }

        /// <summary>Id vừa bị đổi dở thì tra theo Id trượt — phải rơi về CHỈ SỐ, không được vứt người
        /// dùng về màn đầu danh sách.</summary>
        [Fact]
        public void Doi_Id_Do_Dang_Van_Ve_Dung_Cho_Cu()
        {
            var m = MoThat();
            m.Selected = 2;
            m.DangMo.Obj["Id"] = "ten_moi_toanh";
            m.QuetLai();
            m.DanhDauSuaThe();

            var p = StageEditSession.Unpack(StageEditSession.Pack(m, "", "dauS", ""));
            p.ManId = "id_khong_con_nua";        // giả cảnh tra theo Id trượt
            Assert.Equal(2, p.DungLaiMoHinh().Selected);
        }

        // ---------- chốt chặn xung đột ----------

        [Fact]
        public void Dau_File_Doi_Thi_Bao_XUNG_DOT()
        {
            var m = MoThat();
            m.Selected = 0;
            m.MoKichBan("stage_khanhvang.json", new JObject(), "");
            m.DanhDauSuaThe();

            var p = StageEditSession.Unpack(StageEditSession.Pack(m, "", "dauS", "dauK"));
            Assert.False(p.FileDaDoiTuBenNgoai("dauS", "dauK"));
            Assert.True(p.FileDaDoiTuBenNgoai("KHAC", "dauK"));    // stages.json bị sửa
            Assert.True(p.FileDaDoiTuBenNgoai("dauS", "KHAC"));    // kịch bản bị sửa
        }

        /// <summary>Không mở kịch bản nào thì dấu của nó vô nghĩa — hỏi thừa một câu xung đột là người
        /// dùng bắt đầu bấm bừa cho xong.</summary>
        [Fact]
        public void Khong_Mo_Kich_Ban_Thi_Dau_Cua_No_Khong_Tinh()
        {
            var m = MoThat();
            m.Selected = 0;
            m.DanhDauSuaThe();

            var p = StageEditSession.Unpack(StageEditSession.Pack(m, "", "dauS", ""));
            Assert.False(p.FileDaDoiTuBenNgoai("dauS", "gì đó khác"));
        }

        /// <summary>Nửa dữ liệu hỏng thì thà KÊU còn hơn lặng lẽ khôi phục nửa vời — nơi gọi phải nói
        /// ra rằng bản sửa dở đã mất thật.</summary>
        [Fact]
        public void Kich_Ban_Hong_Trong_Khe_Phien_Thi_Tra_Null()
        {
            var m = MoThat();
            m.Selected = 0;
            m.MoKichBan("stage_khanhvang.json", new JObject(), "");
            m.DanhDauSuaKichBan();

            var p = StageEditSession.Unpack(StageEditSession.Pack(m, "", "dauS", "dauK"));
            p.KichBan = "{ hỏng";
            Assert.Null(p.DungLaiMoHinh());

            p.KichBan = "{}";
            p.Stages = "{ cũng hỏng";
            Assert.Null(p.DungLaiMoHinh());
        }
    }
}
