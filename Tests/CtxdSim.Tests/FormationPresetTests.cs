using System;
using System.Collections.Generic;
using Xunit;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>4 dáng enum cũ tái hiện bằng ô có toạ độ — công thức phải khớp BattleSideField.cs:190-202.</summary>
    public class FormationPresetTests
    {
        const float Bow = 0.55f, Wing = 2.4f;

        static FormationSpec Spec(string id, int rows, int groups)
            => FormationPresets.Build(id, rows, groups, Bow, Wing).ToSpec(null);

        [Fact]
        public void HangNgang_Trai_Deu_Quanh_Truc_Giua()
        {
            var s = Spec("hangngang", 2, 3);
            Assert.Equal(6, s.Cells.Count);
            // hàng 0: X = gi - (n-1)/2 → -1, 0, 1
            Assert.Equal(-1f, s.Cells[0].X, 4);
            Assert.Equal( 0f, s.Cells[1].X, 4);
            Assert.Equal( 1f, s.Cells[2].X, 4);
            Assert.Equal(0f, s.Cells[0].Y, 4);
            Assert.Null(s.Cells[0].Ex);          // không đổi thế
            Assert.Equal(0, s.Cells[0].Row);
            Assert.Equal(1, s.Cells[3].Row);
        }

        [Fact]
        public void CanhCung_Chi_CONG_O_THE_CHIEN_Con_The_Cho_Van_Thang()
        {
            var s = Spec("canhcung", 1, 3);
            // thế chờ: thẳng hàng, y hệt HangNgang
            for (int i = 0; i < 3; i++) Assert.Equal(0f, s.Cells[i].Y, 4);
            // thế chiến: parabol, tâm nhô về phía địch (âm)
            // mid = 1; t = (gi-mid)/max(1,mid) → -1, 0, 1;  EY = -Bow*(1-t²)
            Assert.Equal(0f,    s.Cells[0].Ey.Value, 4);
            Assert.Equal(-Bow,  s.Cells[1].Ey.Value, 4);
            Assert.Equal(0f,    s.Cells[2].Ey.Value, 4);
            Assert.Equal(s.Cells[1].X, s.Cells[1].Ex.Value, 4);   // EX = X (không lệch ngang)
        }

        [Fact]
        public void CanhTrai_Va_CanhPhai_La_O_NEO_Hai_Ben_Hong()
        {
            var trai = Spec("canhtrai", 1, 3);
            var phai = Spec("canhphai", 1, 3);

            foreach (var c in trai.Cells) { Assert.True(c.Neo); Assert.Equal(-Wing, c.X, 4); }
            foreach (var c in phai.Cells) { Assert.True(c.Neo); Assert.Equal( Wing, c.X, 4); }
            // các nhóm xếp lùi dần: Y = gi * 0.8
            Assert.Equal(0f,   trai.Cells[0].Y, 4);
            Assert.Equal(0.8f, trai.Cells[1].Y, 4);
            Assert.Equal(1.6f, trai.Cells[2].Y, 4);
        }

        [Fact]
        public void All_Sinh_Du_Bon_Preset()
        {
            var all = FormationPresets.All(4, 3);
            Assert.Equal(4, all.Count);
            Assert.Contains(all, f => f.Id == "hangngang");
            Assert.Contains(all, f => f.Id == "canhcung");
            Assert.Contains(all, f => f.Id == "canhtrai");
            Assert.Contains(all, f => f.Id == "canhphai");
        }

        [Fact]
        public void Preset_Dung_Duoc_Ngay_Qua_FromCells()
        {
            var rows = FormationBuilder.FromCells(Spec("canhcung", 2, 3), 12000, TroopType.CungBinh);
            Assert.Equal(2, rows.Count);
            Assert.Equal(3, rows[0].Groups.Count);
            Assert.Equal(-Bow, rows[0].Groups[1].Ey.Value, 4);
            Assert.Equal(12000, rows[0].Soldiers + rows[1].Soldiers);
        }

        // ── I3: khoá đúng hai hành vi mà Task 7 sinh ra để bảo vệ ─────────────────

        [Fact]
        public void CanhCung_HANG_SAU_Cung_Mang_The_Cong_Vi_No_Se_Don_Len_Tuyen_Dau()
        {
            // Chống "tối ưu" chỉ gắn EX/EY cho hàng 0: trong game hàng sau dồn lên tuyến đầu
            // sẽ đứng thẳng đơ — đúng cái hồi quy Task 7 tồn tại để chặn.
            var s = Spec("canhcung", 4, 3);
            Assert.Equal(12, s.Cells.Count);
            var last = s.Cells.GetRange(9, 3);                 // hàng CUỐI
            Assert.All(last, c => Assert.Equal(3, c.Row));
            Assert.Equal(0f,   last[0].Ey.Value, 4);
            Assert.Equal(-Bow, last[1].Ey.Value, 4);
            Assert.Equal(0f,   last[2].Ey.Value, 4);
        }

        [Fact]
        public void Canh_Luon_MOT_Cot_Du_Truyen_Nhieu_Hang()
        {
            // rowCount = wing ? 1 : rows — cánh là MỘT cột bên hông, rows không nhân số ô lên.
            Assert.Equal(3, Spec("canhtrai", 4, 3).Cells.Count);
            Assert.Equal(3, Spec("canhphai", 4, 3).Cells.Count);
            Assert.All(Spec("canhtrai", 4, 3).Cells, c => Assert.Equal(0, c.Row));
        }

        // ── I2: logic gộp — đây là chỗ MẤT DỮ LIỆU người dùng, phải có lưới ───────

        [Fact]
        public void Merge_GIU_Doi_Hinh_Nguoi_Dung_Soan_Tay()
        {
            var existing = new List<FormationDto> { new FormationDto { Id = "muiten", Name = "Mũi Tên Xung Phá" } };
            var merged = FormationPresets.MergePresets(FormationPresets.All(4, 3), existing,
                                                       out var overwritten, out var kept);
            Assert.Equal(5, merged.Count);
            Assert.Contains(merged, f => f.Id == "muiten");
            Assert.Empty(overwritten);
            Assert.Equal(new[] { "muiten" }, kept);
        }

        [Fact]
        public void Merge_Preset_THANG_Ban_Cu_Cung_Id_Nhung_Phai_BAO_RO()
        {
            var existing = new List<FormationDto> { new FormationDto { Id = "canhcung", Name = "bản người dùng chỉnh" } };
            var merged = FormationPresets.MergePresets(FormationPresets.All(4, 3), existing,
                                                       out var overwritten, out var kept);
            Assert.Equal(4, merged.Count);
            Assert.Equal("Cánh Cung", merged.Find(f => f.Id == "canhcung").Name);   // preset thắng...
            Assert.Equal(new[] { "canhcung" }, overwritten);                        // ...nhưng KHÔNG im lặng
            Assert.Empty(kept);
        }

        [Fact]
        public void Merge_Existing_Null_Hoac_Rong_Khong_No()
        {
            Assert.Equal(4, FormationPresets.MergePresets(FormationPresets.All(4, 3), null, out _, out _).Count);
            Assert.Equal(4, FormationPresets.MergePresets(FormationPresets.All(4, 3),
                                                          new List<FormationDto>(), out _, out _).Count);
        }

        // ── C1: file là TÀI LIỆU CHO NGƯỜI sửa tay, không phải định dạng máy ──────

        [Fact]
        public void Json_Ghi_Ra_De_NGUOI_Doc_Mot_Dong_Moi_O_Khong_Rac_Mac_Dinh()
        {
            var dto = new FormationLibraryDto();
            dto.Formations.AddRange(FormationPresets.All(2, 3));
            string json = FormationLoader.ToJson(dto);

            // trường "0 = mặc định" trông y như dữ liệu hỏng với người không biết quy ước → không được ghi
            Assert.DoesNotContain("\"Scale\"", json);
            Assert.DoesNotContain("\"Weight\"", json);
            Assert.DoesNotContain("\"SpriteCols\"", json);
            Assert.DoesNotContain("\"SpriteRows\"", json);
            Assert.DoesNotContain("\"VisualId\"", json);
            Assert.DoesNotContain("\"NormalAtkMult\"", json);
            Assert.DoesNotContain("null", json);
            Assert.DoesNotContain("-0.0", json);      // số 0 âm cũng trông như dữ liệu hỏng

            // mỗi ô đúng MỘT dòng: 2 hàng×3 ô ×2 đội hình thẳng + 3 ô ×2 đội hình cánh = 18
            int cellLines = 0;
            foreach (var line in json.Split('\n'))
            {
                string t = line.Trim();
                if (!t.StartsWith("{ \"X\"")) continue;
                cellLines++;
                Assert.EndsWith("}", t.TrimEnd(','));   // mở và đóng trên CÙNG một dòng
            }
            Assert.Equal(18, cellLines);
            Assert.EndsWith("\n", json);                // newline cuối file

            // phần tử null cuối danh sách không được để lại dấu phẩy thừa làm hỏng file
            var lung = new FormationLibraryDto();
            lung.Formations.Add(FormationPresets.Build("canhcung", 1, 3));
            lung.Formations.Add(null);
            Assert.Single(Wire.Deserialize<FormationLibraryDto>(FormationLoader.ToJson(lung)).Formations);

            // và bỏ bớt trường mặc định KHÔNG được làm mất nghĩa: nạp lại phải y nguyên
            var back = Wire.Deserialize<FormationLibraryDto>(json);
            Assert.Equal(4, back.Formations.Count);
            Assert.Equal(-Bow, back.Formations.Find(f => f.Id == "canhcung").Cells[1].EY.Value, 4);
            Assert.True(back.Formations.Find(f => f.Id == "canhtrai").Cells[0].Neo);
            Assert.Equal(1.0, back.Formations[0].NormalAtkMult, 4);   // mặc định 1.0 sống lại đúng
        }
    }
}
