using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Mô hình sửa file TƯỚNG. Mọi luật của tab Tướng nằm ở đây (mảng nào chứa tướng, nhân bản thế
    /// nào, xoá cái nào) vì trong <c>OnGUI</c> thì chúng vĩnh viễn không test được — mà chúng đụng
    /// thẳng vào <c>roster.json</c>, file có nhiều dữ liệu hơn cả <c>formations.json</c>.
    /// </summary>
    public class RosterEditModelTests
    {
        sealed class TempDir : IDisposable
        {
            public readonly string Path;
            public TempDir()
            {
                Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                                              "ctxd_roster_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path);
            }
            public string File(string ten) => System.IO.Path.Combine(Path, ten);
            public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
        }

        static string DocThat(string ten)
            => File.ReadAllText(Path.Combine(ScenarioLoader.ResolveDataDir(), ten));

        static RosterEditModel MoThat(string ten)
        {
            string loi;
            var m = RosterEditModel.Open(ten, DocThat(ten), out loi);
            Assert.True(m != null, "không mở được " + ten + ": " + loi);
            return m;
        }

        // ---------- mảng chứa tướng ----------

        /// <summary>Tên các mảng tướng của file kịch bản lấy THẲNG từ bảng mô tả, nên khai thêm một
        /// danh sách tướng thứ năm vào bảng là tab tự biết — không phải sửa một dòng nào.</summary>
        [Fact]
        public void Mang_Chua_Tuong_Doc_Tu_Bang_Mo_Ta()
        {
            Assert.Equal(new[] { "Generals" }, RosterEditModel.TenCacMang("roster.json").ToArray());

            var cua_kich_ban = RosterEditModel.TenCacMang("stage_quando.json").ToArray();
            var trong_bang = ConfigSchema.Get("scenario").Fields
                .Where(f => f.Kind == FieldKind.Nested && f.IsList && f.RefTarget == "general")
                .Select(f => f.Name).ToArray();
            Assert.Equal(trong_bang, cua_kich_ban);
            Assert.Contains("Offense", cua_kich_ban);
            Assert.Contains("DefenseReserve", cua_kich_ban);
        }

        [Fact]
        public void Mo_Roster_THAT()
        {
            var m = MoThat("roster.json");
            Assert.Equal(8, m.Tuong.Count);
            Assert.Equal("Generals", m.Tuong[0].Mang);
            Assert.Equal("guanyu", m.Tuong[0].Id);
            Assert.Equal("Generals[0]", m.Tuong[0].Duong);
            Assert.Contains("Quan Vũ", m.Tuong[0].Nhan);
            Assert.False(m.Dirty);
        }

        /// <summary>File kịch bản có nhiều mảng: danh sách phẳng phải giữ ĐÚNG thứ tự mảng rồi tới
        /// thứ tự trong mảng — ở đó thứ tự chính là thứ tự ra trận.</summary>
        [Fact]
        public void Mo_File_Kich_Ban_THAT_Trai_Phang_Theo_Dung_Thu_Tu()
        {
            var m = MoThat("stage_khanhvang.json");
            Assert.Equal(4, m.Tuong.Count);
            Assert.Equal("Offense", m.Tuong[0].Mang);
            Assert.Equal("guanyu", m.Tuong[0].Id);
            Assert.Equal("Defense", m.Tuong[1].Mang);
            Assert.Equal("zhangjiao", m.Tuong[1].Id);
            Assert.Equal("Defense[2]", m.Tuong[3].Duong);
        }

        [Fact]
        public void Json_Hong_Thi_Tra_Null_Kem_Ly_Do_Chu_Khong_Nem()
        {
            string loi;
            Assert.Null(RosterEditModel.Open("roster.json", "{ \"Generals\": [", out loi));
            Assert.Contains("không phải JSON hợp lệ", loi);

            Assert.Null(RosterEditModel.Open("roster.json", "  ", out loi));
            Assert.NotEqual("", loi);
        }

        // ---------- nhân bản ----------

        /// <summary>
        /// Chép NÔNG là cái bẫy chính: hai tướng dùng chung cây chiến pháp thì sửa bản sao là bản gốc
        /// đổi theo, và người dùng chỉ phát hiện ra sau khi đã lưu đè.
        /// </summary>
        [Fact]
        public void Nhan_Ban_Chep_SAU_Va_Sinh_Id_Chua_Ai_Dung()
        {
            var m = MoThat("roster.json");
            string loi;
            int i = m.NhanBan(0, out loi);

            Assert.True(i > 0, loi);
            Assert.Equal(9, m.Tuong.Count);
            Assert.Equal(1, i);                                  // nằm NGAY SAU bản gốc
            Assert.Equal("guanyu_2", m.Tuong[1].Id);
            Assert.Equal("Quan Vũ (bản sao)", (string)m.Tuong[1].Obj["DisplayName"]);
            Assert.True(m.Dirty);

            // Sửa bản sao KHÔNG được đụng tới bản gốc — kể cả ở tầng lồng sâu nhất.
            m.Tuong[1].Obj["MainTactic"]["Power"] = 99;
            Assert.Equal(1.9, (double)m.Tuong[0].Obj["MainTactic"]["Power"]);
        }

        [Fact]
        public void Nhan_Ban_KHONG_Danh_Roi_Khoa_La()
        {
            var m = MoThat("roster.json");
            m.Tuong[0].Obj["ghiChuLa"] = "giữ tôi lại";

            string loi;
            int i = m.NhanBan(0, out loi);
            Assert.Equal("giữ tôi lại", (string)m.Tuong[i].Obj["ghiChuLa"]);
        }

        [Fact]
        public void Nhan_Ban_Lan_Hai_Dem_Tiep_Chu_Khong_De_Ra_Id_2_2()
        {
            var m = MoThat("roster.json");
            string loi;
            int a = m.NhanBan(0, out loi);
            int b = m.NhanBan(a, out loi);
            Assert.Equal("guanyu_2", m.Tuong[a].Id);
            Assert.Equal("guanyu_3", m.Tuong[b].Id);
        }

        // ---------- thêm ----------

        [Fact]
        public void Them_Moi_Chi_Dat_San_Id()
        {
            var m = MoThat("roster.json");
            string loi;
            int i = m.ThemMoi("Generals", "tuongmoi", out loi);

            Assert.True(i >= 0, loi);
            var g = m.Tuong[i].Obj;
            Assert.Single(g.Properties());               // chỉ Id — mọi trường khác để mặc định
            Assert.Equal("tuongmoi", (string)g["Id"]);
            Assert.True(m.Dirty);
        }

        /// <summary>Thêm tướng vào một mảng CHƯA CÓ trong file (dự bị của màn chưa ai khai) phải tạo
        /// ra mảng đó — không thì nút "+ Thêm" bấm mãi không ra gì.</summary>
        [Fact]
        public void Them_Vao_Mang_Chua_Ton_Tai_Thi_Tao_Mang()
        {
            var m = MoThat("stage_khanhvang.json");
            Assert.Null(m.Doc["OffenseReserve"]);

            string loi;
            int i = m.ThemMoi("OffenseReserve", "vienbinh", out loi);
            Assert.True(i >= 0, loi);
            Assert.NotNull(m.Doc["OffenseReserve"] as JArray);
            Assert.Equal("OffenseReserve", m.Tuong[i].Mang);
        }

        [Fact]
        public void Them_Vao_Mang_Khong_Phai_Cua_File_Nay_Thi_Tu_Choi()
        {
            var m = MoThat("roster.json");
            string loi;
            Assert.Equal(-1, m.ThemMoi("Offense", "x", out loi));
            Assert.Contains("Offense", loi);
            Assert.False(m.Dirty);                       // từ chối thì đừng bật cờ bẩn
        }

        // ---------- xoá ----------

        /// <summary>Xoá theo CHỖ ĐỨNG chứ không theo Id: file gõ tay có thể có hai Id trùng nhau, và
        /// lúc đó xoá theo Id là xoá nhầm cái người dùng không hề chọn.</summary>
        [Fact]
        public void Xoa_Theo_Cho_Dung_Chu_Khong_Theo_Id()
        {
            string loi;
            var m = RosterEditModel.Open("roster.json",
                "{ \"Generals\": [ { \"Id\": \"a\", \"DisplayName\": \"đầu\" }, "
              + "{ \"Id\": \"a\", \"DisplayName\": \"sau\" } ] }", out loi);

            Assert.True(m.Xoa(1, out loi), loi);
            Assert.Single(m.Tuong);
            Assert.Equal("đầu", (string)m.Tuong[0].Obj["DisplayName"]);
        }

        [Fact]
        public void Xoa_Xong_Doi_Sang_Cai_Ke_Ben_Chu_Khong_Vang_Ve_Cho_Trong()
        {
            var m = MoThat("roster.json");
            m.Selected = 7;                              // cái cuối cùng
            string loi;
            Assert.True(m.Xoa(7, out loi), loi);
            Assert.Equal(6, m.Selected);
            Assert.Equal(7, m.Tuong.Count);
        }

        [Fact]
        public void Xoa_Het_Thi_Khong_Con_Ai_Dang_Mo()
        {
            string loi;
            var m = RosterEditModel.Open("roster.json", "{ \"Generals\": [ { \"Id\": \"a\" } ] }", out loi);
            m.Selected = 0;
            Assert.True(m.Xoa(0, out loi), loi);
            Assert.Equal(-1, m.Selected);
            Assert.Null(m.DangMo);
        }

        // ---------- đổi thứ tự ----------

        /// <summary>Bấm "▲" ba lần liên tiếp phải dời ĐÚNG MỘT tướng lên ba bậc, không phải dời ba
        /// tướng khác nhau lên một bậc — nên ô đang chọn phải bám theo tướng, không bám theo chỗ.</summary>
        [Fact]
        public void Doi_Cho_Thi_O_Dang_Chon_Bam_Theo_TUONG()
        {
            var m = MoThat("roster.json");
            m.Selected = 3;
            string id = m.Tuong[3].Id;

            string loi;
            Assert.True(m.DoiCho(3, -1, out loi), loi);
            Assert.Equal(2, m.Selected);
            Assert.Equal(id, m.Tuong[2].Id);

            Assert.True(m.DoiCho(m.Selected, -1, out loi), loi);
            Assert.Equal(1, m.Selected);
            Assert.Equal(id, m.Tuong[1].Id);
        }

        [Fact]
        public void Doi_Cho_Ra_Ngoai_Mang_Thi_Tu_Choi_Kem_Ly_Do()
        {
            var m = MoThat("roster.json");
            string loi;
            Assert.False(m.DoiCho(0, -1, out loi));
            Assert.NotEqual("", loi);
            Assert.False(m.Dirty);
        }

        // ---------- cờ bẩn ----------

        [Fact]
        public void Co_Ban_Bat_Khi_Sua_Va_Tat_Khi_Luu()
        {
            var m = MoThat("roster.json");
            Assert.False(m.Dirty);

            m.DanhDauSua();
            Assert.True(m.Dirty);

            m.MarkSaved();
            Assert.False(m.Dirty);

            string loi;
            m.NhanBan(0, out loi);
            Assert.True(m.Dirty);
        }

        // ---------- tra cứu ----------

        [Fact]
        public void Tra_Theo_Duong_Cua_Bo_Soat_Loi()
        {
            var m = MoThat("roster.json");
            Assert.Equal(2, m.ChiSoTheoDuong("Generals[2].MainTactic.Power"));
            Assert.Equal(0, m.ChiSoTheoDuong("Generals[0]"));
            Assert.Equal(-1, m.ChiSoTheoDuong("Formations[0].Cells[1]"));
            Assert.Equal(-1, m.ChiSoTheoDuong(""));

            var s = MoThat("stage_khanhvang.json");
            Assert.Equal(2, s.ChiSoTheoDuong("Defense[1].MainTactic.Power"));
        }

        [Fact]
        public void Loc_Theo_Id_Va_Ten_Hien_Thi()
        {
            var m = MoThat("roster.json");
            Assert.Equal(8, m.Loc("").Count);
            Assert.Equal(8, m.Loc(null).Count);
            Assert.Single(m.Loc("guanyu"));
            Assert.Single(m.Loc("GUANYU"));                     // không phân biệt hoa thường
            Assert.Single(m.Loc("Quan Vũ"));                    // và lọc được cả theo tên tiếng Việt
            Assert.Empty(m.Loc("khong-he-co"));
        }

        // ---------- vòng tròn kín ----------

        /// <summary>Mở → sửa → kết xuất → nạp lại phải ra ĐÚNG dữ liệu đó. Đây là vòng mà một lần
        /// bấm Lưu đi qua, nên rơi mất gì ở đây là rơi mất trên đĩa.</summary>
        [Fact]
        public void Vong_Tron_Mo_Sua_Ket_Xuat_Nap_Lai_Tren_ROSTER_THAT()
        {
            var m = MoThat("roster.json");
            string loi;
            m.NhanBan(0, out loi);
            m.Tuong[1].Obj["NormalAtk"] = 777;

            var lai = RosterEditModel.Open("roster.json", m.ToJson(), out loi);
            Assert.True(lai != null, loi);
            Assert.Equal(9, lai.Tuong.Count);
            Assert.Equal("guanyu_2", lai.Tuong[1].Id);
            Assert.Equal(777L, (long)lai.Tuong[1].Obj["NormalAtk"]);
            Assert.True(JToken.DeepEquals(m.Doc, lai.Doc), "kết xuất rồi nạp lại KHÔNG ra cùng dữ liệu");
        }

        /// <summary>Đi đúng đường mà nút Lưu đi: qua <see cref="ConfigDocStore.WriteJObject"/>, ra
        /// đĩa thật (thư mục TẠM — tuyệt đối không đụng Server/data), rồi đọc lại.</summary>
        [Fact]
        public void Luu_That_Roi_Doc_Lai_Ra_Dung_Du_Lieu()
        {
            using (var t = new TempDir())
            {
                File.WriteAllText(t.File("roster.json"), DocThat("roster.json"));
                var m = MoThat("roster.json");
                string loi;
                m.ThemMoi("Generals", "tuongmoi", out loi);

                Assert.True(ConfigDocStore.WriteJObject(t.Path, "roster.json", m.Doc, out loi), loi);
                Assert.True(File.Exists(t.File("roster.json.bak")), "phải để lại một đường lùi");

                var lai = RosterEditModel.Open("roster.json", ConfigDocStore.Read(t.Path, "roster.json"), out loi);
                Assert.True(lai != null, loi);
                Assert.Equal(9, lai.Tuong.Count);
                Assert.Equal("tuongmoi", lai.Tuong[8].Id);
            }
        }

        // ---------- file nào CÓ tướng ----------

        /// <summary>Dò bằng BẢNG MÔ TẢ chứ không đoán theo tên file — đặt tên file kiểu gì là quyền
        /// của chủ dự án. Hai tab hỏi cùng hàm này (tab Tướng chọn file nguồn, tab FX chọn chỗ gán mã
        /// hình); hai bản dò lệch nhau thì một tab sửa được cái tab kia không thấy.</summary>
        [Fact]
        public void File_Co_Tuong_Do_Theo_Bang_Mo_Ta_Va_Xep_Roster_Len_Dau()
        {
            var kho = new System.Collections.Generic.Dictionary<string, JObject>
            {
                { "zz_stage.json", JObject.Parse("{ \"Offense\": [], \"Defense\": [] }") },
                { "formations.json", JObject.Parse("{ \"Formations\": [] }") },   // không có tướng
                { "aa_stage.json", JObject.Parse("{ \"DefenseReserve\": [] }") },
                { "roster.json", JObject.Parse("{ \"Generals\": [] }") },
                { "stages.json", JObject.Parse("{ \"Stages\": [] }") },           // không có tướng
            };

            Assert.Equal(new[] { "roster.json", "aa_stage.json", "zz_stage.json" },
                         RosterEditModel.FileCoTuong(kho).ToArray());
            Assert.Empty(RosterEditModel.FileCoTuong(null));
        }

        /// <summary>Tra khoá KHÔNG phân biệt hoa thường, đúng cách Newtonsoft nạp vào DTO: file gõ
        /// "offense" thường vẫn chạy được trong game, nên tool cũng phải thấy nó.</summary>
        [Fact]
        public void File_Co_Tuong_Khong_Phan_Biet_Hoa_Thuong()
        {
            var kho = new System.Collections.Generic.Dictionary<string, JObject>
            {
                { "x_stage.json", JObject.Parse("{ \"offense\": [] }") },
            };
            Assert.Equal(new[] { "x_stage.json" }, RosterEditModel.FileCoTuong(kho).ToArray());
        }

        /// <summary>Danh sách file thật trong Server/data phải khớp thứ tự và nội dung mong đợi —
        /// chốt canh cho lúc ai đó thêm/bớt một file kịch bản.</summary>
        [Fact]
        public void File_Co_Tuong_Tren_Du_Lieu_That()
        {
            System.Collections.Generic.List<string> hong;
            var ds = RosterEditModel.FileCoTuong(
                ConfigDocStore.DocMoiFileJson(ScenarioLoader.ResolveDataDir(), out hong));

            Assert.Equal("roster.json", ds[0]);
            Assert.Contains("stage_quando.json", ds);
            Assert.DoesNotContain("stages.json", ds);
            Assert.DoesNotContain(FormationLoader.FileName, ds);
        }
    }
}
