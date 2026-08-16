using Xunit;
using Ctxd.Battle.Sim;

namespace Ctxd.Tests
{
    /// <summary>Thư viện đội hình data-driven — thay enum RowShape bằng ô có toạ độ.</summary>
    public class FormationLibraryTests
    {
        [Fact]
        public void Library_Tra_Duoc_Theo_Id_Khong_Phan_Biet_Hoa_Thuong()
        {
            var lib = new FormationLibrary();
            lib.Add(new FormationSpec { Id = "muiten", Name = "Mũi Tên" });

            Assert.Equal(1, lib.Count);
            Assert.Equal("Mũi Tên", lib.Get("muiten").Name);
            Assert.Equal("Mũi Tên", lib.Get("MuiTen").Name);
            Assert.Null(lib.Get("khongco"));
            Assert.Null(lib.Get(null));
        }

        [Fact]
        public void Library_Bo_Qua_Spec_Rong_Va_Thieu_Id()
        {
            var lib = new FormationLibrary();
            lib.Add(null);
            lib.Add(new FormationSpec { Id = "" });
            Assert.Equal(0, lib.Count);
        }

        [Fact]
        public void Cell_Mac_Dinh_Deu_La_Khong_Khai()
        {
            var c = new FormationCell();
            Assert.Equal(0f, c.X);
            Assert.Equal(0f, c.Y);
            Assert.Null(c.Ex);
            Assert.Null(c.Ey);
            Assert.False(c.Neo);
            Assert.Null(c.Troop);        // null = lấy binh chủng của tướng
            Assert.Equal(0f, c.Weight);  // 0 = chia đều
        }

        [Fact]
        public void Group_Mac_Dinh_Khong_Co_Offset()
        {
            var g = new Group();
            Assert.Equal(0f, g.Ox);
            Assert.Equal(0f, g.Oy);
            Assert.False(g.Neo);
            Assert.Null(g.Ex);
            Assert.Null(g.Ey);
            Assert.False(new Row().Free);   // hàng dựng kiểu cũ KHÔNG phải data-driven
        }

        [Fact]
        public void FormationSpec_He_So_Thuong_Mac_Dinh_La_1()
        {
            var s = new FormationSpec();
            Assert.Equal(1f, s.NormalAtkMult);
            Assert.Equal(1f, s.NormalDefMult);
            Assert.Equal(1f, s.TacticAtkMult);
            Assert.Equal(1f, s.TacticDefMult);
            Assert.Empty(s.Cells);
        }
    }
}
