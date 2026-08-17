using System.Collections.Generic;
using System.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Ảnh chụp PHIÊN SỬA DỞ — thứ sống sót qua lần Unity nạp lại miền ứng dụng.
    /// <para>Vì sao phải khoá bằng test: mã này chỉ chạy đúng vào lúc KHÔNG AI NHÌN (người dùng vừa
    /// sửa một dòng C#, Unity đang biên dịch lại). Nó hỏng thì hỏng trong im lặng, và cái mất đi là
    /// hai mươi phút xếp quân — đúng loại thiệt hại không có cách nào lấy lại.</para>
    /// </summary>
    public class FormationEditSessionTests
    {
        static FormationDto Dto(params FormationCellDto[] cells)
        {
            var d = new FormationDto { Id = "thu", Name = "Thử", Desc = "mô tả" };
            foreach (var c in cells) d.Cells.Add(c);
            return d;
        }

        static FormationCellDto Cell(float x, float y, int row) => new FormationCellDto { X = x, Y = y, Row = row };

        static List<FormationDto> ThuVien(params string[] ids)
            => ids.Select(id => new FormationDto { Id = id }).ToList();

        // ---------- 1. gói rồi mở lại ----------

        [Fact]
        public void Goi_Roi_Mo_Lai_Giu_DU_12_Truong_Cua_Tung_O()
        {
            var goc = new FormationCellDto
            {
                X = 1.25f, Y = -0.5f, EX = 0.75f, EY = -0.6f, Row = 3, Neo = true,
                Troop = "CungBinh", VisualId = "43", Scale = 1.4f,
                SpriteCols = 4, SpriteRows = 3, Weight = 2.5f,
            };
            var m = FormationEditModel.Open(Dto(goc));

            var p = FormationEditSession.Unpack(FormationEditSession.Pack(m, 7));
            Assert.NotNull(p);

            var back = p.DungLaiMoHinh().Cells[0];
            foreach (var f in typeof(FormationCellDto).GetFields())
                Assert.True(Equals(f.GetValue(goc), f.GetValue(back)),
                    $"phiên sửa dở đánh rơi trường '{f.Name}' — người dùng mất đúng thứ đó sau khi Unity biên dịch lại");
        }

        [Fact]
        public void Goi_Roi_Mo_Lai_Giu_Ca_Phan_Dau_O_Dang_Chon_Va_The_Dang_Xem()
        {
            var m = FormationEditModel.Open(Dto(Cell(-1f, 0f, 0), Cell(0f, 0f, 0), Cell(1f, 0f, 0)));
            m.SetName("Cánh Cung");
            m.SetMult("NormalAtkMult", 1.3);
            m.Selected = 2;
            m.TheChien = true;

            var lai = FormationEditSession.Unpack(FormationEditSession.Pack(m, 4)).DungLaiMoHinh();

            Assert.Equal("thu", lai.Id);
            Assert.Equal("Cánh Cung", lai.Name);
            Assert.Equal("mô tả", lai.Desc);
            Assert.Equal(1.3, lai.GetMult("NormalAtkMult"));
            Assert.Equal(3, lai.Cells.Count);
            Assert.Equal(2, lai.Selected);
            Assert.True(lai.TheChien);
        }

        // ---------- 2. CỜ BẨN — phần quan trọng nhất ----------

        [Fact]
        public void Sua_Do_Dang_Thi_Sau_Khi_Khoi_Phuc_VAN_Bao_Chua_Luu()
        {
            // Mô hình dựng lại từ ảnh chụp luôn TƯỞNG mình sạch. Không sửa chỗ này thì cửa sổ mở lên
            // với nút Lưu XÁM và chấm "● chưa lưu" TẮT, rồi người dùng đóng nó đi mà mất trắng.
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            m.Selected = 0;
            m.MoveSelected(2f, -1f, true);
            Assert.True(m.Dirty);

            var lai = FormationEditSession.Unpack(FormationEditSession.Pack(m, 0)).DungLaiMoHinh();

            Assert.True(lai.Dirty);
            Assert.Equal(2f, lai.Cells[0].X);
            Assert.Equal(-1f, lai.Cells[0].Y);

            lai.MarkSaved();                 // và ghi ra đĩa thì sạch trở lại như thường
            Assert.False(lai.Dirty);
        }

        [Fact]
        public void Chua_Sua_Gi_Thi_Khoi_Phuc_Xong_Van_Sach()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            var lai = FormationEditSession.Unpack(FormationEditSession.Pack(m, 0)).DungLaiMoHinh();
            Assert.False(lai.Dirty);
        }

        [Fact]
        public void Lich_Su_Hoan_Tac_KHONG_Song_Qua_Duoc_Va_Do_La_Chu_Y()
        {
            // Cố ý không gói ngăn xếp hoàn tác (tới 64 ảnh chụp, phải chui qua một khe chuỗi ký tự).
            // Mất lịch sử hoàn tác là chuyện phiền; mất hai mươi phút xếp quân là chuyện khác hẳn.
            // Nơi gọi PHẢI nói ra — tab hiện một khung cảnh báo vàng.
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            m.AddCell(1f, 0f, 0);
            m.AddCell(2f, 0f, 0);
            Assert.True(m.CanUndo);

            var lai = FormationEditSession.Unpack(FormationEditSession.Pack(m, 0)).DungLaiMoHinh();

            Assert.False(lai.CanUndo);
            Assert.True(lai.Dirty);          // nhưng cờ bẩn thì KHÔNG được mất
            Assert.Equal(3, lai.Cells.Count);
            lai.Undo();                      // bấm Hoàn tác lúc rỗng: không được nổ
            Assert.Equal(3, lai.Cells.Count);
        }

        [Fact]
        public void MarkUnsaved_Bat_Co_Ban_Va_Chi_MarkSaved_Moi_Tat_Duoc()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            Assert.False(m.Dirty);

            m.MarkUnsaved();
            Assert.True(m.Dirty);

            m.AddCell(1f, 0f, 0);
            while (m.CanUndo) m.Undo();      // lùi hết cũng KHÔNG sạch: bản trong RAM vốn đã khác đĩa
            Assert.True(m.Dirty);

            m.MarkSaved();
            Assert.False(m.Dirty);
        }

        // ---------- 3. chuỗi hỏng không bao giờ làm sập cửa sổ ----------

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("khong phai json")]
        [InlineData("{}")]                                  // đúng JSON nhưng không có đội hình
        [InlineData("{ \"DoiHinh\": null }")]
        [InlineData("[1,2,3]")]
        public void Chuoi_Hong_Thi_Mo_Ra_Null_Chu_Khong_Nem(string s)
        {
            // Hàm này chạy trong OnEnable của cửa sổ: ném ở đó là cửa sổ không mở lên được nữa.
            Assert.Null(FormationEditSession.Unpack(s));
        }

        [Fact]
        public void Khong_Co_Mo_Hinh_Thi_Khong_Goi_Gi()
        {
            Assert.Null(FormationEditSession.Pack(null, 3));
        }

        [Fact]
        public void O_Dang_Chon_Ngoai_Khoang_Thi_Ve_Khong_Chon_Chu_Khong_No()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            m.Selected = 0;
            var p = FormationEditSession.Unpack(FormationEditSession.Pack(m, 0));
            p.DoiHinh.Cells.Clear();                        // ai đó xoá ô trong file giữa chừng

            Assert.Equal(-1, p.DungLaiMoHinh().Selected);
        }

        // ---------- 4. tìm lại chỗ trong thư viện vừa nạp ----------

        [Fact]
        public void Tim_Theo_Id_Truoc_Nen_Thu_Vien_Bi_Xao_Thu_Tu_Van_Ve_Dung_Cho()
        {
            var p = new FormationEditSession { Id = "muiten", ChiSo = 0 };
            Assert.Equal(2, p.TimChoTrong(ThuVien("hangngang", "canhcung", "muiten")));
        }

        [Fact]
        public void Doi_Id_Giua_Chung_Thi_Roi_Ve_Chi_So_Cu()
        {
            // Đúng ca người dùng vừa gõ một Id mới vào ô nhập rồi Unity biên dịch lại: Id trong ảnh
            // chụp không còn khớp gì trong file, nhưng ta vẫn phải trả họ về ĐÚNG chỗ cũ.
            var p = new FormationEditSession { Id = "ten-vua-go", ChiSo = 1 };
            Assert.Equal(1, p.TimChoTrong(ThuVien("a", "b", "c")));
        }

        [Fact]
        public void Ca_Id_Lan_Chi_So_Deu_Truot_Thi_Tra_Ve_Am_Mot()
        {
            // Đội hình bị xoá khỏi file từ bên ngoài. Dựng lại vào một chỗ bất kỳ rồi bấm Lưu là ĐÈ
            // MẤT đội hình khác — nên ở đây phải từ chối, và nơi gọi phải kêu to.
            Assert.Equal(-1, new FormationEditSession { Id = "khong-co", ChiSo = 9 }.TimChoTrong(ThuVien("a", "b")));
            Assert.Equal(-1, new FormationEditSession { Id = "a", ChiSo = 0 }.TimChoTrong(null));
            Assert.Equal(-1, new FormationEditSession { Id = "a", ChiSo = 0 }.TimChoTrong(new List<FormationDto>()));
        }

        [Fact]
        public void Khop_Id_KHONG_Phan_Biet_Hoa_Thuong_Nhu_Moi_Cho_Khac()
        {
            Assert.Equal(1, new FormationEditSession { Id = "MUITEN", ChiSo = -1 }.TimChoTrong(ThuVien("a", "muiten")));
        }

        // ---------- 4b. ĐỘI HÌNH VỪA TẠO chưa kịp lưu ----------
        //
        //  Hai ca dưới đây TRÔNG Y HỆT NHAU với `TimChoTrong` — cùng trả -1 — mà cách xử phải NGƯỢC
        //  nhau. Cờ `ChuaCoTrongFile` là mảnh tin duy nhất phân biệt chúng, nên cả hai nhánh đều
        //  phải có test riêng: sai nhánh nào cũng ra một loại mất mát khác nhau.

        [Fact]
        public void Doi_Hinh_VUA_TAO_Duoc_Goi_Kem_Co_Va_Giu_Nguyen_Noi_Dung()
        {
            // Người dùng bấm "Thêm mới", xếp vài ô, rồi sực nhớ sửa một dòng C#. File chưa hề có
            // đội hình này — không có cờ thì lúc phục hồi ta tưởng nó bị xoá và vứt sạch công họ.
            var m = FormationEditModel.Open(new FormationDto { Id = "doihinh_2", Name = "Đội hình mới" });
            m.AddCell(-1f, 0f, 0);
            m.AddCell(1f, 0f, 0);

            var p = FormationEditSession.Unpack(FormationEditSession.Pack(m, 5, true));

            Assert.True(p.ChuaCoTrongFile);
            Assert.Equal(-1, p.TimChoTrong(ThuVien("a", "b")));      // đúng là file không có nó
            Assert.Equal(2, p.DungLaiMoHinh().Cells.Count);          // nhưng nội dung còn nguyên
            Assert.Equal("doihinh_2", p.DoiHinh.Id);
        }

        [Fact]
        public void Khong_Noi_Gi_Thi_Mac_Dinh_La_DA_CO_TREN_DIA_Tuc_Duong_AN_TOAN()
        {
            // Mặc định phải là đường KHÔNG hồi sinh: nơi gọi quên khai cờ thì cùng lắm là mất một
            // bản nháp (có cảnh báo), chứ không phải dựng lại thứ người ta cố ý xoá rồi ghi đè.
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            Assert.False(FormationEditSession.Unpack(FormationEditSession.Pack(m, 0)).ChuaCoTrongFile);
        }

        [Fact]
        public void Doi_Hinh_Chua_Co_Trong_File_KHONG_Duoc_Roi_Ve_Chi_So_Cu()
        {
            // Cái bẫy: bản NHÂN BẢN nằm CHÈN GIỮA danh sách, nên chỉ số lúc gói (2) vẫn nằm trong
            // khoảng của thư viện đọc từ đĩa — mà ô số 2 ấy là một đội hình KHÁC. Rơi về chỉ số là
            // trả người dùng về ô của người khác, rồi lần Lưu sau ghi đè mất đội hình đó.
            var p = new FormationEditSession { Id = "muiten_2", ChiSo = 2, ChuaCoTrongFile = true };
            Assert.Equal(-1, p.TimChoTrong(ThuVien("a", "b", "c", "d")));

            // Còn đội hình ĐÃ có trên đĩa thì vẫn rơi về chỉ số như cũ (ca "vừa gõ Id mới").
            var q = new FormationEditSession { Id = "ten-vua-go", ChiSo = 2 };
            Assert.Equal(2, q.TimChoTrong(ThuVien("a", "b", "c", "d")));
        }

        [Fact]
        public void Dat_Lai_Vao_DUNG_Cho_Cu_Va_Khong_Dung_Cai_Nao_Khac()
        {
            var lib = new FormationLibraryDto();
            lib.Formations.AddRange(ThuVien("a", "b", "c"));
            var moi = new FormationDto { Id = "vuatao" };

            int i = FormationLibraryEdit.DatLai(lib, moi, 1);

            Assert.Equal(1, i);
            Assert.Same(moi, lib.Formations[1]);
            Assert.Equal(new[] { "a", "vuatao", "b", "c" }, lib.Formations.Select(f => f.Id).ToArray());
        }

        [Fact]
        public void Dat_Lai_Cho_Cu_Khong_Con_Thi_Xep_Vao_Cuoi_Chu_Khong_Nem()
        {
            // Thư viện co lại giữa chừng (ai đó xoá bớt trong file). Mất chỗ cũ thì đành xếp cuối —
            // nhưng KHÔNG được mất nội dung, và KHÔNG được đè lên ai.
            var lib = new FormationLibraryDto();
            lib.Formations.AddRange(ThuVien("a"));

            Assert.Equal(1, FormationLibraryEdit.DatLai(lib, new FormationDto { Id = "x" }, 9));
            Assert.Equal(2, FormationLibraryEdit.DatLai(lib, new FormationDto { Id = "y" }, -1));
            Assert.Equal(new[] { "a", "x", "y" }, lib.Formations.Select(f => f.Id).ToArray());

            Assert.Equal(-1, FormationLibraryEdit.DatLai(null, new FormationDto(), 0));
            Assert.Equal(-1, FormationLibraryEdit.DatLai(lib, null, 0));
            Assert.Equal(3, lib.Formations.Count);
        }

        [Fact]
        public void Vong_Tron_Kin_Cua_Doi_Hinh_VUA_TAO_Dat_Lai_Xong_Van_Y_Nguyen()
        {
            // Đúng đường tab đi: gói (kèm cờ) → thư viện nạp lại từ đĩa KHÔNG có nó → đặt lại →
            // nội dung phải giống từng ký tự khi ghi ra file.
            var m = FormationEditModel.Open(new FormationDto { Id = "vuatao", Name = "Đội hình mới" });
            m.AddCell(-1f, 0f, 0);
            m.AddCell(0f, -0.5f, 1);
            var truoc = m.ToDto();

            var p = FormationEditSession.Unpack(FormationEditSession.Pack(m, 1, true));
            var libTuDia = new FormationLibraryDto();
            libTuDia.Formations.AddRange(ThuVien("a", "b"));

            // Chỉ số 1 vẫn nằm trong khoảng, nhưng ô đó là đội hình "b" của người khác.
            Assert.Equal(-1, p.TimChoTrong(libTuDia.Formations));
            int i = FormationLibraryEdit.DatLai(libTuDia, p.DoiHinh, p.ChiSo);
            Assert.Equal(1, i);
            Assert.Equal(3, libTuDia.Formations.Count);             // ĐẶT XEN, không đè ai
            Assert.Equal("b", libTuDia.Formations[2].Id);

            var lib1 = new FormationLibraryDto(); lib1.Formations.Add(truoc);
            var lib2 = new FormationLibraryDto(); lib2.Formations.Add(libTuDia.Formations[i]);
            Assert.Equal(FormationLoader.ToJson(lib1), FormationLoader.ToJson(lib2));
        }

        // ---------- 4c. GÓI CẢ THƯ VIỆN ----------
        //
        //  Gói MỘT đội hình chỉ chữa được ca "cái đang nhìn". Thêm A, chuyển sang B, Unity biên dịch
        //  lại → A bốc hơi KHÔNG MỘT LỜI. Ba nhánh dưới đây khoá cách chữa: file không đổi · file đã
        //  đổi từ bên ngoài · nhiều đội hình mới chưa lưu cùng lúc.

        static FormationLibraryDto LibDto(params string[] ids)
        {
            var lib = new FormationLibraryDto();
            foreach (var id in ids)
                lib.Formations.Add(new FormationDto { Id = id, Name = id, Cells = { Cell(0f, 0f, 0) } });
            return lib;
        }

        [Fact]
        public void Nhieu_Doi_Hinh_MOI_Chua_Luu_Cung_Luc_Deu_Song_Qua_Duoc()
        {
            // Thêm A, thêm B, đang mở B — rồi biên dịch lại. Trước đây A mất trắng vì ảnh chụp chỉ
            // giữ ĐÚNG MỘT đội hình.
            var lib = LibDto("hangngang", "canhcung");
            var a = FormationLibraryEdit.ThemMoi(lib, "moi_a");
            var b = FormationLibraryEdit.ThemMoi(lib, "moi_b");
            var m = FormationEditModel.Open(b);
            m.AddCell(3f, -1f, 2);

            var p = FormationEditSession.Unpack(
                FormationEditSession.Pack(m, lib.Formations.IndexOf(b), true, lib, true, "dau-file"));

            Assert.True(p.CoThuVien);
            Assert.True(p.ThuVienBan);
            Assert.Equal(new[] { "hangngang", "canhcung", "moi_a", "moi_b" },
                         p.ThuVien.Formations.Select(f => f.Id).ToArray());
            Assert.Equal(a.Cells.Count, p.ThuVien.Formations[2].Cells.Count);   // A còn NGUYÊN nội dung
            Assert.Equal(3, p.TimChoTrong(p.ThuVien.Formations));               // và vẫn mở đúng B
            Assert.Equal(4, p.DungLaiMoHinh().Cells.Count);
        }

        [Fact]
        public void File_KHONG_Doi_Thi_Khoi_Phuc_Binh_Thuong()
        {
            var lib = LibDto("a", "b");
            var p = FormationEditSession.Unpack(
                FormationEditSession.Pack(FormationEditModel.Open(lib.Formations[0]), 0, false, lib, true, "dau-luc-nap"));

            Assert.False(p.FileDaDoiTuBenNgoai("dau-luc-nap"));
        }

        [Fact]
        public void File_DA_DOI_Tu_Ben_Ngoai_Thi_PHAI_Bao_Xung_Dot()
        {
            // Server ghi đè, `git checkout`, hay người thứ hai cùng mở dự án. Lặng lẽ khôi phục rồi
            // bấm Lưu là XOÁ VIỆC CỦA HỌ mà không ai hay.
            var lib = LibDto("a", "b");
            var p = FormationEditSession.Unpack(
                FormationEditSession.Pack(FormationEditModel.Open(lib.Formations[0]), 0, false, lib, true, "dau-luc-nap"));

            Assert.True(p.FileDaDoiTuBenNgoai("dau-KHAC-han"));
            Assert.True(p.FileDaDoiTuBenNgoai(""));          // file biến mất cũng là "đã đổi"
            // …nhưng bản sửa dở KHÔNG bị vứt: nơi gọi còn nguyên nó để hỏi người dùng.
            Assert.Equal(2, p.ThuVien.Formations.Count);
        }

        [Fact]
        public void Khong_Goi_Thu_Vien_Thi_KHONG_Hoi_Cau_Xung_Dot()
        {
            // Không có thư viện thì cũng chẳng có gì để đè lên bản của người khác. Hỏi thừa một câu
            // là người dùng bắt đầu bấm bừa cho xong, rồi câu hỏi THẬT cũng bị bấm bừa nốt.
            var p = FormationEditSession.Unpack(
                FormationEditSession.Pack(FormationEditModel.Open(Dto(Cell(0f, 0f, 0))), 0));

            Assert.False(p.CoThuVien);
            Assert.False(p.FileDaDoiTuBenNgoai("dau-nao-cung-duoc"));
        }

        [Fact]
        public void Xoa_Doi_Hinh_CUOI_CUNG_Van_Goi_Duoc_Du_Khong_Con_Gi_Dang_Mo()
        {
            // Không còn đội hình nào để mở, nhưng lần xoá ấy vẫn chưa ra tới đĩa. Trả null ở đây là
            // người dùng biên dịch lại một cái thì thấy đội hình vừa xoá SỐNG LẠI.
            var lib = LibDto("mot-minh");
            FormationLibraryEdit.XoaTaiChiSo(lib, 0);

            string s = FormationEditSession.Pack(null, -1, false, lib, true, "dau");
            Assert.NotNull(s);

            var p = FormationEditSession.Unpack(s);
            Assert.NotNull(p);
            Assert.True(p.CoThuVien);
            Assert.Empty(p.ThuVien.Formations);
            Assert.Null(p.DoiHinh);
            Assert.Equal(-1, p.TimChoTrong(p.ThuVien.Formations));
        }

        [Fact]
        public void Khong_Co_Ca_Mo_Hinh_Lan_Thu_Vien_Thi_Van_KHONG_Goi_Gi()
        {
            Assert.Null(FormationEditSession.Pack(null, -1, false, null, false, "dau"));
        }

        [Fact]
        public void Thu_Vien_Goi_Roi_Mo_Lai_Giong_TUNG_KY_TU_Khi_Ghi_Ra_File()
        {
            // So bằng CHÍNH định dạng sẽ ghi ra đĩa: giống từng ký tự nghĩa là cả thư viện chui qua
            // khe chuỗi ký tự mà không rơi mất trường nào.
            var lib = LibDto("a", "b");
            lib.Formations[1].Desc = "mô tả có dấu";
            lib.Formations[1].NormalAtkMult = 1.25;
            lib.Formations[1].FavouredTroops = new List<string> { "CungBinh" };
            lib.Formations[1].Cells.Add(new FormationCellDto { X = 1f, EY = -0.5f, Row = 2, Neo = true, Troop = "KyBinh" });

            var p = FormationEditSession.Unpack(FormationEditSession.Pack(null, -1, false, lib, true, "dau"));

            Assert.Equal(FormationLoader.ToJson(lib), FormationLoader.ToJson(p.ThuVien));
        }

        // ---------- 5. vòng tròn kín đúng như tab dùng ----------

        [Fact]
        public void Vong_Tron_Kin_Sua_Do_Dang_Goi_Mo_Lai_Roi_Ghi_Ra_File_Van_Dung()
        {
            var m = FormationEditModel.Open(Dto(Cell(-1f, 0f, 0), Cell(1f, 0f, 0)));
            m.Selected = 1;
            m.SetCellText("Troop", "CungBinh");
            m.SetCellInt("Row", 2);
            m.TheChien = true;
            m.MoveSelected(0.5f, -0.5f, true);
            var truoc = m.ToDto();

            var lai = FormationEditSession.Unpack(FormationEditSession.Pack(m, 0)).DungLaiMoHinh();
            var sau = lai.ToDto();

            Assert.True(lai.Dirty);
            var lib1 = new FormationLibraryDto(); lib1.Formations.Add(truoc);
            var lib2 = new FormationLibraryDto(); lib2.Formations.Add(sau);
            // So bằng CHÍNH định dạng sẽ ghi ra đĩa: giống từng ký tự nghĩa là không mất gì.
            Assert.Equal(FormationLoader.ToJson(lib1), FormationLoader.ToJson(lib2));
        }
    }
}
