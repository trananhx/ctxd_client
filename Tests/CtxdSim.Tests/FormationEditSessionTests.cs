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
