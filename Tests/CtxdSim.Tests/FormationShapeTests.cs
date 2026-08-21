using System.Collections.Generic;
using Xunit;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Hình dáng đội hình là DATA từ thư viện (Server/data/formations.json) — server bake toạ độ vào ô,
    /// client chỉ đặt quân theo Ox/Oy/Ex/Ey/Neo trong snapshot. Enum RowShape đã bỏ 2026-08-20.
    /// Các test này chốt bốn điều: (1) toạ độ preset trong FILE THẬT đúng bằng hằng số của công thức
    /// render cũ (bowDepth 0.55, wingOffset 2.4, bước dọc cánh 0.8) — hình không đổi sau migration;
    /// (2) toạ độ + cờ Free sống qua wire tới client; (3) ảo ảnh sao chép NGUYÊN đội hình bản gốc;
    /// (4) data cũ còn khai RowShape bị bỏ qua an toàn, không sập, không nuốt thành hình cong.
    /// </summary>
    public class FormationShapeTests
    {
        static readonly FormationLibrary Lib = ScenarioLoader.LoadFormations();

        static Combatant Build(GeneralDto dto, out BattleRunner runner)
        {
            var c = dto.ToCombatant(Faction.Offense, "off0", Lib);
            var setup = new BattleSetup { Seed = 1 };
            setup.OffenseLineup.Add(c);
            setup.DefenseLineup.Add(new GeneralDto { Id = "d", Troop = "KyBinh", TroopCapacity = 9000 }.ToCombatant(Faction.Defense, "def0"));
            runner = new BattleRunner(setup); runner.Begin();
            return c;
        }

        [Fact]
        public void CanhCung_4x3_Toa_Do_Dung_Hang_So_Cong_Thuc_Cu()
        {
            var c = Build(new GeneralDto { Id = "guanyu", Troop = "KyBinh", TroopCapacity = 16043, FormationId = "canhcung" }, out _);

            Assert.Equal(4, c.Formation.Count);
            foreach (var row in c.Formation)
            {
                Assert.True(row.Free);
                Assert.Equal(3, row.Groups.Count);
                Assert.Equal(-1f, row.Groups[0].Ox);
                Assert.Equal(0f, row.Groups[1].Ox);
                Assert.Equal(1f, row.Groups[2].Ox);
                Assert.Equal(-0.55f, row.Groups[1].Ey!.Value);   // bowDepth cũ — tâm hàng nhô lên khi giao tranh
                Assert.Equal(0f, row.Groups[0].Ey!.Value);       // biên đứng yên
            }
        }

        [Fact]
        public void CanhCung3_Ba_Hang_Va_EngageRows_Toi_Wire()
        {
            var c = Build(new GeneralDto { Id = "hoangtrung", Troop = "CungBinh", TroopCapacity = 20000, Rows = 3,
                                           FormationId = "canhcung3", EngageRows = 2 }, out var runner);
            Assert.Equal(3, c.Formation.Count);
            Assert.Equal(-0.55f, c.Formation[0].Groups[1].Ey!.Value);

            var back = Wire.Deserialize<BattleSnapshot>(Wire.Serialize(BattleSnapshot.From(runner.State)));
            var snap = back.Offense.Queue[0];
            Assert.Equal(2, snap.EngageRows);
            Assert.Equal(3, snap.Formation.Count);
            Assert.True(snap.Formation[0].Free);
            Assert.Equal(-0.55f, snap.Formation[0].Groups[1].Ey!.Value);
        }

        [Fact]
        public void TachCanh_Neo_Hai_Ben_Dung_Hang_So_Cu_Va_Song_Qua_Wire()
        {
            var c = Build(new GeneralDto { Id = "zhangfei", Troop = "ThuongBinh", TroopCapacity = 13770, FormationId = "tachcanh" }, out var runner);

            Assert.Equal(4, c.Formation.Count);
            Assert.Equal(3, c.Formation[0].Groups.Count);
            Assert.Equal(3, c.Formation[1].Groups.Count);

            // cánh neo tuyệt đối, đúng hằng số cũ: wingOffset ±2.4, bước dọc 0.8
            var trai = c.Formation[2];
            Assert.Equal(2, trai.Groups.Count);
            Assert.All(trai.Groups, g => Assert.True(g.Neo));
            Assert.Equal(-2.4f, trai.Groups[0].Ox); Assert.Equal(0f, trai.Groups[0].Oy);
            Assert.Equal(-2.4f, trai.Groups[1].Ox); Assert.Equal(0.8f, trai.Groups[1].Oy);
            var phai = c.Formation[3];
            Assert.All(phai.Groups, g => Assert.True(g.Neo));
            Assert.Equal(2.4f, phai.Groups[0].Ox);
            Assert.Equal(2.4f, phai.Groups[1].Ox); Assert.Equal(0.8f, phai.Groups[1].Oy);

            var back = Wire.Deserialize<BattleSnapshot>(Wire.Serialize(BattleSnapshot.From(runner.State)));
            var rows = back.Offense.Queue[0].Formation;
            Assert.True(rows[2].Free);
            Assert.True(rows[2].Groups[0].Neo);
            Assert.Equal(-2.4f, rows[2].Groups[0].Ox);
            Assert.Equal(0.8f, rows[3].Groups[1].Oy);
        }

        [Fact]
        public void Phantom_Sao_Chep_Nguyen_Doi_Hinh_Thu_Vien()
        {
            // Ảo ảnh (CopyArmy) từng dựng lại bằng Uniform() — với tướng thư viện là mất sạch hình.
            // Sau khi bỏ enum, ClonePhantom deep-copy cấu trúc: hàng Free + toạ độ ô phải y bản gốc.
            var setup = new BattleSetup { Seed = 1 };
            setup.OffenseLineup.Add(new GeneralDto { Id = "h", Troop = "KyBinh", TroopCapacity = 9000 }.ToCombatant(Faction.Offense, "off0"));
            setup.DefenseLineup.Add(new GeneralDto { Id = "guanyu", Troop = "KyBinh", TroopCapacity = 16043, FormationId = "canhcung" }
                .ToCombatant(Faction.Defense, "def0", Lib));
            var session = new BattleSession(setup); session.Begin();
            session.CopyArmy(Faction.Defense, PhantomKind.Normal, 1);

            var phantom = session.Snapshot().Defense.Queue.Find(x => x.Id != "def0" && x.DisplayName.Contains("Ảo"));
            Assert.NotNull(phantom);
            Assert.Equal(4, phantom.Formation.Count);
            foreach (var row in phantom.Formation)
            {
                Assert.True(row.Free);
                Assert.Equal(3, row.Groups.Count);
            }
            Assert.Equal(-0.55f, phantom.Formation[0].Groups[1].Ey!.Value);
        }

        [Fact]
        public void Data_Cu_Con_Khai_RowShape_Bi_Bo_Qua_An_Toan()
        {
            // Như server đọc một file JSON cũ: key RowShape/RowShapes vẫn parse được (property bẫy còn
            // giữ chỗ), nhưng KHÔNG tạo style, KHÔNG dựng hàng cong — quân dàn lưới thường, không sập.
            var dto = Wire.Deserialize<GeneralDto>(
                @"{ ""Id"": ""x"", ""Troop"": ""KyBinh"", ""TroopCapacity"": 9000, ""Rows"": 2,
                    ""RowShape"": ""CanhCung"", ""RowShapes"": [ ""CanhTrai"", ""CanhPhai"" ] }");
            var c = Build(dto, out _);

            Assert.Null(c.Style);                    // dáng hàng không còn là một thứ style mang nổi
            Assert.Equal(2, c.Formation.Count);
            foreach (var row in c.Formation) Assert.False(row.Free);   // lưới mặc định, không phải thư viện
        }
    }
}
