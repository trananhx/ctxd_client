using System.IO;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Gói / mở PHIÊN SỬA TƯỚNG. Thứ này chỉ chạy đúng vào lúc KHÔNG ai nhìn — Unity biên dịch lại
    /// script và vứt sạch đối tượng C# trong Editor — nên nếu nó hỏng thì hỏng trong im lặng, và
    /// hai mươi phút cân chỉnh chỉ số biến mất không một lời.
    /// </summary>
    public class RosterEditSessionTests
    {
        static string DocThat(string ten)
            => File.ReadAllText(Path.Combine(ScenarioLoader.ResolveDataDir(), ten));

        static RosterEditModel MoThat(string ten)
        {
            string loi;
            var m = RosterEditModel.Open(ten, DocThat(ten), out loi);
            Assert.True(m != null, loi);
            return m;
        }

        // ---------- gói ----------

        /// <summary>Tài liệu SẠCH thì không gói: đọc lại từ đĩa ra đúng thế, mà gói thừa lại tạo cớ
        /// hỏi một câu xung đột hoàn toàn vô lý khi người dùng chẳng sửa gì.</summary>
        [Fact]
        public void Khong_Co_Gi_Chua_Luu_Thi_Khong_Goi()
        {
            Assert.Null(RosterEditSession.Pack(null, "", "dau"));
            Assert.Null(RosterEditSession.Pack(MoThat("roster.json"), "", "dau"));
        }

        [Fact]
        public void Goi_Roi_Mo_Lai_Ra_Dung_Moi_Thu()
        {
            var m = MoThat("roster.json");
            string loi;
            m.NhanBan(0, out loi);
            m.Selected = 1;

            string goi = RosterEditSession.Pack(m, "quan", "dau-luc-nap");
            Assert.NotNull(goi);

            var p = RosterEditSession.Unpack(goi);
            Assert.NotNull(p);
            Assert.Equal("roster.json", p.File);
            Assert.Equal("guanyu_2", p.TuongId);
            Assert.Equal(1, p.ChiSo);
            Assert.True(p.Dirty);
            Assert.Equal("quan", p.Loc);
            Assert.Equal("dau-luc-nap", p.DauFile);
        }

        /// <summary>Dựng lại mô hình phải giữ NGUYÊN trạng thái chưa lưu: mô hình mới tinh luôn tưởng
        /// mình sạch, và nút Lưu xám là người dùng đóng cửa sổ mà tưởng đã lưu xong.</summary>
        [Fact]
        public void Dung_Lai_Giu_Nguyen_Noi_Dung_Va_Co_CHUA_LUU()
        {
            var m = MoThat("roster.json");
            string loi;
            m.NhanBan(0, out loi);
            m.Tuong[1].Obj["NormalAtk"] = 777;
            m.Selected = 1;

            var p = RosterEditSession.Unpack(RosterEditSession.Pack(m, "", "dau"));
            var lai = p.DungLaiMoHinh();

            Assert.NotNull(lai);
            Assert.True(lai.Dirty);
            Assert.Equal(9, lai.Tuong.Count);
            Assert.Equal(1, lai.Selected);
            Assert.Equal("guanyu_2", lai.Tuong[1].Id);
            Assert.Equal(777L, (long)lai.Tuong[1].Obj["NormalAtk"]);
            Assert.True(JToken.DeepEquals(m.Doc, lai.Doc));
        }

        /// <summary>Gói CẢ TÀI LIỆU chứ không chỉ tướng đang mở: sửa tướng A, chuyển sang B, rồi
        /// Unity biên dịch lại — gói một tướng thì A bốc hơi không một lời nào.</summary>
        [Fact]
        public void Sua_Tuong_Nay_Roi_Chuyen_Sang_Tuong_Khac_Van_Giu_Duoc_CA_HAI()
        {
            var m = MoThat("roster.json");
            m.Tuong[0].Obj["NormalAtk"] = 111;
            m.Tuong[5].Obj["NormalAtk"] = 222;
            m.DanhDauSua();
            m.Selected = 5;

            var lai = RosterEditSession.Unpack(RosterEditSession.Pack(m, "", "dau")).DungLaiMoHinh();
            Assert.Equal(111L, (long)lai.Tuong[0].Obj["NormalAtk"]);
            Assert.Equal(222L, (long)lai.Tuong[5].Obj["NormalAtk"]);
            Assert.Equal(5, lai.Selected);
        }

        /// <summary>Tra theo Id trước (bền khi danh sách bị xáo), rơi về chỉ số khi trượt — đó đúng
        /// là ca người dùng vừa gõ một Id mới rồi Unity biên dịch lại.</summary>
        [Fact]
        public void Tra_Theo_Id_Truoc_Roi_Moi_Roi_Ve_Chi_So()
        {
            var m = MoThat("roster.json");
            m.DanhDauSua();
            m.Selected = 3;
            string goi = RosterEditSession.Pack(m, "", "dau");

            var p = RosterEditSession.Unpack(goi);
            p.TuongId = "khong-he-co-tuong-nay";      // Id trượt → phải rơi về chỉ số
            Assert.Equal(3, p.DungLaiMoHinh().Selected);

            var q = RosterEditSession.Unpack(goi);
            q.ChiSo = 999;                            // chỉ số hỏng nhưng Id còn → vẫn tìm ra
            Assert.Equal(3, q.DungLaiMoHinh().Selected);
        }

        // ---------- (b) chốt chặn xung đột ----------

        [Fact]
        public void Dau_File_Doi_Nghia_La_Co_Nguoi_Sua_Tu_Ben_Ngoai()
        {
            var m = MoThat("roster.json");
            m.DanhDauSua();
            var p = RosterEditSession.Unpack(RosterEditSession.Pack(m, "", "638:2737"));

            Assert.False(p.FileDaDoiTuBenNgoai("638:2737"));
            Assert.True(p.FileDaDoiTuBenNgoai("639:2737"));
            Assert.True(p.FileDaDoiTuBenNgoai("638:2738"));
            Assert.True(p.FileDaDoiTuBenNgoai(""));         // file vừa bị xoá cũng là "đã đổi"
        }

        // ---------- không bao giờ ném ----------

        /// <summary>Mở phiên chạy trong <c>OnEnable</c> của cửa sổ. Ném ở đó là cửa sổ không mở lên
        /// được nữa, và người dùng mất luôn cả đường vào để sửa.</summary>
        [Fact]
        public void Mo_Chuoi_Rac_Tra_Null_Chu_Khong_Nem()
        {
            Assert.Null(RosterEditSession.Unpack(null));
            Assert.Null(RosterEditSession.Unpack(""));
            Assert.Null(RosterEditSession.Unpack("   "));
            Assert.Null(RosterEditSession.Unpack("không phải json"));
            Assert.Null(RosterEditSession.Unpack("{}"));                       // thiếu File và Doc
            Assert.Null(RosterEditSession.Unpack("{\"File\":\"roster.json\"}"));  // thiếu Doc
        }

        /// <summary>Chuỗi JSON bên trong hỏng thì <c>DungLaiMoHinh</c> trả null để nơi gọi KÊU TO —
        /// lúc đó bản sửa dở thật sự đã mất, và lặng lẽ hiện bản trên đĩa là nói dối.</summary>
        [Fact]
        public void Noi_Dung_Ben_Trong_Hong_Thi_Tra_Null_De_Noi_Goi_Con_Keu_Duoc()
        {
            var p = new RosterEditSession { File = "roster.json", Doc = "{ \"Generals\": [", Dirty = true };
            Assert.Null(p.DungLaiMoHinh());
        }
    }
}
