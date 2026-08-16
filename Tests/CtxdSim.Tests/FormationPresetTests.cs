using System;
using Xunit;
using Ctxd.Battle.Sim;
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
    }
}
