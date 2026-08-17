using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>Khoá ngữ nghĩa của <see cref="FormationEditModel"/> — nơi chứa TOÀN BỘ phần khó của
    /// cửa sổ sửa đội hình. Tab Editor chỉ vẽ và gọi mô hình, nên mỗi luật ở đây được khoá bằng test
    /// là một loại lỗi không bao giờ lọt ra tới `OnGUI` (chỗ không kiểm thử tự động được).</summary>
    public class FormationEditModelTests
    {
        // ---------- tiện ích dựng dữ liệu ----------

        static FormationCellDto Cell(float x, float y, int row, string troop = null, string visual = null)
            => new FormationCellDto { X = x, Y = y, Row = row, Troop = troop, VisualId = visual };

        static FormationDto Dto(params FormationCellDto[] cells)
        {
            var d = new FormationDto { Id = "thu", Name = "Thử" };
            foreach (var c in cells) d.Cells.Add(c);
            return d;
        }

        /// <summary>Ba ô ở X = -1, 0, 1 — hình mẫu nhỏ nhất còn có "trái / giữa / phải".</summary>
        static FormationEditModel Open3()
            => FormationEditModel.Open(Dto(Cell(-1f, 0f, 0), Cell(0f, 0f, 0), Cell(1f, 0f, 0)));

        static void Near(float mong, float nhan)
            => Assert.True(Math.Abs(mong - nhan) < 1e-4f, $"mong {mong} nhưng nhận {nhan}");

        // ---------- 1. bám lưới ----------

        [Fact]
        public void Snap_Lam_Tron_Ve_Boi_Gan_Nhat_Cua_Nua()
        {
            Assert.Equal(0.5f, FormationEditModel.Snap(0.7f));
            Assert.Equal(-0.5f, FormationEditModel.Snap(-0.7f));
            Assert.Equal(1.0f, FormationEditModel.Snap(0.75f));    // đúng nửa → làm tròn RA XA gốc
            Assert.Equal(0.5f, FormationEditModel.Snap(0.25f));
            Assert.Equal(0f, FormationEditModel.Snap(0.2f));
            Assert.Equal(1.5f, FormationEditModel.Snap(1.4f));
            Assert.Equal(-2.5f, FormationEditModel.Snap(-2.4f));
        }

        [Fact]
        public void Snap_Doi_Xung_Qua_Truc_Giua_Va_Khong_De_Lai_Am_Khong()
        {
            // Đội hình đối xứng qua trục giữa: bám lưới lệch một bên thì soi gương xong hai cánh
            // rơi vào hai ô lưới khác nhau — lỗi nhìn thấy được trên sân.
            foreach (float v in new[] { 0.1f, 0.25f, 0.7f, 0.75f, 1.24f, 1.26f, 3.3f })
                Assert.Equal(-FormationEditModel.Snap(v), FormationEditModel.Snap(-v));

            Assert.Equal(0f, FormationEditModel.Snap(-0.1f));
            // -0.0 đúng chuẩn IEEE754 nhưng viết ra file cấu hình thì trông như dữ liệu hỏng.
            Assert.False(float.IsNegative(FormationEditModel.Snap(-0.1f)));
        }

        // ---------- 2. mở / kết xuất ----------

        [Fact]
        public void Open_Chep_Sau_Nen_Sua_Trong_Mo_Hinh_Khong_Dung_Vao_Dto_Goc()
        {
            var dto = Dto(Cell(1f, 0f, 0));
            var m = FormationEditModel.Open(dto);
            m.Selected = 0;
            m.MoveSelected(2f, 3f, false);

            Assert.Equal(1f, dto.Cells[0].X);     // bấm Huỷ = quẳng mô hình đi, file cũ còn nguyên
            Assert.Equal(2f, m.Cells[0].X);
        }

        [Fact]
        public void Mo_Xong_Thi_Chua_Ban_Va_Chua_Chon_Gi()
        {
            var m = Open3();
            Assert.False(m.Dirty);
            Assert.False(m.CanUndo);
            Assert.Equal(-1, m.Selected);
        }

        [Fact]
        public void Open_Null_Ra_Mo_Hinh_Rong_Chu_Khong_Nem_Loi()
        {
            var m = FormationEditModel.Open(null);
            Assert.Empty(m.Cells);
            Assert.NotNull(m.ToDto());
            Assert.Empty(m.ToDto().Cells);
        }

        [Fact]
        public void ToDto_Giu_Nguyen_Phan_Dau_Cua_Doi_Hinh()
        {
            var dto = new FormationDto
            {
                Id = "thu", Name = "Thử", Desc = "mô tả",
                NormalAtkMult = 1.2, NormalDefMult = 0.9, TacticAtkMult = 1.1, TacticDefMult = 0.8,
                FavouredTroops = new List<string> { "KyBinh", "CungBinh" },
            };
            dto.Cells.Add(Cell(1f, 0f, 0));

            var back = FormationEditModel.Open(dto).ToDto();
            Assert.Equal("thu", back.Id);
            Assert.Equal("Thử", back.Name);
            Assert.Equal("mô tả", back.Desc);
            Assert.Equal(1.2, back.NormalAtkMult);
            Assert.Equal(0.9, back.NormalDefMult);
            Assert.Equal(1.1, back.TacticAtkMult);
            Assert.Equal(0.8, back.TacticDefMult);
            Assert.Equal(new[] { "KyBinh", "CungBinh" }, back.FavouredTroops);
            Assert.NotSame(dto.FavouredTroops, back.FavouredTroops);   // chép sâu, không dùng chung danh sách
        }

        // ---------- 3. thêm / xoá ----------

        [Fact]
        public void AddCell_Tra_Chi_So_Va_Chon_Luon_O_Vua_Them()
        {
            var m = FormationEditModel.Open(Dto(Cell(-1f, 0f, 0)));
            int i = m.AddCell(2.5f, -0.5f, 1);

            Assert.Equal(1, i);
            Assert.Equal(1, m.Selected);
            Assert.Equal(2, m.Cells.Count);
            Assert.Equal(2.5f, m.Cells[1].X);
            Assert.Equal(-0.5f, m.Cells[1].Y);
            Assert.Equal(1, m.Cells[1].Row);
            Assert.True(m.Dirty);
        }

        [Fact]
        public void O_Moi_Khong_Bi_Ghim_San_EX_EY()
        {
            // Ô thiếu EX/EY tự rơi về X/Y nên nó hiện đúng chỗ vừa bấm ở CẢ HAI thế;
            // sinh sẵn EX/EY là ghim chết ô ở thế chiến mà người dùng không hề yêu cầu.
            var m = FormationEditModel.Open(null);
            m.AddCell(1.5f, 0f, 0);
            Assert.Null(m.Cells[0].EX);
            Assert.Null(m.Cells[0].EY);
        }

        [Fact]
        public void RemoveSelected_Xoa_Dung_O_Va_Don_Lua_Chon_Sang_O_Ben()
        {
            var m = Open3();
            m.Selected = 1;
            m.RemoveSelected();
            Assert.Equal(new[] { -1f, 1f }, m.Cells.Select(c => c.X).ToArray());
            Assert.Equal(1, m.Selected);

            m.RemoveSelected();                 // xoá ô cuối → dồn về ô còn lại
            Assert.Equal(0, m.Selected);

            m.RemoveSelected();                 // hết ô → không còn gì để chọn
            Assert.Empty(m.Cells);
            Assert.Equal(-1, m.Selected);
        }

        [Fact]
        public void Khong_Chon_Gi_Thi_Xoa_Va_Doi_Cho_Deu_Khong_Lam_Gi()
        {
            foreach (int sel in new[] { -1, 99 })      // -1 = không chọn, 99 = chỉ số rác
            {
                var m = Open3();
                m.Selected = sel;
                m.RemoveSelected();
                m.MoveSelected(5f, 5f, true);
                Assert.Equal(3, m.Cells.Count);
                Assert.False(m.Dirty);                 // không sửa gì thì cũng không được báo bẩn
            }
        }

        // ---------- 4. dời ô theo THẾ ĐANG XEM ----------

        [Fact]
        public void MoveSelected_O_The_Cho_Thi_Ghi_Vao_X_Y()
        {
            var m = Open3();
            m.Selected = 0;
            m.TheChien = false;
            m.MoveSelected(2.5f, -1.5f, false);

            Assert.Equal(2.5f, m.Cells[0].X);
            Assert.Equal(-1.5f, m.Cells[0].Y);
            Assert.Null(m.Cells[0].EX);
            Assert.Null(m.Cells[0].EY);
        }

        [Fact]
        public void MoveSelected_O_The_Chien_Thi_Sinh_EX_EY_Va_Khong_Dung_Vao_X_Y()
        {
            var m = Open3();
            m.Selected = 2;
            m.TheChien = true;
            float x0 = m.Cells[2].X, y0 = m.Cells[2].Y;
            Assert.Null(m.Cells[2].EX);

            m.MoveSelected(0.5f, -0.75f, false);

            Assert.Equal(0.5f, m.Cells[2].EX);
            Assert.Equal(-0.75f, m.Cells[2].EY);
            Assert.Equal(x0, m.Cells[2].X);     // chỗ đứng lúc chờ giữ nguyên từng bit
            Assert.Equal(y0, m.Cells[2].Y);
        }

        [Fact]
        public void MoveSelected_Bam_Luoi_Khi_Duoc_Yeu_Cau_Va_Chi_Khi_Do()
        {
            var m = Open3();
            m.Selected = 0;
            m.MoveSelected(0.7f, -1.2f, true);
            Assert.Equal(0.5f, m.Cells[0].X);
            Assert.Equal(-1.0f, m.Cells[0].Y);

            m.MoveSelected(0.7f, -1.2f, false);
            Assert.Equal(0.7f, m.Cells[0].X);
            Assert.Equal(-1.2f, m.Cells[0].Y);
        }

        [Fact]
        public void Doi_Cho_Dung_Vao_Cho_Dang_Dung_Thi_Khong_Lam_Ban()
        {
            var m = Open3();
            m.Selected = 1;
            m.MoveSelected(0f, 0f, false);      // ô 1 vốn đã ở (0,0)
            Assert.False(m.Dirty);
        }

        [Fact]
        public void Tha_Ve_Dung_Cho_Cu_O_The_Chien_KHONG_Sinh_Ra_EX_EY()
        {
            // Nhích chuột một pixel rồi thả về chỗ cũ: bám lưới kéo nó về đúng điểm xuất phát. Nếu
            // guard chỉ hỏi `EX.HasValue` thì ô CHƯA khai EX luôn bị ghi — file mọc thêm hai khoá
            // bằng ĐÚNG X/Y, và cờ bẩn bật lên cho một thao tác người dùng coi là "chưa làm gì".
            var m = FormationEditModel.Open(Dto(Cell(1.5f, -0.5f, 0)));
            m.Selected = 0;
            m.TheChien = true;

            m.MoveSelected(1.5f, -0.5f, false);          // đúng chỗ HIỆU LỰC (EX chưa khai → rơi về X/Y)
            Assert.Null(m.Cells[0].EX);
            Assert.Null(m.Cells[0].EY);
            Assert.False(m.Dirty);

            m.MoveSelected(1.51f, -0.5f, true);          // bám lưới → 1.5, vẫn là chỗ cũ
            Assert.Null(m.Cells[0].EX);
            Assert.False(m.Dirty);

            m.MoveSelected(2f, -0.5f, true);             // dời THẬT thì mới sinh EX/EY
            Assert.Equal(2f, m.Cells[0].EX);
            Assert.Equal(-0.5f, m.Cells[0].EY);
            Assert.True(m.Dirty);
        }

        [Fact]
        public void Van_Ghim_Duoc_EX_EY_Bang_Dung_X_Y_Nhung_Phai_Khai_TUONG_MINH()
        {
            // Kéo về chỗ cũ không còn sinh EX/EY (test trên), nên lối khai "khi giao tranh thì đứng
            // yên" là hàm đặt tường minh — đúng cái công tắc "khai riêng" của tab.
            var m = FormationEditModel.Open(Dto(Cell(1.5f, -0.5f, 0)));
            m.Selected = 0;

            Assert.True(m.SetCellNumber("EX", 1.5f));
            Assert.True(m.SetCellNumber("EY", -0.5f));
            Assert.Equal(1.5f, m.Cells[0].EX);
            Assert.Equal(-0.5f, m.Cells[0].EY);
            Assert.True(m.Dirty);
        }

        // ---------- 5. soi gương ----------

        [Fact]
        public void MirrorHorizontal_Dung_Nua_Phai_Dung_Lai_Nua_Trai_Va_Giu_Nguyen_Row_Troop()
        {
            var m = FormationEditModel.Open(Dto(
                Cell(1.5f, 0.25f, 2, "CungBinh", "43"),
                Cell(-9f, 0f, 0)));             // rác nửa trái: phải bị dựng lại, không được giữ

            m.MirrorHorizontal();

            Assert.Equal(2, m.Cells.Count);
            Assert.Equal(1.5f, m.Cells[0].X);
            var trai = m.Cells[1];
            Assert.Equal(-1.5f, trai.X);
            Assert.Equal(0.25f, trai.Y);        // Y là trục SÂU — soi gương ngang không đụng tới
            Assert.Equal(2, trai.Row);
            Assert.Equal("CungBinh", trai.Troop);
            Assert.Equal("43", trai.VisualId);
        }

        [Fact]
        public void MirrorHorizontal_Khong_Nhan_Doi_O_Nam_Giua()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0), Cell(0.005f, 0f, 0), Cell(1f, 0f, 0)));
            m.MirrorHorizontal();

            Assert.Equal(4, m.Cells.Count);     // 2 ô giữa (giữ nguyên) + ô phải + đúng 1 bản gương
            Assert.Equal(2, m.Cells.Count(c => Math.Abs(c.X) < FormationEditModel.CenterEpsilon));
            Assert.Equal(1, m.Cells.Count(c => Math.Abs(c.X + 1f) < 1e-6f));
        }

        [Fact]
        public void MirrorHorizontal_Bam_Bao_Nhieu_Lan_Cung_Ra_Mot_Ket_Qua()
        {
            // Nút "đối xứng" mà mỗi lần bấm lại nhân đôi quân là loại lỗi phát hiện quá muộn.
            var m = FormationEditModel.Open(Dto(Cell(1f, 0f, 0), Cell(2f, 0.5f, 1), Cell(0f, 0f, 0)));
            m.MirrorHorizontal();
            var mot_lan = m.Cells.Select(c => (c.X, c.Y, c.Row)).ToList();

            m.MirrorHorizontal();
            m.MirrorHorizontal();
            Assert.Equal(mot_lan, m.Cells.Select(c => (c.X, c.Y, c.Row)).ToList());
        }

        [Fact]
        public void MirrorHorizontal_Doi_Dau_Ca_EX_Nhung_Khong_Dung_EY()
        {
            var c = Cell(1.5f, 0f, 0);
            c.EX = 0.75f; c.EY = -0.6f;
            var m = FormationEditModel.Open(Dto(c));
            m.MirrorHorizontal();

            Assert.Equal(-0.75f, m.Cells[1].EX);
            Assert.Equal(-0.6f, m.Cells[1].EY);
        }

        // ---------- 6. dàn đều ----------

        [Fact]
        public void SpreadEvenly_Chia_Deu_Khoang_Giua_Va_Giu_Nguyen_Hai_Dau()
        {
            var m = FormationEditModel.Open(Dto(
                Cell(0f, 0f, 0), Cell(0.3f, 0f, 0), Cell(0.4f, 0f, 0), Cell(3f, 0f, 0)));
            m.SpreadEvenly();

            Assert.Equal(new[] { 0f, 1f, 2f, 3f }, m.Cells.Select(c => c.X).ToArray());
        }

        [Fact]
        public void SpreadEvenly_Khong_Tron_Hai_Hang_Khac_Nhau()
        {
            var m = FormationEditModel.Open(Dto(
                Cell(0f, 0f, 0), Cell(0.1f, 0f, 0), Cell(2f, 0f, 0),
                Cell(10f, 0f, 1), Cell(11.9f, 0f, 1), Cell(14f, 0f, 1)));
            m.SpreadEvenly();

            Near(1f, m.Cells[1].X);      // hàng 0 chia đều trong [0, 2]
            Near(12f, m.Cells[4].X);     // hàng 1 chia đều trong [10, 14]
        }

        [Fact]
        public void SpreadEvenly_Hang_Duoi_Ba_O_Thi_Khong_Co_Gi_De_Chia()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0), Cell(5f, 0f, 0)));
            m.SpreadEvenly();

            Assert.Equal(new[] { 0f, 5f }, m.Cells.Select(c => c.X).ToArray());
            Assert.False(m.Dirty);       // không nhích ô nào thì không được sinh bước hoàn tác rỗng
        }

        [Fact]
        public void SpreadEvenly_O_The_Chien_Thi_Chia_Tren_EX()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0), Cell(0.2f, 0f, 0), Cell(4f, 0f, 0)));
            m.TheChien = true;
            m.SpreadEvenly();

            Near(2f, m.Cells[1].EX.Value);
            Assert.Equal(0.2f, m.Cells[1].X);    // thế chờ không đụng tới
            Assert.Null(m.Cells[0].EX);          // hai đầu không bị ghim EX vô cớ
        }

        // ---------- 7. hoàn tác ----------

        [Fact]
        public void Undo_Lui_Duoc_25_Buoc_Lien_Tiep()
        {
            var m = FormationEditModel.Open(null);
            for (int i = 0; i < 25; i++) m.AddCell(i, 0f, 0);
            Assert.Equal(25, m.Cells.Count);

            for (int i = 25; i > 0; i--)
            {
                Assert.Equal(i, m.Cells.Count);
                m.Undo();
            }
            Assert.Empty(m.Cells);
            Assert.False(m.Dirty);
            Assert.False(m.CanUndo);

            m.Undo();                    // hết bước rồi vẫn bấm tiếp: không được nổ
            Assert.Empty(m.Cells);
        }

        [Fact]
        public void Undo_Mot_Cu_Keo_Nhieu_Frame_Chi_Ton_Dung_Mot_Buoc()
        {
            // Kéo chuột gọi MoveSelected mỗi frame; mỗi lần gọi là một bước thì ngăn xếp đầy
            // trong một giây và nút Hoàn tác thành vô dụng.
            var m = Open3();
            m.Selected = 1;
            for (int i = 1; i <= 10; i++) m.MoveSelected(i * 0.1f, 0f, false);
            Near(1f, m.Cells[1].X);

            m.Undo();
            Assert.Equal(0f, m.Cells[1].X);      // về đúng chỗ TRƯỚC khi kéo
            Assert.False(m.Dirty);
        }

        [Fact]
        public void Undo_Keo_Sang_O_Khac_La_Mot_Buoc_Rieng()
        {
            var m = Open3();
            m.Selected = 0; m.MoveSelected(-5f, 0f, false);
            m.Selected = 2; m.MoveSelected(5f, 0f, false);

            m.Undo();
            Assert.Equal(1f, m.Cells[2].X);      // ô 2 về chỗ cũ
            Assert.Equal(-5f, m.Cells[0].X);     // ô 0 vẫn giữ thay đổi trước đó

            m.Undo();
            Assert.Equal(-1f, m.Cells[0].X);
            Assert.False(m.Dirty);
        }

        [Fact]
        public void Undo_Doi_The_Roi_Keo_Tiep_Cung_La_Buoc_Rieng()
        {
            var m = Open3();
            m.Selected = 0;
            m.MoveSelected(2f, 0f, false);       // thế chờ
            m.TheChien = true;
            m.MoveSelected(3f, 0f, false);       // thế chiến — KHÔNG được gộp chung với bước trên

            m.Undo();
            Assert.Null(m.Cells[0].EX);          // bỏ đúng EX vừa sinh
            Assert.Equal(2f, m.Cells[0].X);      // vẫn giữ lần dời ở thế chờ
        }

        [Fact]
        public void Undo_Khoi_Phuc_Ca_O_Dang_Chon()
        {
            var m = Open3();
            m.Selected = 1;
            m.RemoveSelected();
            Assert.Equal(2, m.Cells.Count);

            m.Undo();
            Assert.Equal(3, m.Cells.Count);
            Assert.Equal(1, m.Selected);         // con trỏ quay lại đúng ô vừa xoá
            Assert.Equal(0f, m.Cells[1].X);
        }

        [Fact]
        public void Undo_Lui_Duoc_Ca_Soi_Guong_Va_Dan_Deu()
        {
            var m = FormationEditModel.Open(Dto(Cell(1f, 0f, 0), Cell(2f, 0f, 0), Cell(9f, 0f, 0)));
            m.MirrorHorizontal();
            int sau_guong = m.Cells.Count;
            m.SpreadEvenly();

            m.Undo();
            Assert.Equal(sau_guong, m.Cells.Count);
            Assert.Equal(new[] { 1f, 2f, 9f }, m.Cells.Take(3).Select(c => c.X).ToArray());

            m.Undo();
            Assert.Equal(new[] { 1f, 2f, 9f }, m.Cells.Select(c => c.X).ToArray());
            Assert.False(m.Dirty);
        }

        // ---------- 8. vòng tròn kín qua file ----------

        [Fact]
        public void Vong_Tron_Kin_ToDto_ToJson_Load_Ra_Dung_Du_Lieu()
        {
            var goc = Dto(
                Cell(-1f, 0f, 0, "KyBinh", "43"),
                Cell(1f, 0f, 0),
                Cell(0f, 0.5f, 1));
            goc.Cells[1].Neo = true;
            goc.Cells[2].Scale = 1.25f;
            goc.Cells[2].Weight = 2f;
            goc.Cells[2].SpriteCols = 4;
            goc.Cells[2].SpriteRows = 3;

            var m = FormationEditModel.Open(goc);
            m.Selected = 1; m.TheChien = true;
            m.MoveSelected(0.7f, -0.6f, true);          // sinh EX/EY bám lưới
            m.TheChien = false;
            m.AddCell(2f, 0f, 1);

            var lib = new FormationLibraryDto();
            lib.Formations.Add(m.ToDto());
            string json = FormationLoader.ToJson(lib);

            string dir = Path.Combine(Path.GetTempPath(), "ctxd_fem_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, FormationLoader.FileName), json);
                var spec = FormationLoader.Load(dir).Get("thu");

                Assert.NotNull(spec);
                Assert.Equal("Thử", spec.Name);
                Assert.Equal(m.Cells.Count, spec.Cells.Count);
                for (int i = 0; i < m.Cells.Count; i++)
                {
                    var a = m.Cells[i];
                    var b = spec.Cells[i];
                    Assert.Equal(a.X, b.X);
                    Assert.Equal(a.Y, b.Y);
                    Assert.Equal(a.EX, b.Ex);
                    Assert.Equal(a.EY, b.Ey);
                    Assert.Equal(a.Row, b.Row);
                    Assert.Equal(a.Neo, b.Neo);
                    Assert.Equal(a.Troop, b.Troop?.ToString());
                    Assert.Equal(a.VisualId, b.VisualId);
                    Assert.Equal(a.Scale, b.Scale);
                    Assert.Equal(a.SpriteCols, b.SpriteCols);
                    Assert.Equal(a.SpriteRows, b.SpriteRows);
                    Assert.Equal(a.Weight, b.Weight);
                }
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Open_Roi_ToDto_Khong_Danh_Roi_Mot_Truong_Nao_Cua_O()
        {
            // Chống trôi kiểu Đợt 2: thêm trường thứ 13 vào FormationCellDto mà quên chép trong
            // FormationEditModel.CloneCell thì test này ĐỎ ngay, chứ không âm thầm mất dữ liệu.
            var goc = new FormationCellDto
            {
                X = 1.25f, Y = -0.5f, EX = 0.75f, EY = -0.6f, Row = 3, Neo = true,
                Troop = "CungBinh", VisualId = "43", Scale = 1.4f,
                SpriteCols = 4, SpriteRows = 3, Weight = 2.5f,
            };
            var fields = typeof(FormationCellDto).GetFields();
            Assert.Equal(12, fields.Length);

            var mac_dinh = new FormationCellDto();
            foreach (var f in fields)
                Assert.False(Equals(f.GetValue(goc), f.GetValue(mac_dinh)),
                    $"dữ liệu thử để '{f.Name}' ở giá trị mặc định — trường này KHÔNG thật sự được kiểm");

            var back = FormationEditModel.Open(Dto(goc)).ToDto().Cells[0];
            Assert.NotSame(goc, back);
            foreach (var f in fields)
                Assert.True(Equals(f.GetValue(goc), f.GetValue(back)),
                    $"Open/ToDto đánh rơi trường '{f.Name}'");
        }

        // ---------- 9. đánh dấu ĐÃ LƯU ----------
        //
        //  Trước đây `Dirty` chỉ sạch khi hoàn tác về hết, nên lưu xong cửa sổ vẫn treo chấm
        //  "● chưa lưu" — chỉ báo mà nói dối một lần thì người dùng thôi không nhìn nó nữa.

        [Fact]
        public void MarkSaved_Xong_Thi_Het_Bao_Chua_Luu()
        {
            var m = Open3();
            m.Selected = 0;
            m.MoveSelected(-2f, 0f, false);
            Assert.True(m.Dirty);

            m.MarkSaved();

            Assert.False(m.Dirty);
        }

        [Fact]
        public void MarkSaved_KHONG_Xoa_Lich_Su_Hoan_Tac()
        {
            // Lưu rồi vẫn phải lùi lại được: đây chính là lý do không được "lưu" bằng cách
            // ToDto → Open (đường vòng đó quét sạch ngăn xếp hoàn tác).
            var m = Open3();
            m.Selected = 0;
            m.MoveSelected(-2f, 0f, false);
            m.MarkSaved();

            Assert.True(m.CanUndo);
            m.Undo();
            Assert.Equal(-1f, m.Cells[0].X);
        }

        [Fact]
        public void Sua_Tiep_Sau_Khi_Luu_Thi_Ban_Lai()
        {
            var m = Open3();
            m.MarkSaved();
            m.AddCell(3f, 0f, 0);

            Assert.True(m.Dirty);
        }

        [Fact]
        public void Hoan_Tac_Ve_Dung_Diem_Da_Luu_Thi_Sach_Tro_Lai()
        {
            var m = Open3();
            m.AddCell(3f, 0f, 0);
            m.MarkSaved();               // điểm lưu nằm GIỮA lịch sử, không phải ở đầu
            m.AddCell(4f, 0f, 0);
            Assert.True(m.Dirty);

            m.Undo();

            Assert.False(m.Dirty);       // về đúng nội dung đã ghi ra đĩa
            Assert.Equal(4, m.Cells.Count);
        }

        [Fact]
        public void Hoan_Tac_LUI_QUA_Diem_Da_Luu_Thi_Ban_Tro_Lai()
        {
            // Trên đĩa là bản 4 ô; lùi về bản 3 ô thì trong RAM lại KHÁC đĩa — vẫn phải báo bẩn.
            var m = Open3();
            m.AddCell(3f, 0f, 0);
            m.MarkSaved();

            m.Undo();

            Assert.Equal(3, m.Cells.Count);
            Assert.True(m.Dirty);
        }

        [Fact]
        public void Lich_Su_Tran_Roi_Hoan_Tac_Het_Van_Phai_Bao_Ban()
        {
            // Ngăn xếp chỉ giữ UndoDepth (64) bước. Đẩy 84 bước — quá 20 bước — rồi lùi hết sạch thì
            // KHÔNG thể về bản gốc, và báo "sạch" ở đây là mất dữ liệu trong im lặng.
            var m = FormationEditModel.Open(null);
            for (int i = 0; i < FormationEditModel.UndoDepth + 20; i++) m.AddCell(i, 0f, 0);
            while (m.CanUndo) m.Undo();

            Assert.True(m.Dirty);
            Assert.NotEmpty(m.Cells);            // đúng là chưa về được bản gốc (0 ô)
        }

        // ---------- 10. sửa phần ĐẦU đội hình tại chỗ ----------
        //
        //  Muốn đổi Id/Tên/hệ số thưởng mà phải đi vòng ToDto → Open thì mỗi lần gõ một phím là
        //  XOÁ SẠCH lịch sử hoàn tác của cả đội hình đang xếp dở.

        [Fact]
        public void Sua_Phan_Dau_KHONG_Dung_Toi_Lich_Su_Hoan_Tac_Cua_O()
        {
            var m = Open3();
            m.Selected = 0;
            m.MoveSelected(-2f, 0f, false);      // một bước hoàn tác về ô

            m.SetId("moi");
            m.SetName("Tên Mới");
            m.SetDesc("Mô tả mới");

            Assert.Equal("moi", m.Id);
            Assert.Equal("Tên Mới", m.Name);
            Assert.Equal("Mô tả mới", m.Desc);

            // Lùi hết: ô phải về đúng chỗ cũ, tức bước hoàn tác của ô vẫn còn nguyên.
            while (m.CanUndo) m.Undo();
            Assert.Equal(-1f, m.Cells[0].X);
        }

        [Fact]
        public void Sua_Phan_Dau_Lam_Ban_Va_Hoan_Tac_Duoc()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            Assert.False(m.Dirty);

            m.SetName("Cánh Cung");

            Assert.True(m.Dirty);
            m.Undo();
            Assert.Equal("Thử", m.Name);
            Assert.False(m.Dirty);
        }

        [Fact]
        public void Go_Nhieu_Phim_Vao_CUNG_Mot_O_Nhap_Chi_Ton_MOT_Buoc_Hoan_Tac()
        {
            // Ô nhập của IMGUI gọi lại mỗi phím gõ. Không gộp thì gõ một cái tên là ngăn xếp 64
            // bước bay sạch, y hệt chuyện cú kéo chuột gọi MoveSelected mỗi frame.
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            foreach (var s in new[] { "C", "Cá", "Cán", "Cánh" }) m.SetName(s);

            m.Undo();

            Assert.Equal("Thử", m.Name);
            Assert.False(m.CanUndo);
        }

        [Fact]
        public void Doi_Sang_O_Nhap_KHAC_La_Mot_Buoc_Rieng()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            m.SetName("Tên");
            m.SetDesc("Mô tả");

            m.Undo();
            Assert.Equal("Tên", m.Name);         // chỉ lùi ô Mô tả
            Assert.Null(m.Desc);

            m.Undo();
            Assert.Equal("Thử", m.Name);
        }

        [Fact]
        public void Gan_Lai_Dung_Gia_Tri_Cu_Thi_KHONG_Lam_Ban()
        {
            // Tab vẽ lại mỗi frame và gán ngược giá trị vào mô hình; không chặn ở đây thì cửa sổ
            // báo "chưa lưu" ngay khi vừa mở ra, chưa ai chạm vào gì.
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            for (int i = 0; i < 5; i++)
            {
                m.SetId("thu");
                m.SetName("Thử");
                m.SetDesc(null);
                foreach (var ten in FormationEditModel.MultFieldNames) m.SetMult(ten, m.GetMult(ten));
            }

            Assert.False(m.Dirty);
            Assert.False(m.CanUndo);
        }

        [Fact]
        public void He_So_Thuong_Doc_Ghi_Duoc_Theo_Ten_Truong()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            foreach (var ten in FormationEditModel.MultFieldNames)
                Assert.Equal(1.0, m.GetMult(ten));     // mặc định 1.0 = không thưởng

            Assert.True(m.SetMult("NormalAtkMult", 1.2));
            Assert.True(m.SetMult("tacticdefmult", 0.8));   // khớp tên không phân biệt hoa thường

            Assert.Equal(1.2, m.GetMult("NormalAtkMult"));
            Assert.Equal(0.8, m.GetMult("TacticDefMult"));
            Assert.Equal(1.2, m.ToDto().NormalAtkMult);
            Assert.Equal(0.8, m.ToDto().TacticDefMult);
        }

        [Fact]
        public void He_So_Thuong_Ten_La_Thi_Tu_Choi_Chu_Khong_Nuot_Im_Lang()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            Assert.False(m.SetMult("NormalAtkMuIt", 1.5));
            Assert.False(m.SetMult(null, 1.5));
            Assert.False(m.Dirty);
            Assert.True(double.IsNaN(m.GetMult("khong-co-truong-nay")));
        }

        [Fact]
        public void Ten_He_So_Thuong_Khop_Voi_Bang_Mo_Ta()
        {
            // Bảng mô tả là NGUỒN DUY NHẤT của nhãn và giá trị mặc định; danh sách tên ở mô hình
            // chỉ được phép trỏ TỚI nó. Đổi tên trường trong bảng mà quên ở đây thì đỏ ngay.
            var spec = ConfigSchema.Get("formation");
            Assert.NotNull(spec);
            Assert.Equal(4, FormationEditModel.MultFieldNames.Count);
            foreach (var ten in FormationEditModel.MultFieldNames)
            {
                var f = spec.Field(ten);
                Assert.True(f != null, $"'{ten}' không có trong bảng mô tả đội hình");
                Assert.Equal(FieldKind.Number, f.Kind);
            }
        }

        [Fact]
        public void Open_Roi_ToDto_Khong_Danh_Roi_Mot_Truong_Nao_Cua_PHAN_DAU()
        {
            // Cùng loại canh với test ô ở trên, nhưng cho phần đầu: thêm trường vào FormationDto
            // mà quên chép trong CloneHeader thì mất dữ liệu của người dùng trong im lặng.
            var goc = new FormationDto
            {
                Id = "thu", Name = "Thử", Desc = "mô tả",
                NormalAtkMult = 1.1, NormalDefMult = 1.2, TacticAtkMult = 1.3, TacticDefMult = 1.4,
                FavouredTroops = new List<string> { "CungBinh" },
                Cells = { new FormationCellDto { X = 1f } },
            };
            var fields = typeof(FormationDto).GetFields();
            Assert.Equal(9, fields.Length);          // 3 chữ + 4 hệ số + FavouredTroops + Cells

            var mac_dinh = new FormationDto();
            foreach (var f in fields)
                Assert.False(Equals(f.GetValue(goc), f.GetValue(mac_dinh)),
                    $"dữ liệu thử để '{f.Name}' ở giá trị mặc định — trường này KHÔNG thật sự được kiểm");

            var back = FormationEditModel.Open(goc).ToDto();
            Assert.NotSame(goc, back);
            Assert.Equal(goc.Id, back.Id);
            Assert.Equal(goc.Name, back.Name);
            Assert.Equal(goc.Desc, back.Desc);
            Assert.Equal(goc.NormalAtkMult, back.NormalAtkMult);
            Assert.Equal(goc.NormalDefMult, back.NormalDefMult);
            Assert.Equal(goc.TacticAtkMult, back.TacticAtkMult);
            Assert.Equal(goc.TacticDefMult, back.TacticDefMult);
            Assert.Equal(goc.FavouredTroops, back.FavouredTroops);
            Assert.NotSame(goc.FavouredTroops, back.FavouredTroops);
            Assert.Equal(goc.Cells.Count, back.Cells.Count);
        }

        // ---------- 11. sửa TỪNG TRƯỜNG của ô ----------
        //
        //  Cái bẫy: `m.Cells[0].Troop = "CungBinh"` ĐỔI THẬT, nhưng không qua ngăn xếp hoàn tác và
        //  không bật cờ bẩn — nút Lưu vẫn xám, chấm "● chưa lưu" vẫn tắt, đóng cửa sổ là mất sạch
        //  trong im lặng. Tab chỉ được sửa ô qua các hàm dưới đây, và đây là chỗ khoá chúng lại.

        /// <summary>Với MỖI trường của ô: đặt một giá trị khác giá trị đang có thì PHẢI bật cờ bẩn
        /// và PHẢI lùi lại được. Đây là chốt canh "không trường nào lọt lưới".</summary>
        [Fact]
        public void Dat_Bat_Ky_Truong_Nao_Cua_O_Cung_Lam_Ban_Va_Hoan_Tac_Duoc()
        {
            foreach (var ten in FormationEditModel.CellFieldNames)
            {
                var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
                m.Selected = 0;
                Assert.False(m.Dirty);

                Assert.True(DatThu(m, ten), $"'{ten}' không có hàm đặt nào nhận — tab sẽ phải gõ thẳng vào Cells[i]");
                Assert.True(m.Dirty, $"đặt '{ten}' xong mà cờ bẩn KHÔNG bật — nút Lưu vẫn xám, đóng cửa sổ là mất trắng");
                Assert.True(m.CanUndo, $"đặt '{ten}' xong mà không lùi lại được");

                m.Undo();
                Assert.False(m.Dirty, $"lùi bước đặt '{ten}' xong mà vẫn báo bẩn");
            }
        }

        /// <summary>Đặt một giá trị KHÁC mặc định cho trường <paramref name="ten"/>, đúng hàm theo kiểu.</summary>
        static bool DatThu(FormationEditModel m, string ten)
        {
            switch (ten)
            {
                case "X": case "Y": case "EX": case "EY":  return m.SetCellNumber(ten, 1.5f);
                case "Scale":                              return m.SetCellNumber(ten, 1.25f);
                case "Weight":                             return m.SetCellNumber(ten, 2f);
                case "Row": case "SpriteCols": case "SpriteRows": return m.SetCellInt(ten, 3);
                case "Neo":                                return m.SetCellBool(ten, true);
                case "Troop":                              return m.SetCellText(ten, "CungBinh");
                case "VisualId":                           return m.SetCellText(ten, "43");
                default:                                   return false;
            }
        }

        [Fact]
        public void Toa_Do_Hieu_Luc_The_Chien_Roi_Ve_X_Y_Khi_Chua_Khai_EX_EY()
        {
            // Tab vẽ ô ở thế đang xem VÀ vẽ bóng mờ ở thế còn lại, nên luật rơi-về này phải nằm ở
            // mô hình. Chép tay sang mã vẽ là hai bản có cơ hội lệch nhau.
            var c = new FormationCellDto { X = 1.5f, Y = -0.25f };
            Assert.Equal(1.5f, FormationEditModel.ToaDoX(c, false));
            Assert.Equal(-0.25f, FormationEditModel.ToaDoY(c, false));
            Assert.Equal(1.5f, FormationEditModel.ToaDoX(c, true));      // chưa khai EX → rơi về X
            Assert.Equal(-0.25f, FormationEditModel.ToaDoY(c, true));

            c.EX = -2f; c.EY = -0.75f;
            Assert.Equal(-2f, FormationEditModel.ToaDoX(c, true));
            Assert.Equal(-0.75f, FormationEditModel.ToaDoY(c, true));
            Assert.Equal(1.5f, FormationEditModel.ToaDoX(c, false));     // thế chờ không đọc EX
            Assert.Equal(0f, FormationEditModel.ToaDoX(null, true));     // ô rác không được làm sập cửa sổ
        }

        [Fact]
        public void Danh_Sach_Ten_Truong_Cua_O_PHU_DU_12_Truong_Cua_DTO_Va_Khop_Bang_Mo_Ta()
        {
            // Chống trôi: thêm trường thứ 13 vào FormationCellDto mà quên hàm đặt thì tab sửa được
            // một trường mà mô hình không hay biết → mất dữ liệu trong im lặng. Đỏ ngay ở đây.
            var dto = typeof(FormationCellDto).GetFields().Select(f => f.Name).OrderBy(s => s).ToArray();
            Assert.Equal(dto, FormationEditModel.CellFieldNames.OrderBy(s => s).ToArray());

            var spec = ConfigSchema.Get("cell");
            Assert.NotNull(spec);
            foreach (var ten in FormationEditModel.CellFieldNames)
                Assert.True(spec.Field(ten) != null, $"'{ten}' không có trong bảng mô tả ô");
        }

        [Fact]
        public void Dat_Lai_Dung_Gia_Tri_Cu_Thi_KHONG_Lam_Ban()
        {
            // Tab vẽ lại mỗi frame và gán ngược giá trị vào mô hình; không chặn thì cửa sổ báo
            // "chưa lưu" ngay khi vừa bấm vào một ô, chưa ai sửa gì.
            var c = Cell(1f, -0.5f, 2, "CungBinh", "43");
            c.Neo = true; c.Scale = 1.5f; c.Weight = 2f; c.SpriteCols = 4; c.SpriteRows = 1;
            c.EX = 0.5f; c.EY = -0.25f;
            var m = FormationEditModel.Open(Dto(c));
            m.Selected = 0;

            for (int i = 0; i < 3; i++)
            {
                m.SetCellNumber("X", 1f); m.SetCellNumber("Y", -0.5f);
                m.SetCellNumber("EX", 0.5f); m.SetCellNumber("EY", -0.25f);
                m.SetCellNumber("Scale", 1.5f); m.SetCellNumber("Weight", 2f);
                m.SetCellInt("Row", 2); m.SetCellInt("SpriteCols", 4); m.SetCellInt("SpriteRows", 1);
                m.SetCellBool("Neo", true);
                m.SetCellText("Troop", "CungBinh"); m.SetCellText("VisualId", "43");
            }

            Assert.False(m.Dirty);
            Assert.False(m.CanUndo);
        }

        [Fact]
        public void Chua_Chon_O_Nao_Thi_Moi_Ham_Dat_Deu_Tu_Choi_Va_Khong_Lam_Ban()
        {
            foreach (int sel in new[] { -1, 99 })
            {
                var m = Open3();
                m.Selected = sel;
                Assert.False(m.SetCellNumber("X", 5f));
                Assert.False(m.SetCellInt("Row", 5));
                Assert.False(m.SetCellBool("Neo", true));
                Assert.False(m.SetCellText("Troop", "KyBinh"));
                Assert.False(m.ClearCellNumber("EX"));
                Assert.False(m.Dirty);
            }
        }

        [Fact]
        public void Ten_Truong_La_Hoac_Sai_KIEU_Thi_Tu_Choi_Chu_Khong_Nuot_Im_Lang()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            m.Selected = 0;

            Assert.False(m.SetCellNumber("khong-co-truong-nay", 1f));
            Assert.False(m.SetCellNumber(null, 1f));
            Assert.False(m.SetCellNumber("Row", 1f));         // Row là số NGUYÊN, không phải số thực
            Assert.False(m.SetCellInt("X", 1));               // X là số thực, không phải số nguyên
            Assert.False(m.SetCellBool("Troop", true));
            Assert.False(m.SetCellText("Row", "3"));
            Assert.False(m.Dirty);
        }

        [Fact]
        public void Khop_Ten_Truong_KHONG_Phan_Biet_Hoa_Thuong()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            m.Selected = 0;
            Assert.True(m.SetCellText("troop", "KyBinh"));
            Assert.True(m.SetCellInt("ROW", 4));
            Assert.Equal("KyBinh", m.Cells[0].Troop);
            Assert.Equal(4, m.Cells[0].Row);
        }

        [Fact]
        public void Go_Nhieu_Phim_Vao_CUNG_Mot_Truong_Cua_O_Chi_Ton_MOT_Buoc_Hoan_Tac()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            m.Selected = 0;
            foreach (var s in new[] { "4", "43", "431", "43" }) m.SetCellText("VisualId", s);

            m.Undo();

            Assert.Null(m.Cells[0].VisualId);
            Assert.False(m.CanUndo);
        }

        [Fact]
        public void Doi_Sang_TRUONG_KHAC_Cua_Cung_O_La_Mot_Buoc_Rieng()
        {
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            m.Selected = 0;
            m.SetCellText("Troop", "CungBinh");
            m.SetCellInt("Row", 5);

            m.Undo();
            Assert.Equal(0, m.Cells[0].Row);
            Assert.Equal("CungBinh", m.Cells[0].Troop);       // chỉ lùi trường Row

            m.Undo();
            Assert.Null(m.Cells[0].Troop);
            Assert.False(m.Dirty);
        }

        [Fact]
        public void Sua_Truong_Cua_O_KHAC_Cung_La_Mot_Buoc_Rieng()
        {
            var m = Open3();
            m.Selected = 0; m.SetCellInt("Row", 7);
            m.Selected = 2; m.SetCellInt("Row", 7);

            m.Undo();
            Assert.Equal(0, m.Cells[2].Row);
            Assert.Equal(7, m.Cells[0].Row);                  // ô 0 giữ nguyên thay đổi trước đó
        }

        [Fact]
        public void Chuoi_Rong_Quy_Ve_Null_De_File_Khong_Co_Truong_Rong()
        {
            // `"Troop": ""` trông y như dữ liệu hỏng với người đọc file bằng mắt — mà chủ dự án
            // sửa formations.json bằng tay.
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0, "KyBinh")));
            m.Selected = 0;
            Assert.True(m.SetCellText("Troop", ""));
            Assert.Null(m.Cells[0].Troop);

            Assert.True(m.SetCellText("VisualId", ""));       // vốn đã null: đặt lại rỗng = không đổi
            Assert.Null(m.Cells[0].VisualId);
            m.Undo();
            Assert.Equal("KyBinh", m.Cells[0].Troop);
            Assert.False(m.CanUndo);                          // lần đặt VisualId rỗng không sinh bước nào
        }

        [Fact]
        public void Dat_EX_EY_Roi_Bo_Trong_Lai_Duoc_Va_Chi_Hai_Truong_Do_Bo_Trong_Duoc()
        {
            var m = FormationEditModel.Open(Dto(Cell(1f, 0f, 0)));
            m.Selected = 0;

            Assert.True(m.SetCellNumber("EX", -0.5f));
            Assert.True(m.SetCellNumber("EY", -0.75f));
            Assert.Equal(-0.5f, m.Cells[0].EX);
            Assert.Equal(-0.75f, m.Cells[0].EY);
            Assert.Equal(1f, m.Cells[0].X);                   // thế chờ không bị đụng tới

            Assert.True(m.ClearCellNumber("EX"));
            Assert.Null(m.Cells[0].EX);
            Assert.Equal(-0.75f, m.Cells[0].EY);              // bỏ trống một cái không kéo theo cái kia

            // 10 trường còn lại KHÔNG có nghĩa "bỏ trống" — 0 là một chỗ đứng thật, không phải trống.
            foreach (var ten in FormationEditModel.CellFieldNames)
                if (ten != "EX" && ten != "EY")
                    Assert.False(m.ClearCellNumber(ten), $"'{ten}' không được phép bỏ trống");
        }

        [Fact]
        public void Bo_Trong_EX_Khi_Von_Da_Trong_Thi_Khong_Lam_Ban()
        {
            var m = FormationEditModel.Open(Dto(Cell(1f, 0f, 0)));
            m.Selected = 0;
            Assert.True(m.ClearCellNumber("EX"));
            Assert.True(m.ClearCellNumber("EY"));
            Assert.False(m.Dirty);
            Assert.False(m.CanUndo);
        }

        [Fact]
        public void Dat_Truong_Cua_O_Roi_Ghi_Ra_File_Thi_Ra_Dung_Gia_Tri()
        {
            // Vòng tròn kín cho A1: sửa qua hàm đặt → ToDto → ToJson → Load phải ra đúng thứ vừa gõ.
            var m = FormationEditModel.Open(Dto(Cell(0f, 0f, 0)));
            m.Selected = 0;
            m.SetCellText("Troop", "CungBinh");
            m.SetCellText("VisualId", "43");
            m.SetCellInt("Row", 2);
            m.SetCellInt("SpriteCols", 4);
            m.SetCellInt("SpriteRows", 1);
            m.SetCellBool("Neo", true);
            m.SetCellNumber("Scale", 1.5f);
            m.SetCellNumber("Weight", 2.5f);
            m.SetCellNumber("EX", 0.5f);
            m.SetCellNumber("EY", -0.5f);

            var lib = new FormationLibraryDto();
            lib.Formations.Add(m.ToDto());
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_fem_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, FormationLoader.FileName), FormationLoader.ToJson(lib));
                var o = FormationLoader.Load(dir).Get("thu").Cells[0];

                Assert.Equal(Ctxd.Battle.Sim.TroopType.CungBinh, o.Troop);
                Assert.Equal("43", o.VisualId);
                Assert.Equal(2, o.Row);
                Assert.Equal(4, o.SpriteCols);
                Assert.Equal(1, o.SpriteRows);
                Assert.True(o.Neo);
                Assert.Equal(1.5f, o.Scale);
                Assert.Equal(2.5f, o.Weight);
                Assert.Equal(0.5f, o.Ex);
                Assert.Equal(-0.5f, o.Ey);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Undo_Khoi_Phuc_Ca_Phan_Dau_Lan_O_Trong_MOT_Buoc()
        {
            // Ảnh chụp phải gồm CẢ phần đầu, nếu không thì lùi một bước xong tên đội hình vẫn là
            // tên mới mà các ô đã về chỗ cũ — nửa nạc nửa mỡ, không ai đoán nổi đang ở trạng thái nào.
            var m = Open3();
            m.SetName("Trước");
            m.MarkSaved();

            m.SetName("Sau");
            m.AddCell(9f, 0f, 0);

            m.Undo();
            Assert.Equal(3, m.Cells.Count);
            Assert.Equal("Sau", m.Name);

            m.Undo();
            Assert.Equal("Trước", m.Name);
            Assert.False(m.Dirty);
        }
    }
}
