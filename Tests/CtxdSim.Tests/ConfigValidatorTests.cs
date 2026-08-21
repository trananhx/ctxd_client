using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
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
        //
        //  Dữ liệu thử dựng bằng JSON THÔ, đúng hình dạng file thật trong Server/data —
        //  vì bộ soát lỗi cũng đọc JSON thô. Dựng bằng DTO thì khoá gõ sai đã bốc hơi
        //  từ lúc nạp, và test sẽ không bao giờ chạm tới được loại lỗi đó.

        static ValidationInput Input()
        {
            return new ValidationInput
            {
                Formations = JObject.Parse(@"{ 'Formations': [
                    { 'Id': 'muiten', 'Name': 'Mũi Tên', 'Cells': [ { 'X': 0, 'Y': 0, 'Row': 0 } ] } ] }"),
                Roster = JObject.Parse(@"{ 'Generals': [] }"),
                Stages = JObject.Parse(@"{ 'Stages': [] }"),
                Scenarios = new Dictionary<string, JObject>(),
                KnownVisualIds = new HashSet<string> { "10", "43", "102" },
                KnownStageFiles = new HashSet<string> { "stage_khanhvang" },
            };
        }

        static void ThemTuong(ValidationInput input, string json)
            => ((JArray)input.Roster["Generals"]).Add(JObject.Parse(json));

        static void ThemDoiHinh(ValidationInput input, string json)
            => ((JArray)input.Formations["Formations"]).Add(JObject.Parse(json));

        static void ThemMan(ValidationInput input, string json)
            => ((JArray)input.Stages["Stages"]).Add(JObject.Parse(json));

        [Fact]
        public void Bat_Duoc_Binh_Chung_Go_Sai_Va_Goi_Y_Dung()
        {
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'BoBinh', 'TroopCapacity': 9000 }");

            var issues = ConfigValidator.Validate(input);

            var hit = issues.Find(i => i.Path.Contains("Troop") && i.Level == IssueLevel.Error);
            Assert.NotNull(hit);
            Assert.Contains("ThuongBinh", hit.Suggestion);
        }

        [Fact]
        public void Bat_Duoc_Tham_Chieu_Doi_Hinh_Hong()
        {
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000, 'FormationId': 'khongcothat' }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.Contains("FormationId"));
        }

        [Fact]
        public void Bat_Duoc_Ngoai_Hinh_Khong_Co_Trong_Kho()
        {
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000, 'VisualId': '999' }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Path.Contains("VisualId"));
        }

        [Fact]
        public void Canh_Bao_Khi_Khai_Ca_FormationId_Lan_Deputy()
        {
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000, 'FormationId': 'muiten',
                                 'Deputy': { 'Id': 'pho', 'Troop': 'ThuongBinh', 'TroopCapacity': 4000 } }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Message.Contains("Deputy"));
        }

        [Fact]
        public void Canh_Bao_RowShape_La_Duong_Da_Bo_Ke_Ca_Khong_Co_FormationId()
        {
            // Enum RowShape bỏ hẳn 2026-08-20 — khai nó ở BẤT KỲ tướng nào (có FormationId hay không)
            // đều phải bị bắt, vì server bỏ qua trong im lặng là kiểu lỗi tốn thời gian nhất.
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000, 'RowShape': 'CanhCung' }");
            ThemTuong(input, @"{ 'Id': 'y', 'Troop': 'KyBinh', 'TroopCapacity': 9000,
                                 'RowShapes': [ 'CanhTrai', 'CanhPhai' ] }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Warning
                && i.Path.Contains("RowShape") && i.Message.Contains("ĐÃ BỎ"));
            Assert.Contains(issues, i => i.Level == IssueLevel.Warning
                && i.Path.Contains("RowShapes") && i.Message.Contains("ĐÃ BỎ"));
        }

        [Fact]
        public void Bat_Duoc_Doi_Hinh_Khong_Co_O_Nao()
        {
            var input = Input();
            ThemDoiHinh(input, @"{ 'Id': 'rong', 'Name': 'Rỗng' }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.Contains("rong"));
        }

        [Fact]
        public void Bat_Duoc_Id_Doi_Hinh_Trung_Nhau()
        {
            var input = Input();
            ThemDoiHinh(input, @"{ 'Id': 'muiten', 'Name': 'Trùng', 'Cells': [ { } ] }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Message.Contains("trùng"));
        }

        [Fact]
        public void Bat_Duoc_Man_Choi_Thieu_File()
        {
            var input = Input();
            ThemMan(input, @"{ 'Id': 'stage_khongcothat', 'Name': 'Màn ma' }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Message.Contains("stage_khongcothat"));
        }

        [Fact]
        public void Du_Lieu_Sach_Thi_KHONG_Bao_Gi_Ca()
        {
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'ok', 'Troop': 'KyBinh', 'TroopCapacity': 9000,
                                 'FormationId': 'muiten', 'VisualId': '43' }");
            ThemMan(input, @"{ 'Id': 'stage_khanhvang', 'Name': 'Khăn Vàng' }");

            var issues = ConfigValidator.Validate(input);

            Assert.Empty(issues);
        }

        // ── Khoá gõ sai: loại lỗi VÔ HÌNH mà bản đọc-qua-DTO không thể thấy ──────
        //
        //  Wire.cs không đặt MissingMemberHandling, nên Newtonsoft vứt thẳng khoá lạ.
        //  Lúc DTO đã dựng xong thì khoá thừa đã bốc hơi — không còn gì để soát.

        [Fact]
        public void Bat_Duoc_Khoa_Go_Sai_Va_Goi_Y_Dung()
        {
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Trooop': 'KyBinh', 'TroopCapacity': 9000 }");

            var issues = ConfigValidator.Validate(input);

            var hit = issues.Find(i => i.Level == IssueLevel.Error && i.Path.Contains("Trooop"));
            Assert.NotNull(hit);
            Assert.Contains("Troop", hit.Suggestion);
        }

        [Fact]
        public void Bat_Duoc_Khoa_Go_Sai_Nam_SAU_TRONG_Chien_Phap()
        {
            // Chứng minh việc duyệt theo bảng mô tả đi xuyên được nhiều tầng lồng nhau.
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000,
                'MainTactic': { 'Id': 'chieu', 'Program': [ { 'Scope': 'EnemyAll', 'Scpoe': 'EnemyActive' } ] } }");

            var issues = ConfigValidator.Validate(input);

            var hit = issues.Find(i => i.Path.Contains("Scpoe"));
            Assert.NotNull(hit);
            Assert.Equal("Generals[0].MainTactic.Program[0].Scpoe", hit.Path);
            Assert.Contains("Scope", hit.Suggestion);
        }

        [Fact]
        public void Bat_Duoc_Khoa_Goc_Cua_File_Go_Sai()
        {
            // Gõ nhầm khoá gốc thì Newtonsoft trả về danh sách RỖNG: cả roster bốc hơi,
            // game chạy với 0 tướng chọn được mà không một dòng cảnh báo nào.
            var input = Input();
            input.Roster = JObject.Parse(@"{ 'Generalss': [] }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.Contains("Generalss"));
            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Message.Contains("thiếu khoá gốc"));
        }

        // ── Soát chéo thẻ màn ↔ kịch bản (Terrain/DefenseNation/EnemyCount gõ TAY) ──

        [Fact]
        public void Canh_Bao_Khi_The_Man_Choi_Lech_Voi_Kich_Ban()
        {
            // stages.json là lời quảng cáo, <Id>.json là sự thật. Hai file KHÔNG tự đồng bộ và
            // hiện không có gì báo khi chúng lệch — thẻ màn cứ thế nói dối người chơi.
            var input = Input();
            ThemMan(input, @"{ 'Id': 'stage_khanhvang', 'Name': 'Khăn Vàng', 'Terrain': 'Plain',
                               'DefenseNation': 'Khăn Vàng', 'EnemyCount': 3 }");
            input.Scenarios["stage_khanhvang"] = JObject.Parse(@"{ 'Terrain': 'Water', 'DefenseNation': 'Tào Ngụy',
                'Defense': [ { 'Id': 'd1', 'Troop': 'KyBinh', 'TroopCapacity': 5000 } ] }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Path.EndsWith("Terrain"));
            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Path.EndsWith("DefenseNation"));
            Assert.Contains(issues, i => i.Level == IssueLevel.Warning && i.Path.EndsWith("EnemyCount"));
        }

        [Fact]
        public void The_Man_Choi_Khop_Kich_Ban_Thi_KHONG_Bao_Gi_Ca()
        {
            var input = Input();
            ThemMan(input, @"{ 'Id': 'stage_khanhvang', 'Name': 'Khăn Vàng', 'Terrain': 'Plain',
                               'DefenseNation': 'Khăn Vàng', 'EnemyCount': 1 }");
            input.Scenarios["stage_khanhvang"] = JObject.Parse(@"{ 'Terrain': 'Plain', 'DefenseNation': 'Khăn Vàng',
                'Offense': [ { 'Id': 'o1', 'Troop': 'KyBinh', 'TroopCapacity': 5000 } ],
                'Defense': [ { 'Id': 'd1', 'Troop': 'KyBinh', 'TroopCapacity': 5000 } ] }");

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
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000, 'VisualId': '999' }");

            Assert.DoesNotContain(ConfigValidator.Validate(input), i => i.Path.Contains("VisualId"));
        }

        [Fact]
        public void Bat_Duoc_Dia_Hinh_Go_Sai_Trong_Bang_Thien_Phu()
        {
            // TerrainBonus là bảng cặp KHOÁ→SỐ; khoá gõ sai bị server bỏ qua kèm cảnh báo,
            // tướng mất trắng phần thiên phú mà người config tưởng đã cho nó.
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000,
                                 'TerrainBonus': { 'Citty': 0.25 } }");

            var issues = ConfigValidator.Validate(input);

            var hit = issues.Find(i => i.Path.Contains("TerrainBonus"));
            Assert.NotNull(hit);
            Assert.Contains("City", hit.Suggestion);
        }

        // ── Im lặng ĐÚNG LÚC cũng quan trọng ngang kêu đúng lúc ──────────────────
        //
        //  Bốn ca của thư viện đội hình. Ba ca cuối đều cho tập id RỖNG nhưng ý nghĩa khác
        //  hẳn nhau, và chỉ ca đầu mới được phép im.

        [Fact]
        public void Khong_Duoc_Dua_Thu_Vien_Doi_Hinh_Thi_BO_QUA_Kiem_Tham_Chieu()
        {
            // Formations = null nghĩa là nơi gọi KHÔNG BIẾT có những đội hình nào, chứ không phải
            // "chẳng có đội hình nào" — báo hỏng ở đây là báo oan sạch mọi FormationId.
            var input = Input();
            input.Formations = null;
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000, 'FormationId': 'muiten' }");

            Assert.Empty(ConfigValidator.Validate(input));
        }

        [Fact]
        public void Co_Thu_Vien_Va_Tro_Dung_Thi_KHONG_Bao_Gi_Ca()
        {
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000, 'FormationId': 'muiten' }");

            Assert.Empty(ConfigValidator.Validate(input));
        }

        [Fact]
        public void Thu_Vien_Go_Sai_Khoa_Goc_Thi_VAN_Phai_Bao_Tham_Chieu_Hong()
        {
            // Khác hẳn ca null: file CÓ được đưa, và trong đó thư viện bay hơi thật.
            var input = Input();
            input.Formations = JObject.Parse(@"{ 'Formationss': [] }");
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000, 'FormationId': 'muiten' }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.Contains("FormationId"));
        }

        [Fact]
        public void Thu_Vien_RONG_That_Su_Thi_VAN_Phai_Bao_Tham_Chieu_Hong()
        {
            var input = Input();
            input.Formations = JObject.Parse(@"{ 'Formations': [] }");
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000, 'FormationId': 'muiten' }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.Contains("FormationId"));
        }

        // ── Hình dạng vô hướng: bắt file KHÔNG NẠP NỔI ──────────────────────────

        [Fact]
        public void Bat_Duoc_So_Khai_Thanh_Chu_Khong_Doc_Duoc()
        {
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 'chin nghin', 'Level': [1, 2] }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.EndsWith("TroopCapacity"));
            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path.EndsWith("Level"));
        }

        [Fact]
        public void Khong_Kew_Oan_Khi_Newtonsoft_Ep_Kieu_Duoc()
        {
            // "9000" vào ô số và 200 vào ô chữ đều NẠP ĐƯỢC — kêu ở đây là kêu oan, và bộ soát lỗi
            // kêu oan vài lần là người dùng tắt nó đi.
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': '9000',
                                 'FiveStar': 'true', 'DisplayName': 200, 'UnitScale': 2 }");

            Assert.Empty(ConfigValidator.Validate(input));
        }

        [Fact]
        public void Bat_Duoc_Id_Tuong_Trung_Nhau()
        {
            // Id tướng là KHOÁ TRA: khai hai "guanyu" thì chỗ nào gọi bằng Id cũng chỉ thấy bản đầu.
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'guanyu', 'Troop': 'KyBinh', 'TroopCapacity': 9000 }");
            ThemTuong(input, @"{ 'Id': 'guanyu', 'Troop': 'ThuongBinh', 'TroopCapacity': 8000 }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path == "Generals[1].Id");
        }

        [Fact]
        public void The_Man_Bo_Trong_EnemyCount_Thi_KHONG_Kew()
        {
            // Bỏ trống = dùng mặc định, không kêu — y như Terrain/DefenseNation bỏ trống.
            var input = Input();
            ThemMan(input, @"{ 'Id': 'stage_khanhvang', 'Name': 'Khăn Vàng' }");
            // Kịch bản khai đủ CẢ HAI phe: thiếu một phe là trận không đánh được, và từ nay bộ soát
            // lỗi nói ra điều đó (Offense/Defense khai Required trong bảng mô tả).
            input.Scenarios["stage_khanhvang"] = JObject.Parse(
                @"{ 'Offense': [ { 'Id': 'o1', 'Troop': 'KyBinh', 'TroopCapacity': 5000 } ],
                    'Defense': [ { 'Id': 'd1', 'Troop': 'KyBinh', 'TroopCapacity': 5000 } ] }");

            Assert.Empty(ConfigValidator.Validate(input));
        }

        // ── Cờ Required trong bảng mô tả phải được THI HÀNH, không chỉ để in ra ──
        //
        //  Trước đây bộ soát lỗi không đọc cờ này một lần nào (grep "Required" ra 0 kết quả), nên
        //  bốn trường in chữ "(bắt buộc)" trong tài liệu bàn giao mà bỏ trống vẫn được báo là sạch.

        [Fact]
        public void Bat_Duoc_Tuong_Thieu_Id()
        {
            var input = Input();
            ThemTuong(input, @"{ 'DisplayName': 'Quên khai Id', 'Troop': 'KyBinh', 'TroopCapacity': 9000 }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path == "Generals[0].Id");
        }

        [Fact]
        public void Bat_Duoc_Chien_Phap_Thieu_Id()
        {
            // Chiến pháp lồng trong tướng cũng phải chịu luật, không chỉ đối tượng ở gốc file.
            var input = Input();
            ThemTuong(input, @"{ 'Id': 'x', 'Troop': 'KyBinh', 'TroopCapacity': 9000,
                                 'MainTactic': { 'Name': 'Chiêu quên Id' } }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path == "Generals[0].MainTactic.Id");
        }

        [Fact]
        public void Bat_Duoc_Kich_Ban_Thieu_Ca_Mot_Phe()
        {
            var input = Input();
            input.Scenarios["stage_khanhvang"] = JObject.Parse(
                @"{ 'Terrain': 'Plain', 'Offense': [ { 'Id': 'o1', 'TroopCapacity': 5000 } ] }");

            var issues = ConfigValidator.Validate(input);

            Assert.Contains(issues, i => i.Level == IssueLevel.Error && i.Path == "Defense");
        }

        [Fact]
        public void Thieu_Id_Thi_Chi_Kew_MOT_Cau_Chu_Khong_Kew_Hai()
        {
            // Đội hình thiếu Id đã có câu riêng nói kỹ hơn; luật "trường bắt buộc" chung phải nhường
            // lời. Kêu hai câu cho một chỗ sai thì người đọc tưởng có hai chỗ sai.
            var input = Input();
            ThemDoiHinh(input, @"{ 'Name': 'Quên Id', 'Cells': [ { 'X': 0 } ] }");

            var issues = ConfigValidator.Validate(input);

            Assert.Single(issues, i => i.Path == "Formations[1].Id");
        }

        // ── Tên chiến pháp CŨ (bỏ 2026-08-21) ────────────────────────────────────

        [Theory]
        [InlineData("Skill2", "MainTactic")]
        [InlineData("Skill2Variants", "TacticVariants")]
        public void Ten_O_Chien_Phap_CU_Bi_Bat_Va_Chi_Duoc_Ten_MOI(string cu, string moi)
        {
            // Newtonsoft vứt khoá lạ đi không một lời, nên một file sót tên cũ nạp vẫn "trót lọt" mà
            // tướng thì mất sạch chiến pháp. Đây đúng con bọ đã làm 5 bản ghi câm suốt nhiều tháng —
            // lần này nó phải kêu, và phải kêu ra TÊN MỚI chứ không chỉ "khoá lạ".
            var input = Input();
            input.Roster = JObject.Parse(
                ("{ 'Generals': [ { 'Id': 'g1', 'TroopCapacity': 5000, '" + cu + "': { 'Id': 't1' } } ] }")
                .Replace('\'', '"'));

            var issues = ConfigValidator.Validate(input);

            var loi = Assert.Single(issues, i => i.Level == IssueLevel.Error
                                              && i.Path == "Generals[0]." + cu
                                              && i.Message.Contains(moi));
            Assert.Contains("2026-08-21", loi.Message);
        }

        [Fact]
        public void O_Chien_Phap_Phu_CU_Noi_Ro_La_No_Chua_Bao_Gio_Duoc_Tung()
        {
            // Skill1 không phải "đổi tên" mà là BỎ HẲN. Nói "đổi thành MainTactic" cụt lủn thì người
            // đang có sẵn MainTactic sẽ tạo ra hai khoá trùng — câu chữ phải đỡ luôn ca đó.
            var input = Input();
            input.Roster = JObject.Parse(
                @"{ ""Generals"": [ { ""Id"": ""g1"", ""TroopCapacity"": 5000,
                     ""Skill1"": { ""Id"": ""t1"" },
                     ""MainTactic"": { ""Id"": ""t2"" } } ] }");

            var issues = ConfigValidator.Validate(input);

            var loi = Assert.Single(issues, i => i.Path == "Generals[0].Skill1");
            Assert.Equal(IssueLevel.Error, loi.Level);
            Assert.Contains("chưa bao giờ được", loi.Message);
        }

        // ── Lưới quan trọng nhất: DỮ LIỆU THẬT phải sạch ─────────────────────────

        [Fact]
        public void Du_Lieu_THAT_Trong_Server_Data_Phai_SACH()
        {
            // Bằng chứng mạnh nhất rằng bộ soát lỗi không kêu vu vơ — và từ nay ai sửa dữ liệu thật
            // mà gõ sai là bộ test đỏ NGAY, không phải chờ ai nhớ bấm nút soát.
            string dir = Ctxd.Server.ScenarioLoader.ResolveDataDir();
            Assert.True(Directory.Exists(dir), $"không tìm thấy thư mục dữ liệu: {dir}");

            var input = new ValidationInput
            {
                Roster = DocJson(dir, "roster.json"),
                Formations = DocJson(dir, "formations.json"),
                Stages = DocJson(dir, "stages.json"),
                KnownVisualIds = KhoNgoaiHinhThat(dir),
                KnownStageFiles = new HashSet<string>(),
            };

            // Mọi *.json còn lại là một kịch bản, tên file chính là Id màn.
            foreach (var f in Directory.GetFiles(dir, "*.json"))
            {
                if (!string.Equals(Path.GetExtension(f), ".json", System.StringComparison.OrdinalIgnoreCase))
                    continue;   // GetFiles("*.json") trên Windows còn vớ cả tên 8.3
                string id = Path.GetFileNameWithoutExtension(f);
                if (id == "roster" || id == "formations" || id == "stages") continue;
                input.KnownStageFiles.Add(id);
                input.Scenarios[id] = JObject.Parse(File.ReadAllText(f));
            }

            Assert.True(input.Roster != null && input.Formations != null && input.Stages != null,
                        $"thiếu một trong ba file gốc ở {dir}");
            Assert.True(input.Scenarios.Count > 0, $"không thấy file kịch bản nào ở {dir}");

            var issues = ConfigValidator.Validate(input);

            Assert.True(issues.Count == 0,
                        $"dữ liệu thật ở {dir} có {issues.Count} chỗ hỏng:\n  "
                        + string.Join("\n  ", issues.Select(i => i.ToString())));
        }

        static JObject DocJson(string dir, string ten)
        {
            string p = Path.Combine(dir, ten);
            return File.Exists(p) ? JObject.Parse(File.ReadAllText(p)) : null;
        }

        /// <summary>Kho art thật: Assets/Ctxd/Sample/Visuals/unit_&lt;id&gt;.asset. Thư mục dữ liệu là
        /// &lt;gốc&gt;/Server/data nên lùi hai cấp là về gốc repo.</summary>
        static HashSet<string> KhoNgoaiHinhThat(string dataDir)
        {
            var goc = Directory.GetParent(dataDir)?.Parent;
            if (goc == null) return null;
            string vdir = Path.Combine(goc.FullName, "Assets", "Ctxd", "Sample", "Visuals");
            // Không thấy kho art thì báo thẳng chứ không lặng lẽ bỏ qua kiểm — im lặng ở đây nghĩa
            // là cái lưới này mục đi một mảng mà không ai biết. Art dời chỗ thì sửa đường dẫn này.
            Assert.True(Directory.Exists(vdir), $"không thấy kho ngoại hình ở {vdir} — art dời chỗ thì sửa đường dẫn trong test này");

            var ids = new HashSet<string>();
            foreach (var f in Directory.GetFiles(vdir, "unit_*.asset"))
                ids.Add(Path.GetFileNameWithoutExtension(f).Substring("unit_".Length));
            return ids;
        }
    }
}
