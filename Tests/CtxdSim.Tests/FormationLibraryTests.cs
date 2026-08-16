using System.Collections.Generic;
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

        static FormationSpec ChuV()
        {
            var s = new FormationSpec { Id = "chuv", Name = "Chữ V" };
            s.Cells.Add(new FormationCell { X = -1f, Y = 0f,    Row = 0 });
            s.Cells.Add(new FormationCell { X =  0f, Y = -0.8f, Row = 0 });
            s.Cells.Add(new FormationCell { X =  1f, Y = 0f,    Row = 0 });
            s.Cells.Add(new FormationCell { X = -0.5f, Y = 1f,  Row = 1, Troop = TroopType.CungBinh });
            s.Cells.Add(new FormationCell { X =  0.5f, Y = 1f,  Row = 1, Troop = TroopType.CungBinh });
            return s;
        }

        [Fact]
        public void FromCells_Gom_O_Theo_Hang_Logic_Va_Giu_Thu_Tu()
        {
            var rows = FormationBuilder.FromCells(ChuV(), 10000, TroopType.ThuongBinh);

            Assert.Equal(2, rows.Count);
            Assert.True(rows[0].Free);        // hàng dựng từ thư viện → client dùng toạ độ
            Assert.True(rows[1].Free);
            Assert.Equal(3, rows[0].Groups.Count);
            Assert.Equal(2, rows[1].Groups.Count);
            // ô cùng hàng giữ đúng thứ tự khai báo
            Assert.Equal(-1f, rows[0].Groups[0].Ox);
            Assert.Equal(0f,  rows[0].Groups[1].Ox);
            Assert.Equal(1f,  rows[0].Groups[2].Ox);
            Assert.Equal(-0.8f, rows[0].Groups[1].Oy);
            // binh chủng: ô không khai → của tướng; ô khai → theo ô
            Assert.Equal(TroopType.ThuongBinh, rows[0].Groups[0].Troop);
            Assert.Equal(TroopType.CungBinh,   rows[1].Groups[0].Troop);
        }

        [Fact]
        public void FromCells_Hang_Logic_Sap_Xep_Tang_Dan_Du_Khai_Lon_Xon()
        {
            var s = new FormationSpec { Id = "lonxon" };
            s.Cells.Add(new FormationCell { X = 0f, Row = 2 });
            s.Cells.Add(new FormationCell { X = 1f, Row = 0 });
            s.Cells.Add(new FormationCell { X = 2f, Row = 1 });

            var rows = FormationBuilder.FromCells(s, 3000, TroopType.KyBinh);

            Assert.Equal(3, rows.Count);
            Assert.Equal(1f, rows[0].Groups[0].Ox);   // Row 0
            Assert.Equal(2f, rows[1].Groups[0].Ox);   // Row 1
            Assert.Equal(0f, rows[2].Groups[0].Ox);   // Row 2
        }

        [Fact]
        public void FromCells_Khong_Khai_Weight_Chia_Binh_GIONG_HET_FromLayout()
        {
            // Chống hồi quy: đường mới không được đổi cách chia binh so với đường cũ.
            const int total = 10000;
            var layout = new List<List<TroopType>>
            {
                new List<TroopType> { TroopType.ThuongBinh, TroopType.ThuongBinh, TroopType.ThuongBinh },
                new List<TroopType> { TroopType.ThuongBinh, TroopType.ThuongBinh },
            };
            var cu = FormationBuilder.FromLayout(layout, total);

            var spec = new FormationSpec { Id = "y-het" };
            spec.Cells.Add(new FormationCell { Row = 0 });
            spec.Cells.Add(new FormationCell { Row = 0 });
            spec.Cells.Add(new FormationCell { Row = 0 });
            spec.Cells.Add(new FormationCell { Row = 1 });
            spec.Cells.Add(new FormationCell { Row = 1 });
            var moi = FormationBuilder.FromCells(spec, total, TroopType.ThuongBinh);

            Assert.Equal(cu.Count, moi.Count);
            for (int r = 0; r < cu.Count; r++)
                for (int g = 0; g < cu[r].Groups.Count; g++)
                    Assert.Equal(cu[r].Groups[g].MaxSoldiers, moi[r].Groups[g].MaxSoldiers);
        }

        [Fact]
        public void FromCells_O_Neo_Va_The_Chien_Len_Group()
        {
            var s = new FormationSpec { Id = "neo" };
            s.Cells.Add(new FormationCell { X = -2.4f, Y = 0f, Row = 0, Neo = true });
            s.Cells.Add(new FormationCell { X = 0f, Y = 0f, Row = 0, Ex = 0f, Ey = -0.55f });

            var rows = FormationBuilder.FromCells(s, 2000, TroopType.KyBinh);

            Assert.True(rows[0].Groups[0].Neo);
            Assert.Null(rows[0].Groups[0].Ex);
            Assert.False(rows[0].Groups[1].Neo);
            Assert.Equal(-0.55f, rows[0].Groups[1].Ey);
        }

        [Fact]
        public void FromCells_O_De_Len_Style_Cua_Tuong()
        {
            var s = new FormationSpec { Id = "de" };
            s.Cells.Add(new FormationCell { Row = 0 });                                          // theo style
            s.Cells.Add(new FormationCell { Row = 0, Scale = 1.5f, VisualId = "43",
                                           SpriteCols = 1, SpriteRows = 1 });                    // ô đè
            var style = new GroupStyle { Scale = 1.1f, VisualId = "10", SpriteCols = 3, SpriteRows = 2 };

            var rows = FormationBuilder.FromCells(s, 2000, TroopType.KyBinh, style);

            Assert.Equal(1.1f, rows[0].Groups[0].Scale);
            Assert.Equal("10", rows[0].Groups[0].VisualId);
            Assert.Equal(1.5f, rows[0].Groups[1].Scale);
            Assert.Equal("43", rows[0].Groups[1].VisualId);
            Assert.Equal(1, rows[0].Groups[1].SpriteCols);
        }

        [Fact]
        public void FromCells_Spec_Rong_Tra_Ve_Rong_Khong_Nem_Loi()
        {
            Assert.Empty(FormationBuilder.FromCells(null, 1000, TroopType.KyBinh));
            Assert.Empty(FormationBuilder.FromCells(new FormationSpec { Id = "x" }, 1000, TroopType.KyBinh));
        }

        [Fact]
        public void FromCells_Weight_Chia_Binh_Theo_Ti_Trong_Va_Tong_Luon_Khop()
        {
            var s = new FormationSpec { Id = "lech" };
            s.Cells.Add(new FormationCell { Row = 0, Weight = 3f });
            s.Cells.Add(new FormationCell { Row = 0, Weight = 1f });

            var rows = FormationBuilder.FromCells(s, 8000, TroopType.KyBinh);

            int a = rows[0].Groups[0].MaxSoldiers, b = rows[0].Groups[1].MaxSoldiers;
            Assert.Equal(8000, a + b);                 // tổng KHÔNG được rơi rụng
            Assert.Equal(6000, a);
            Assert.Equal(2000, b);
        }

        [Fact]
        public void FromCells_Weight_Khai_Mot_Phan_Thi_O_Con_Lai_Tinh_La_1()
        {
            var s = new FormationSpec { Id = "monot" };
            s.Cells.Add(new FormationCell { Row = 0, Weight = 2f });
            s.Cells.Add(new FormationCell { Row = 0 });              // = 1

            var rows = FormationBuilder.FromCells(s, 3000, TroopType.KyBinh);

            Assert.Equal(3000, rows[0].Groups[0].MaxSoldiers + rows[0].Groups[1].MaxSoldiers);
            Assert.Equal(2000, rows[0].Groups[0].MaxSoldiers);
            Assert.Equal(1000, rows[0].Groups[1].MaxSoldiers);
        }

        [Fact]
        public void FromCells_Moi_O_Luon_Co_It_Nhat_1_Quan()
        {
            var s = new FormationSpec { Id = "tihon" };
            for (int i = 0; i < 10; i++) s.Cells.Add(new FormationCell { Row = 0 });

            var rows = FormationBuilder.FromCells(s, 3, TroopType.KyBinh);

            foreach (var g in rows[0].Groups) Assert.True(g.MaxSoldiers >= 1);
        }

        [Fact]
        public void GeneralDto_FormationId_Dung_Thu_Vien_Thay_Cho_Duong_Cu()
        {
            var lib = new FormationLibrary();
            lib.Add(ChuV());

            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "gv", Troop = "ThuongBinh", TroopCapacity = 10000, Rows = 4, FormationId = "chuv",
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Equal("chuv", c.FormationId);
            Assert.Equal(2, c.Formation.Count);             // đội hình quyết số hàng, KHÔNG phải Rows=4
            Assert.Equal(2, c.Rows);
            Assert.Equal(-0.8f, c.Formation[0].Groups[1].Oy);
            Assert.Equal(10000, c.MaxTroops);
        }

        [Fact]
        public void FormationId_Tro_Sai_Thi_Roi_Ve_Duong_Cu_Khong_Nem_Loi()
        {
            var lib = new FormationLibrary();
            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "sai", Troop = "KyBinh", TroopCapacity = 9000, Rows = 3, FormationId = "khongton_tai",
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Equal(3, c.Rows);            // giữ nguyên Rows khai tay
            Assert.Empty(c.Formation);          // BattleRunner.BuildSide sẽ dựng uniform như cũ
        }

        [Fact]
        public void Khong_Khai_FormationId_Thi_Hanh_Vi_Y_Het_Truoc_Day()
        {
            var dto = new Ctxd.Server.GeneralDto { Id = "cu", Troop = "KyBinh", TroopCapacity = 9000, Rows = 2 };
            var c = dto.ToCombatant(Faction.Offense, "off0");

            Assert.Null(c.FormationId);
            Assert.Null(c.Style);
            Assert.Empty(c.Formation);
            Assert.Equal(2, c.Rows);
        }
    }
}
