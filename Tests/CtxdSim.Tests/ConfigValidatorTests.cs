using System.Collections.Generic;
using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>Bộ soát lỗi — liều thuốc cho căn bệnh fallback im lặng của ScenarioLoader.</summary>
    public class ConfigValidatorTests
    {
        [Fact]
        public void Goi_Y_Bat_Duoc_Loi_Go_Sai_Gan_Giong()
        {
            var troops = new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" };
            Assert.Equal("ThuongBinh", Suggest.Closest("ThuongBin", troops));
            Assert.Equal("ThuongBinh", Suggest.Closest("thuongbinh", troops));
            Assert.Equal("CungBinh", Suggest.Closest("CungBjnh", troops));
        }

        [Fact]
        public void Goi_Y_Im_Lang_Khi_Go_Qua_Xa()
        {
            var troops = new[] { "KyBinh", "ThuongBinh" };
            Assert.Null(Suggest.Closest("con voi bay", troops));
            Assert.Null(Suggest.Closest("", troops));
            Assert.Null(Suggest.Closest("KyBinh", new string[0]));
        }

        [Fact]
        public void BoBinh_Duoc_Goi_Y_Thanh_ThuongBinh()
        {
            // Bẫy kinh điển của dự án: TroopType KHÔNG có BoBinh.
            var troops = new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" };
            Assert.Equal("ThuongBinh", Suggest.Closest("BoBinh", troops));
        }

        // ── Bộ soát lỗi ──────────────────────────────────────────────────────────

        static ValidationInput Input()
        {
            var lib = new Ctxd.Server.FormationLibraryDto();
            var f = new Ctxd.Server.FormationDto { Id = "muiten", Name = "Mũi Tên" };
            f.Cells.Add(new Ctxd.Server.FormationCellDto { X = 0f, Y = 0f, Row = 0 });
            lib.Formations.Add(f);

            return new ValidationInput
            {
                Formations = lib,
                Roster = new List<Ctxd.Server.GeneralDto>(),
                Stages = new List<Ctxd.Battle.Sim.Net.StageInfo>(),
                Scenarios = new Dictionary<string, Ctxd.Server.ScenarioDto>(),
                KnownVisualIds = new HashSet<string> { "10", "43", "102" },
                KnownStageFiles = new HashSet<string> { "stage_khanhvang" },
            };
        }

        [Fact]
        public void Bat_Duoc_Binh_Chung_Go_Sai_Va_Goi_Y_Dung()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto { Id = "x", Troop = "BoBinh", TroopCapacity = 9000 });

            var issues = ConfigValidator.Validate(input);

            var hit = issues.Find(i => i.Path.Contains("Troop") && i.Level == IssueLevel.Error);
            Assert.NotNull(hit);
            Assert.Contains("ThuongBinh", hit.Suggestion);
        }

        [Fact]
        public void Bat_Duoc_Tham_Chieu_Doi_Hinh_Hong()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto { Id = "x", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "khongcothat" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.Contains("FormationId"));
        }

        [Fact]
        public void Bat_Duoc_Ngoai_Hinh_Khong_Co_Trong_Kho()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto { Id = "x", Troop = "KyBinh", TroopCapacity = 9000, VisualId = "999" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Path.Contains("VisualId"));
        }

        [Fact]
        public void Canh_Bao_Khi_Khai_Ca_FormationId_Lan_Deputy()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto
            {
                Id = "x", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "muiten",
                Deputy = new Ctxd.Server.GeneralDto { Id = "pho", Troop = "ThuongBinh", TroopCapacity = 4000 },
            });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Message.Contains("Deputy"));
        }

        [Fact]
        public void Canh_Bao_Khi_Khai_Ca_FormationId_Lan_RowShape()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto
            { Id = "x", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "muiten", RowShape = "CanhCung" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Message.Contains("RowShape"));
        }

        [Fact]
        public void Bat_Duoc_Doi_Hinh_Khong_Co_O_Nao()
        {
            var input = Input();
            input.Formations.Formations.Add(new Ctxd.Server.FormationDto { Id = "rong", Name = "Rỗng" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.Contains("rong"));
        }

        [Fact]
        public void Bat_Duoc_Id_Doi_Hinh_Trung_Nhau()
        {
            var input = Input();
            var dup = new Ctxd.Server.FormationDto { Id = "muiten", Name = "Trùng" };
            dup.Cells.Add(new Ctxd.Server.FormationCellDto());
            input.Formations.Formations.Add(dup);

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Message.Contains("trùng"));
        }

        [Fact]
        public void Bat_Duoc_Man_Choi_Thieu_File()
        {
            var input = Input();
            input.Stages.Add(new Ctxd.Battle.Sim.Net.StageInfo { Id = "stage_khongcothat", Name = "Màn ma" });

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Message.Contains("stage_khongcothat"));
        }

        [Fact]
        public void Du_Lieu_Sach_Thi_KHONG_Bao_Gi_Ca()
        {
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto
            { Id = "ok", Troop = "KyBinh", TroopCapacity = 9000, FormationId = "muiten", VisualId = "43" });
            input.Stages.Add(new Ctxd.Battle.Sim.Net.StageInfo { Id = "stage_khanhvang", Name = "Khăn Vàng" });

            var issues = ConfigValidator.Validate(input);

            Assert.Empty(issues);
        }

        // ── Soát chéo thẻ màn ↔ kịch bản (ngoài brief — Terrain/DefenseNation/EnemyCount gõ TAY) ──

        [Fact]
        public void Canh_Bao_Khi_The_Man_Choi_Lech_Voi_Kich_Ban()
        {
            // stages.json là lời quảng cáo, <Id>.json là sự thật. Hai file KHÔNG tự đồng bộ và
            // hiện không có gì báo khi chúng lệch — thẻ màn cứ thế nói dối người chơi.
            var input = Input();
            input.Stages.Add(new Ctxd.Battle.Sim.Net.StageInfo
            { Id = "stage_khanhvang", Name = "Khăn Vàng", Terrain = "Plain", DefenseNation = "Khăn Vàng", EnemyCount = 3 });

            var sc = new Ctxd.Server.ScenarioDto { Terrain = "Water", DefenseNation = "Tào Ngụy" };
            sc.Defense.Add(new Ctxd.Server.GeneralDto { Id = "d1", Troop = "KyBinh", TroopCapacity = 5000 });
            input.Scenarios["stage_khanhvang"] = sc;

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Path.EndsWith("Terrain"));
            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Path.EndsWith("DefenseNation"));
            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Path.EndsWith("EnemyCount"));
        }

        [Fact]
        public void The_Man_Choi_Khop_Kich_Ban_Thi_KHONG_Bao_Gi_Ca()
        {
            var input = Input();
            input.Stages.Add(new Ctxd.Battle.Sim.Net.StageInfo
            { Id = "stage_khanhvang", Name = "Khăn Vàng", Terrain = "Plain", DefenseNation = "Khăn Vàng", EnemyCount = 1 });

            var sc = new Ctxd.Server.ScenarioDto { Terrain = "Plain", DefenseNation = "Khăn Vàng" };
            sc.Defense.Add(new Ctxd.Server.GeneralDto { Id = "d1", Troop = "KyBinh", TroopCapacity = 5000 });
            input.Scenarios["stage_khanhvang"] = sc;

            Assert.Empty(ConfigValidator.Validate(input));
        }

        // ── Hai quyết định thiết kế cần khoá lại bằng test ───────────────────────

        [Fact]
        public void Khong_Biet_Kho_Ngoai_Hinh_Thi_BO_QUA_Kiem_Ngoai_Hinh()
        {
            // KnownVisualIds = null nghĩa là "nơi gọi không cung cấp được danh sách" (chạy ngoài
            // Unity), KHÔNG phải "không có ngoại hình nào" — kêu lỗi ở đây là kêu oan.
            var input = Input();
            input.KnownVisualIds = null;
            input.Roster.Add(new Ctxd.Server.GeneralDto
            { Id = "x", Troop = "KyBinh", TroopCapacity = 9000, VisualId = "999" });

            Assert.DoesNotContain(ConfigValidator.Validate(input), i => i.Path.Contains("VisualId"));
        }

        [Fact]
        public void Bat_Duoc_Dia_Hinh_Go_Sai_Trong_Bang_Thien_Phu()
        {
            // TerrainBonus là bảng cặp KHOÁ→SỐ; khoá gõ sai bị server bỏ qua kèm cảnh báo,
            // tướng mất trắng phần thiên phú mà người config tưởng đã cho nó.
            var input = Input();
            input.Roster.Add(new Ctxd.Server.GeneralDto
            {
                Id = "x", Troop = "KyBinh", TroopCapacity = 9000,
                TerrainBonus = new Dictionary<string, double> { { "Citty", 0.25 } },
            });

            var issues = ConfigValidator.Validate(input);

            var hit = issues.Find(i => i.Path.Contains("TerrainBonus"));
            Assert.NotNull(hit);
            Assert.Contains("City", hit.Suggestion);
        }
    }
}
