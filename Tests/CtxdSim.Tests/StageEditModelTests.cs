using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Mô hình sửa MÀN CHƠI. Một màn nằm ở HAI file không tự đồng bộ với nhau, nên hai cái bẫy lớn
    /// nhất của cả bộ config sống ở đây: tạo thẻ màn mà quên file kịch bản, và đổi Id mà quên đổi tên
    /// file. Cả hai đều làm game lặng lẽ rơi về một trận mặc định dựng sẵn.
    /// </summary>
    public class StageEditModelTests
    {
        static string DocThat(string ten)
            => File.ReadAllText(Path.Combine(ScenarioLoader.ResolveDataDir(), ten));

        static StageEditModel MoThat()
        {
            string loi;
            var m = StageEditModel.Open(DocThat("stages.json"), out loi);
            Assert.True(m != null, "không mở được stages.json: " + loi);
            return m;
        }

        static StageEditModel MoGia(string json)
        {
            string loi;
            var m = StageEditModel.Open(json, out loi);
            Assert.True(m != null, loi);
            return m;
        }

        // ---------- mở ----------

        [Fact]
        public void Mo_File_That_Ra_Dung_So_Man()
        {
            var m = MoThat();
            var arr = (JArray)m.Doc["Stages"];
            Assert.Equal(arr.Count, m.Man.Count);
            Assert.Contains(m.Man, x => x.Id == "stage_quando");
            Assert.Equal("Stages[1](stage_quando)", m.Man[1].DuongCoId);
            Assert.Equal("stage_quando.json", m.Man[1].FileKichBan);
        }

        /// <summary>JSON hỏng thì KHÔNG mở ra một tài liệu rỗng: một lần Lưu như thế là xoá trắng
        /// danh sách màn của cả dự án.</summary>
        [Fact]
        public void Json_Hong_Thi_Tu_Choi_Kem_Ly_Do()
        {
            string loi;
            Assert.Null(StageEditModel.Open("{ hỏng", out loi));
            Assert.Contains("không phải JSON hợp lệ", loi);

            Assert.Null(StageEditModel.Open("", out loi));
            Assert.NotEqual("", loi);
        }

        // ---------- luật đặt Id ----------

        /// <summary>Id màn TRỞ THÀNH TÊN FILE, nên luật phải chặt hơn hẳn Id đội hình — nơi "mũitên"
        /// là hợp lệ.</summary>
        [Theory]
        [InlineData("stage_quando")]
        [InlineData("stage-quan-do")]
        [InlineData("Stage2")]
        [InlineData("a")]
        public void Id_Man_Dung_Luat_Thi_Nhan(string id)
        {
            string loi;
            Assert.True(StageEditModel.IdManHopLe(id, out loi), id + " → " + loi);
            Assert.Equal("", loi);
        }

        [Theory]
        [InlineData("", "để trống")]
        [InlineData("mũi tên", "không dùng được")]      // dấu tiếng Việt VÀ khoảng trắng
        [InlineData("stage quando", "không dùng được")]
        [InlineData("stage.quando", "không dùng được")]
        [InlineData("../etc", "không dùng được")]
        [InlineData("_stage", "bắt đầu")]
        [InlineData("-stage", "bắt đầu")]
        public void Id_Man_Sai_Luat_Thi_Tu_Choi_Kem_Ly_Do(string id, string manhCauLoi)
        {
            string loi;
            Assert.False(StageEditModel.IdManHopLe(id, out loi));
            Assert.Contains(manhCauLoi, loi);
        }

        /// <summary>Ba cái tên NGUY HIỂM NHẤT: Id thành tên file, nên "roster" nghĩa là kịch bản của
        /// màn đó ghi đè lên sổ tướng dùng chung.</summary>
        [Theory]
        [InlineData("roster")]
        [InlineData("formations")]
        [InlineData("stages")]
        public void Id_Man_Trung_Ba_File_Goc_Thi_Tu_Choi(string id)
        {
            string loi;
            Assert.False(StageEditModel.IdManHopLe(id, out loi));
            Assert.Contains("FILE GỐC", loi);
        }

        /// <summary>Tên thiết bị của Windows lọt qua mọi luật ký tự (đúng chữ cái, đúng đuôi .json) mà
        /// KHÔNG PHẢI FILE — lần ghi "thành công" nhưng trên đĩa không có gì. Bảng chặn ấy chỉ có một
        /// bản, ở kho ghi, và luật Id hỏi lại nó.</summary>
        [Theory]
        [InlineData("CON")]
        [InlineData("com1")]
        [InlineData("NUL")]
        public void Id_Man_Trung_Ten_Thiet_Bi_Windows_Thi_Tu_Choi(string id)
        {
            string loi;
            Assert.False(StageEditModel.IdManHopLe(id, out loi));
            Assert.Contains("không làm tên file được", loi);
        }

        [Fact]
        public void Id_Man_Qua_Dai_Thi_Tu_Choi()
        {
            string loi;
            Assert.True(StageEditModel.IdManHopLe(new string('a', StageEditModel.DaiIdToiDa), out loi));
            Assert.False(StageEditModel.IdManHopLe(new string('a', StageEditModel.DaiIdToiDa + 1), out loi));
            Assert.Contains("quá", loi);
        }

        [Fact]
        public void Ten_File_Va_Id_Doi_Qua_Lai_Duoc()
        {
            Assert.Equal("stage_quando.json", StageEditModel.TenFileCua("stage_quando"));
            Assert.Equal("stage_quando", StageEditModel.IdCuaFile("stage_quando.json"));
            Assert.Equal("stage_quando", StageEditModel.IdCuaFile("stage_quando"));   // không có đuôi
            Assert.Equal("", StageEditModel.IdCuaFile(null));
        }

        /// <summary>Làm sạch là nắn một GỢI Ý, không phải phép kiểm — phép kiểm thì TỪ CHỐI.
        /// <para>BỎ DẤU chứ không vứt thẳng chữ có dấu: vứt thẳng thì "Xích Bích" ra "XchBch", một cái
        /// tên không ai nhận ra và người dùng phải gõ lại từ đầu.</para></summary>
        [Fact]
        public void Lam_Sach_Id_Bo_Dau_Va_Khoang_Trang()
        {
            Assert.Equal("muiten", StageEditModel.LamSachId("mũi tên"));
            Assert.Equal("XichBich", StageEditModel.LamSachId("Xích Bích"));
            Assert.Equal("DaiChien", StageEditModel.LamSachId("Đại Chiến"));   // Đ không tự tách được
            Assert.Equal("stagequando", StageEditModel.LamSachId("stage.quando"));
            Assert.Equal("stage", StageEditModel.LamSachId("__stage"));        // gạch ở ĐẦU bị cắt
            Assert.Equal("", StageEditModel.LamSachId("...."));
            Assert.Equal(StageEditModel.DaiIdToiDa,
                         StageEditModel.LamSachId(new string('a', 200)).Length);
        }

        [Fact]
        public void Id_Chua_Dung_Dem_Tiep_Hau_To()
        {
            var m = MoThat();
            Assert.Equal("stage_quando_2", m.IdManChuaDung("stage_quando"));
            Assert.Equal("stage_moi", m.IdManChuaDung(null));         // gợi ý rỗng → mặc định
            Assert.Equal("muiten", m.IdManChuaDung("mũi tên"));       // nắn rồi mới đếm
        }

        // ---------- tạo màn: PHẢI sinh cả hai chỗ ----------

        /// <summary>Đây là lỗi hay gặp nhất khi làm tay. Một hàm sinh cả hai chỗ, không có đường nào
        /// làm được nửa này mà bỏ nửa kia.</summary>
        [Fact]
        public void Them_Man_Sinh_CA_THE_LAN_KICH_BAN()
        {
            var m = MoThat();
            int truoc = m.Man.Count;

            string loi;
            int i = m.ThemMan("stage_moi", out loi);
            Assert.True(i >= 0, loi);
            Assert.Equal(truoc + 1, m.Man.Count);

            // chỗ thứ nhất: thẻ trong stages.json
            m.Selected = i;
            Assert.Equal("stage_moi", m.DangMo.Id);
            Assert.True(m.BanThe);

            // chỗ thứ hai: nội dung kịch bản, kèm tên file suy từ Id
            Assert.NotNull(m.KichBan);
            Assert.Equal("stage_moi.json", m.FileKichBan);
            Assert.True(m.KichBanChuaCoTrenDia);
            Assert.True(m.BanKichBan);
        }

        /// <summary>Kịch bản mới RỖNG nhưng ĐÚNG HÌNH DẠNG: hai mảng bắt buộc phải có mặt, nếu không
        /// thì bộ soát lỗi kêu ĐỎ ngay lúc người dùng vừa bấm "Thêm màn".</summary>
        [Fact]
        public void Kich_Ban_Moi_Khong_Lam_Bo_Soat_Loi_Keu()
        {
            var m = MoThat();
            string loi;
            int i = m.ThemMan("stage_moi", out loi);
            m.Selected = i;
            m.FileKichBanCoThat = new System.Collections.Generic.HashSet<string>(
                m.Man.Select(x => x.Id));

            var phat_hien = m.SoatCapDangMo();
            Assert.True(phat_hien.Count == 0,
                "màn vừa tạo mà đã có lỗi: " + string.Join(" | ", phat_hien.Select(p => p.ToString())));

            // Và hai mảng bắt buộc ấy lấy từ BẢNG MÔ TẢ chứ không gõ tay.
            foreach (var f in ConfigSchema.Get("scenario").Fields
                              .Where(f => f.Required && f.IsList && f.Kind == FieldKind.Nested))
                Assert.True(m.KichBan[f.Name] is JArray, "kịch bản mới thiếu mảng " + f.Name);
        }

        [Fact]
        public void Them_Man_Khong_Bao_Gio_Sinh_Id_Trung()
        {
            var m = MoThat();
            string loi;
            m.ThemMan("stage_quando", out loi);
            m.ThemMan("stage_quando", out loi);

            var id = m.Man.Select(x => x.Id).ToList();
            Assert.Equal(id.Count, id.Distinct(System.StringComparer.OrdinalIgnoreCase).Count());
        }

        // ---------- xoá ----------

        /// <summary>Công cụ KHÔNG xoá file: một cú bấm nhầm không được phép làm bốc hơi cả một trận
        /// đánh đã dựng. Thẻ đi, file kịch bản ở lại (vô hại — game không mở tới nó nữa).</summary>
        [Fact]
        public void Xoa_Man_Chi_Bo_The_Va_Dong_Kich_Ban()
        {
            var m = MoThat();
            m.Selected = 1;
            string id = m.DangMo.Id;
            m.MoKichBan(m.DangMo.FileKichBan, JObject.Parse("{ \"Terrain\": \"Pass\" }"), "");

            string loi;
            Assert.True(m.XoaMan(1, out loi), loi);
            Assert.DoesNotContain(m.Man, x => x.Id == id);
            Assert.Null(m.KichBan);          // kịch bản của màn vừa xoá không được đứng lại
            Assert.Equal("", m.FileKichBan);
            Assert.True(m.BanThe);
        }

        [Fact]
        public void Xoa_Ngoai_Khoang_Thi_Tu_Choi_Chu_Khong_Nem()
        {
            var m = MoThat();
            string loi;
            Assert.False(m.XoaMan(-1, out loi));
            Assert.False(m.XoaMan(99, out loi));
            Assert.NotEqual("", loi);
        }

        // ---------- đổi chỗ ----------

        [Fact]
        public void Doi_Cho_Bam_Theo_Man_Vua_Doi()
        {
            var m = MoThat();
            m.Selected = 2;
            string id = m.DangMo.Id;

            string loi;
            Assert.True(m.DoiCho(2, -1, out loi), loi);
            Assert.Equal(1, m.Selected);
            Assert.Equal(id, m.DangMo.Id);           // bấm ▲ ba lần phải dời ĐÚNG một màn

            Assert.False(m.DoiCho(0, -1, out loi));  // đã ở đầu
            Assert.NotEqual("", loi);
        }

        // ---------- thêm tướng từ sổ tướng ----------

        /// <summary>Tướng trong kịch bản là bản khai ĐỘC LẬP có đủ chỉ số, không phải một cái Id tra
        /// ngược về roster.json — nên "chọn từ sổ tướng" phải CHÉP cả tướng vào.</summary>
        [Fact]
        public void Them_Tuong_Tu_Roster_CHEP_CA_TUONG_Chu_Khong_Chi_Id()
        {
            var m = MoThat();
            m.Selected = 0;
            m.MoKichBan(m.DangMo.FileKichBan, StageEditModel.KichBanRong(), "");

            var roster = JObject.Parse(DocThat("roster.json"));
            var guanyu = (JObject)((JArray)roster["Generals"])[0];

            string loi;
            Assert.True(m.ThemTuongTuRoster("Defense", guanyu, out loi), loi);

            var them = (JObject)((JArray)m.KichBan["Defense"])[0];
            Assert.Equal((string)guanyu["Id"], (string)them["Id"]);
            Assert.True(JToken.DeepEquals(guanyu, them), "phải chép ĐỦ mọi trường");
            Assert.True(m.BanKichBan);

            // Chép SÂU: sửa bản trong kịch bản KHÔNG được đụng tới sổ tướng.
            them["NormalAtk"] = 12345;
            Assert.NotEqual(12345, (int?)guanyu["NormalAtk"] ?? 0);
        }

        [Fact]
        public void Them_Tuong_Vao_Phe_Khong_Co_Thi_Tu_Choi()
        {
            var m = MoThat();
            m.Selected = 0;
            m.MoKichBan(m.DangMo.FileKichBan, StageEditModel.KichBanRong(), "");

            string loi;
            Assert.False(m.ThemTuongTuRoster("Generals", new JObject(), out loi));
            Assert.Contains("không phải một phe", loi);
            Assert.False(m.ThemTuongTuRoster("Defense", null, out loi));
            Assert.NotEqual("", loi);
            Assert.False(m.BanKichBan);

            // Chưa mở kịch bản nào thì cũng phải từ chối chứ đừng ném.
            var m2 = MoThat();
            Assert.False(m2.ThemTuongTuRoster("Defense", new JObject(), out loi));
            Assert.NotEqual("", loi);
        }

        /// <summary>Danh sách phe lấy THẲNG từ bảng mô tả, không gõ tay ở đâu cả.</summary>
        [Fact]
        public void Cac_Phe_Cua_Kich_Ban_Doc_Tu_Bang_Mo_Ta()
        {
            var m = MoThat();
            var tu_bang = ConfigSchema.Get("scenario").Fields
                .Where(f => f.Kind == FieldKind.Nested && f.IsList && f.RefTarget == "general")
                .Select(f => f.Name).ToArray();

            Assert.Equal(tu_bang, m.MangTuongKichBan().ToArray());
            Assert.Contains("Offense", tu_bang);
            Assert.Contains("Defense", tu_bang);
        }

        // ---------- Id lệch tên file ----------

        /// <summary>Cái bẫy thứ hai: đổi Id mà quên đổi tên file thì bấm vào màn không tìm thấy kịch
        /// bản, và KHÔNG có gì báo cả.</summary>
        [Fact]
        public void Sua_Id_Thi_Bao_LECH_Voi_File_Dang_Mo()
        {
            var m = MoThat();
            m.Selected = 1;
            m.MoKichBan(m.DangMo.FileKichBan, JObject.Parse("{ \"Terrain\": \"Pass\" }"), "");
            Assert.False(m.IdLechFileKichBan);

            m.DangMo.Obj["Id"] = "stage_quando_moi";
            m.QuetLai();
            Assert.True(m.IdLechFileKichBan);

            string loi;
            Assert.True(m.ChuyenKichBanSangId(out loi), loi);
            Assert.Equal("stage_quando_moi.json", m.FileKichBan);
            Assert.True(m.KichBanChuaCoTrenDia);     // file mới → lần Lưu tới phải SINH nó
            Assert.False(m.IdLechFileKichBan);
        }

        [Fact]
        public void Chuyen_Kich_Ban_Sang_Id_HONG_Thi_Tu_Choi()
        {
            var m = MoThat();
            m.Selected = 1;
            m.MoKichBan(m.DangMo.FileKichBan, new JObject(), "");
            m.DangMo.Obj["Id"] = "stage quando";       // có khoảng trắng
            m.QuetLai();

            string loi;
            Assert.False(m.ChuyenKichBanSangId(out loi));
            Assert.Contains("không dùng được", loi);
            Assert.Equal("stage_quando.json", m.FileKichBan);   // giữ nguyên, không chuyển bừa
        }

        // ---------- hai cờ bẩn ----------

        /// <summary>Ghi ra đĩa là HAI lần ghi và lần thứ hai hỏng được. Gộp một cờ thì lần ghi hỏng
        /// nửa chừng vẫn tắt cờ, người dùng đóng cửa sổ mà không ai hỏi gì.</summary>
        [Fact]
        public void Hai_Co_Ban_Tat_Rieng_Nhau()
        {
            var m = MoThat();
            m.MoKichBan("stage_quando.json", new JObject(), "");

            m.DanhDauSuaThe();
            m.DanhDauSuaKichBan();
            Assert.True(m.Dirty);

            m.MarkSavedThe();
            Assert.False(m.BanThe);
            Assert.True(m.BanKichBan);
            Assert.True(m.Dirty);              // còn một nửa chưa ra đĩa

            m.MarkSavedKichBan();
            Assert.False(m.Dirty);
        }

        /// <summary>Màn vừa tạo mà chưa Lưu thì kịch bản LUÔN tính là bẩn, kể cả khi chưa ai gõ vào
        /// nó một chữ — nó chưa hề có trên đĩa.</summary>
        [Fact]
        public void Kich_Ban_Chua_Co_Tren_Dia_Luon_Tinh_La_Ban()
        {
            var m = MoThat();
            string loi;
            m.ThemMan("stage_moi", out loi);
            m.MarkSavedThe();
            Assert.True(m.BanKichBan);
            Assert.True(m.Dirty);

            m.MarkSavedKichBan();
            Assert.False(m.KichBanChuaCoTrenDia);
            Assert.False(m.Dirty);
        }

        // ---------- soát lỗi lấy từ ConfigValidator ----------

        /// <summary>Cảnh báo "thẻ hứa một đằng, đánh ra một nẻo" KHÔNG được tính lại trong tab —
        /// nó gọi thẳng bộ soát lỗi rồi lọc.</summary>
        [Fact]
        public void Soat_Cap_Dang_Mo_Bat_The_Lech_Kich_Ban()
        {
            var m = MoGia("{ \"Stages\": [ { \"Id\": \"s1\", \"Terrain\": \"Pass\", \"EnemyCount\": 4 } ] }");
            m.Selected = 0;
            m.MoKichBan("s1.json", JObject.Parse(
                "{ \"Terrain\": \"Plain\", \"Offense\": [], \"Defense\": [] }"), "");

            var phat_hien = m.SoatCapDangMo();
            Assert.Contains(phat_hien, p => p.Path.EndsWith("Terrain") && p.Message.Contains("Plain"));
            Assert.Contains(phat_hien, p => p.Path.EndsWith("EnemyCount"));
            Assert.All(phat_hien, p => Assert.Equal(IssueLevel.Warning, p.Level));
        }

        /// <summary>Chỉ soi CẶP ĐANG MỞ: một màn khác hỏng thì khay soát lỗi của cửa sổ lo, chứ không
        /// đổ lên đầu người đang sửa màn này.</summary>
        [Fact]
        public void Soat_Cap_Dang_Mo_Khong_Keu_Ho_Man_Khac()
        {
            var m = MoGia("{ \"Stages\": [ { \"Id\": \"s1\" }, { \"Id\": \"s2\", \"Terrian\": \"Plain\" } ] }");
            m.Selected = 0;
            Assert.Empty(m.SoatCapDangMo());

            m.Selected = 1;
            Assert.Contains(m.SoatCapDangMo(), p => p.Path.Contains("Terrian"));
        }

        /// <summary>"Stages[1]" là TIỀN TỐ của "Stages[10]": so tiền tố trần thì màn thứ hai nuốt hết
        /// lỗi của màn thứ mười một, và người dùng đi sửa một cái ô hoàn toàn đúng.</summary>
        [Fact]
        public void Loc_Phat_Hien_Khong_Nham_Stages_1_Voi_Stages_10()
        {
            var sb = new System.Text.StringBuilder("{ \"Stages\": [");
            for (int i = 0; i < 11; i++)
                sb.Append(i == 0 ? "" : ",").Append(i == 10 ? "{ \"Terrian\": \"Plain\" }" : "{ }");
            sb.Append("] }");

            var m = MoGia(sb.ToString());
            m.Selected = 1;
            Assert.DoesNotContain(m.SoatCapDangMo(), p => p.Path.Contains("Terrian"));

            m.Selected = 10;
            Assert.Contains(m.SoatCapDangMo(), p => p.Path.Contains("Terrian"));
        }

        /// <summary>Màn VỪA TẠO chưa có file trên đĩa — kêu "thiếu kịch bản" lúc đó là kêu một chuyện
        /// người dùng đang làm dở, và họ sẽ học cách bỏ qua bộ soát lỗi.</summary>
        [Fact]
        public void Man_Vua_Tao_Khong_Bi_Keu_Thieu_File_Kich_Ban()
        {
            var m = MoGia("{ \"Stages\": [ { \"Id\": \"s1\" } ] }");
            m.FileKichBanCoThat = new System.Collections.Generic.HashSet<string> { "s1" };

            string loi;
            int i = m.ThemMan("s2", out loi);
            m.Selected = i;

            Assert.True(m.CoFileKichBan("s2"));
            Assert.Empty(m.SoatCapDangMo());

            // Còn màn có thẻ mà THẬT SỰ thiếu file thì vẫn phải kêu.
            var m2 = MoGia("{ \"Stages\": [ { \"Id\": \"s9\" } ] }");
            m2.FileKichBanCoThat = new System.Collections.Generic.HashSet<string>();
            m2.Selected = 0;
            Assert.False(m2.CoFileKichBan("s9"));
            Assert.Contains(m2.SoatCapDangMo(), p => p.Message.Contains("không có file kịch bản"));
        }

        /// <summary>Chưa dò ra thư mục thì ĐỪNG VU: không biết file có hay không, mà kêu mọi màn đều
        /// thiếu kịch bản là kêu oan toàn bộ.</summary>
        [Fact]
        public void Chua_Do_Ra_Thu_Muc_Thi_Khong_Keu_Thieu_File()
        {
            var m = MoThat();
            m.FileKichBanCoThat = null;
            Assert.True(m.CoFileKichBan("khong_he_co_man_nay"));
            m.Selected = 0;
            Assert.DoesNotContain(m.SoatCapDangMo(), p => p.Message.Contains("không có file kịch bản"));
        }

        // ---------- lọc & tra ----------

        [Fact]
        public void Loc_Va_Tra_Theo_Duong_Dan_Cua_Bo_Soat_Loi()
        {
            var m = MoThat();
            Assert.Equal(m.Man.Count, m.Loc("").Count);
            Assert.Single(m.Loc("quando"));
            Assert.Empty(m.Loc("khong_co_man_nao_ten_the_nay"));

            Assert.Equal(1, m.ChiSoTheoDuong("Stages[1].Terrain"));
            Assert.Equal(1, m.ChiSoTheoId("stage_quando"));
            Assert.Equal(-1, m.ChiSoTheoDuong("Generals[1].Troop"));
            Assert.Equal(-1, m.ChiSoTheoDuong("Stages[99]"));
            Assert.Equal(-1, m.ChiSoTheoId("khong_co"));
        }
    }
}
