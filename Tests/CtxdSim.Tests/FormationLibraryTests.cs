using System;
using System.Collections.Generic;
using System.IO;
using Xunit;
using Ctxd.Battle.Sim;

namespace Ctxd.Tests
{
    /// <summary>Thư viện đội hình data-driven — ô có toạ độ là đường khai hình dáng DUY NHẤT (enum dáng hàng đã bỏ).</summary>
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

        // ── Task 6: hệ số thưởng chỉ số của đội hình ──────────────────────────────

        [Fact]
        public void Doi_Hinh_Nhan_He_So_Len_Chi_So_Tuong()
        {
            var spec = ChuV();
            spec.NormalAtkMult = 1.10f;
            spec.NormalDefMult = 0.95f;
            var lib = new FormationLibrary();
            lib.Add(spec);

            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "b", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "chuv",
                NormalAtk = 600, NormalDef = 400, TacticAtk = 500, TacticDef = 300,
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Equal(660, c.Stats.NormalAtk, 3);
            Assert.Equal(380, c.Stats.NormalDef, 3);
            Assert.Equal(500, c.Stats.TacticAtk, 3);   // không khai → giữ nguyên
            Assert.Equal(300, c.Stats.TacticDef, 3);
        }

        [Fact]
        public void He_So_1_Thi_Chi_So_Khong_Doi()
        {
            var lib = new FormationLibrary();
            lib.Add(ChuV());   // mọi Mult = 1
            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "n", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "chuv", NormalAtk = 600,
            };
            Assert.Equal(600, dto.ToCombatant(Faction.Offense, "off0", lib).Stats.NormalAtk, 3);
        }

        [Fact]
        public void Duong_Thu_Vien_VAN_Giu_Thien_Phu_Va_Khac_Che()
        {
            // Bất biến sống còn: nhánh thư viện phải chạy qua FinishCombatant. Nếu ai đó sửa
            // nhánh này mà quên gọi, tướng sẽ MẤT SẠCH thiên phú địa hình + khắc chế — im lặng.
            var lib = new FormationLibrary();
            lib.Add(ChuV());
            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "tp", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "chuv",
                TerrainBonus = new Dictionary<string, double> { { "City", 0.25 } },
                CounterVsTroop = new Dictionary<string, double> { { "CungBinh", 0.15 } },
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.NotNull(c.TerrainBonus);
            Assert.Equal(0.25, c.TerrainBonus[(int)Terrain.City], 3);
            Assert.NotNull(c.CounterVsTroop);
            Assert.Equal(0.15, c.CounterVsTroop[(int)TroopType.CungBinh], 3);
        }

        [Fact]
        public void He_So_Nho_Hon_Hoac_Bang_0_Coi_Nhu_Khong_Khai()
        {
            var spec = ChuV();
            spec.NormalAtkMult = 0f;      // người soạn gõ 0 với ý "không thưởng"
            spec.NormalDefMult = -2f;     // gõ nhầm dấu
            var lib = new FormationLibrary();
            lib.Add(spec);
            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "z", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "chuv",
                NormalAtk = 600, NormalDef = 400,
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Equal(600, c.Stats.NormalAtk, 3);   // KHÔNG bị xoá về 0
            Assert.Equal(400, c.Stats.NormalDef, 3);   // KHÔNG bị lật dấu
        }

        [Fact]
        public void FormationId_Thang_Deputy_Va_Giu_Nguyen_Doi_Hinh()
        {
            var lib = new FormationLibrary();
            lib.Add(ChuV());
            var sc = new Ctxd.Server.ScenarioDto();
            sc.Offense.Add(new Ctxd.Server.GeneralDto
            {
                Id = "cd", Troop = "KyBinh", TroopCapacity = 9000, Rows = 4, FormationId = "chuv",
                Deputy = new Ctxd.Server.GeneralDto { Id = "pho", Troop = "ThuongBinh", TroopCapacity = 4000 },
            });
            var setup = sc.ToSetup(lib);

            Assert.Single(setup.OffenseLineup);                        // phó tướng bị bỏ qua
            Assert.Equal(2, setup.OffenseLineup[0].Formation.Count);   // đội hình thư viện còn nguyên
            Assert.True(setup.OffenseLineup[0].Formation[0].Free);
        }

        [Fact]
        public void Khong_Khai_FormationId_Thi_Deputy_Van_Tach_Nhu_Cu()
        {
            // Chống hồi quy: dữ liệu hiện có (scenario.json — Triệu Vân + Quan Bình) không được đổi.
            var sc = new Ctxd.Server.ScenarioDto();
            sc.Offense.Add(new Ctxd.Server.GeneralDto
            {
                Id = "zv", Troop = "KyBinh", TroopCapacity = 12000, Rows = 4,
                Deputy = new Ctxd.Server.GeneralDto { Id = "qb", Troop = "ThuongBinh", TroopCapacity = 4000 },
            });
            var setup = sc.ToSetup();

            Assert.Equal(2, setup.OffenseLineup.Count);   // vẫn tách thành 2 đơn vị
            Assert.Equal(3, setup.OffenseLineup[0].Rows); // chủ tướng mất 1 hàng cho phó
            Assert.Equal(1, setup.OffenseLineup[1].Rows);
        }

        // ── Bản vá cuối: chấm dứt ba đường "nói dối trong im lặng" ────────────────

        [Fact]
        public void Cells_Rong_Thi_KHONG_Nhan_Nhan_Va_KHONG_An_He_So()
        {
            // Bẫy hạng nhất: người config tạo đội hình mới rất hay bắt đầu bằng "Cells": [].
            // Lúc đó FromCells ra 0 hàng, BattleRunner dựng khối vuông uniform — nếu vẫn gán
            // FormationId + nhân hệ số thì tướng ăn thưởng của đội hình nó KHÔNG hề đứng.
            var lib = new FormationLibrary();
            lib.Add(new FormationSpec { Id = "rong", Name = "Chưa xếp ô nào", NormalAtkMult = 2f, TacticAtkMult = 2f });

            var dto = new Ctxd.Server.GeneralDto
            {
                Id = "r", Troop = "KyBinh", TroopCapacity = 9000, Rows = 3, FormationId = "rong",
                NormalAtk = 600, TacticAtk = 500,
            };
            var c = dto.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Null(c.FormationId);                 // gói tin KHÔNG được mang nhãn đội hình không vẽ ra
            Assert.Empty(c.Formation);                  // rơi hẳn về đường cũ (BuildSide dựng uniform)
            Assert.Equal(3, c.Rows);                    // giữ nguyên Rows khai tay
            Assert.Equal(600, c.Stats.NormalAtk, 3);    // KHÔNG ăn hệ số thưởng
            Assert.Equal(500, c.Stats.TacticAtk, 3);
        }

        [Fact]
        public void Doi_Hinh_Chi_Toan_O_Null_Cung_Roi_Ve_Duong_Cu()
        {
            // Cùng một căn bệnh, lối vào khác: ô hỏng bị FromCells lọc sạch → vẫn ra 0 hàng.
            var spec = new FormationSpec { Id = "hong", NormalDefMult = 3f };
            spec.Cells.Add(null);
            var lib = new FormationLibrary();
            lib.Add(spec);

            var c = new Ctxd.Server.GeneralDto
            {
                Id = "h", Troop = "KyBinh", TroopCapacity = 9000, Rows = 2, FormationId = "hong", NormalDef = 400,
            }.ToCombatant(Faction.Offense, "off0", lib);

            Assert.Null(c.FormationId);
            Assert.Empty(c.Formation);
            Assert.Equal(400, c.Stats.NormalDef, 3);
        }

        [Fact]
        public void Add_Keu_To_Khi_Thieu_Id_Trung_Id_Hoac_Muc_Rong()
        {
            // Đè trùng Id trong im lặng = người soạn chép-dán đội hình, quên đổi Id, rồi ngồi
            // tự hỏi vì sao bản mình sửa không có tác dụng.
            var w = new List<string>();
            var lib = new FormationLibrary();
            lib.Add(new FormationSpec { Id = "a", Name = "bản 1" }, w);
            lib.Add(new FormationSpec { Id = "A", Name = "bản 2" }, w);   // trùng (không phân biệt hoa thường)
            lib.Add(new FormationSpec { Name = "quên Id" }, w);
            lib.Add(null, w);

            Assert.Equal(1, lib.Count);
            Assert.Equal("bản 2", lib.Get("a").Name);                     // bản SAU thắng, đúng như tài liệu
            Assert.Equal(3, w.Count);
            Assert.Contains(w, s => s.Contains("TRÙNG") && s.Contains("A"));
            Assert.Contains(w, s => s.Contains("THIẾU Id"));
            Assert.Contains(w, s => s.Contains("rỗng"));
        }

        [Fact]
        public void Add_Khong_Truyen_Warnings_Thi_Van_Im_Lang_Nhu_Cu()
        {
            var lib = new FormationLibrary();
            lib.Add(null);
            lib.Add(new FormationSpec { Id = "" });
            lib.Add(new FormationSpec { Id = "x" });
            lib.Add(new FormationSpec { Id = "x" });
            Assert.Equal(1, lib.Count);
        }

        [Fact]
        public void Loader_GOM_Canh_Bao_Binh_Chung_Go_Sai_Va_Trung_Id()
        {
            // Khoá đường dây file → warnings. Trước bản vá, LoadFormations() truyền null nên
            // "BoBinh" (TroopType KHÔNG có giá trị này — bộ binh là ThuongBinh) im lặng hoàn toàn.
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_form_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, Ctxd.Server.FormationLoader.FileName), @"{
  // bình luận // trong file — tài liệu hứa là đọc được (Newtonsoft bỏ qua)
  ""Formations"": [
    { ""Id"": ""a"", ""FavouredTroops"": [ ""BoBinh"" ], ""Cells"": [ { ""X"": 0.0, ""Y"": 0.0, ""Row"": 0, ""Troop"": ""BoBinh"" } ] },
    { ""Id"": ""a"", ""Cells"": [ { ""X"": 1.0, ""Y"": 0.0, ""Row"": 0 } ] }
  ]
}");
                var w = new List<string>();
                var lib = Ctxd.Server.FormationLoader.Load(dir, w);

                Assert.Equal(1, lib.Count);
                Assert.Contains(w, s => s.Contains("BoBinh") && s.Contains("binh chủng"));
                Assert.Contains(w, s => s.Contains("FavouredTroops"));
                Assert.Contains(w, s => s.Contains("TRÙNG"));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Deputy_TU_Khai_FormationId_Thi_Khong_Nhan_Nhan_Va_Khong_An_He_So()
        {
            // Vế còn hở: chủ tướng đi đường cũ nên phó tướng VẪN được tách — mà phó tướng luôn
            // bị dựng lại thành 1 hàng uniform, nên nhãn + hệ số thưởng của nó là lời nói dối.
            var spec = ChuV();
            spec.NormalAtkMult = 2f;
            var lib = new FormationLibrary();
            lib.Add(spec);

            var sc = new Ctxd.Server.ScenarioDto();
            sc.Offense.Add(new Ctxd.Server.GeneralDto
            {
                Id = "chu", Troop = "KyBinh", TroopCapacity = 12000, Rows = 4,
                Deputy = new Ctxd.Server.GeneralDto
                {
                    Id = "pho", Troop = "ThuongBinh", TroopCapacity = 4000,
                    FormationId = "chuv", NormalAtk = 500,
                },
            });
            var setup = sc.ToSetup(lib);

            Assert.Equal(2, setup.OffenseLineup.Count);          // phó tướng vẫn được tách như cũ
            var dep = setup.OffenseLineup[1];
            Assert.Null(dep.FormationId);                        // không nhãn
            Assert.Equal(500, dep.Stats.NormalAtk, 3);           // không hệ số
            Assert.Equal(1, dep.Rows);
            Assert.Single(dep.Formation);
            Assert.False(dep.Formation[0].Free);                 // đúng hình được vẽ: uniform, không phải thư viện
        }
    }
}
