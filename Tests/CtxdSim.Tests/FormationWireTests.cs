using Xunit;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;

namespace Ctxd.Tests
{
    /// <summary>Offset đội hình đi được ra wire, và KHÔNG làm phình JSON của đội hình cũ.</summary>
    public class FormationWireTests
    {
        [Fact]
        public void Offset_Song_Sot_Qua_Round_Trip()
        {
            var spec = new FormationSpec { Id = "w" };
            spec.Cells.Add(new FormationCell { X = -1.25f, Y = 0.5f, Row = 0, Ex = -0.75f, Ey = -0.6f });
            spec.Cells.Add(new FormationCell { X = 2.4f, Y = 0f, Row = 0, Neo = true });

            var rows = FormationBuilder.FromCells(spec, 4000, TroopType.KyBinh);
            var snap = new RowSnapshot { Free = rows[0].Free };
            foreach (var g in rows[0].Groups)
                snap.Groups.Add(new GroupSnapshot
                {
                    Troop = g.Troop, MaxSoldiers = g.MaxSoldiers, Soldiers = g.Soldiers,
                    SpriteCols = g.SpriteCols, SpriteRows = g.SpriteRows, Scale = g.Scale, VisualId = g.VisualId,
                    Ox = g.Ox, Oy = g.Oy, Neo = g.Neo, Ex = g.Ex, Ey = g.Ey,
                });

            var back = Wire.Deserialize<RowSnapshot>(Wire.Serialize(snap));

            Assert.True(back.Free);            // cờ data-driven phải sống sót qua wire
            Assert.Equal(-1.25f, back.Groups[0].Ox);
            Assert.Equal(0.5f,   back.Groups[0].Oy);
            Assert.Equal(-0.75f, back.Groups[0].Ex);
            Assert.Equal(-0.6f,  back.Groups[0].Ey);
            Assert.False(back.Groups[0].Neo);
            Assert.True(back.Groups[1].Neo);
            Assert.Null(back.Groups[1].Ex);
        }

        [Fact]
        public void Doi_Hinh_Cu_Khong_Sinh_Them_Mot_Ky_Tu_Nao_Tren_Wire()
        {
            // Chống hồi quy quan trọng nhất: thêm trường KHÔNG được làm phình gói tin cũ.
            var snap = new GroupSnapshot
            {
                Troop = TroopType.ThuongBinh, MaxSoldiers = 100, Soldiers = 100,
                SpriteCols = 3, SpriteRows = 2, Scale = 1f,
            };
            string json = Wire.Serialize(snap);

            Assert.DoesNotContain("\"Ox\"", json);
            Assert.DoesNotContain("\"Oy\"", json);
            Assert.DoesNotContain("\"Neo\"", json);
            Assert.DoesNotContain("\"Ex\"", json);
            Assert.DoesNotContain("\"Ey\"", json);

            // hàng dựng kiểu cũ cũng không được sinh thêm khoá nào
            Assert.DoesNotContain("\"Free\"", Wire.Serialize(new RowSnapshot()));
        }
    }
}
