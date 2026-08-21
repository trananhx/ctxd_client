using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;
using Ctxd.Config;
using Ctxd.Server;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;

namespace Ctxd.Tests
{
    /// <summary>
    /// TỰ SOẠN CHIẾN PHÁP RỒI THẢ TRONG TRẬN — nửa còn lại của bài tự chơi thử.
    ///
    /// <para><see cref="EndToEndWorkbenchTests"/> đã đi hết chuỗi đội hình → trận đánh. Bài này đi
    /// chuỗi còn lại: <b>chiến pháp ghép từ các viên gạch rule-engine</b> → trận đánh, tức thứ
    /// tab "Tướng &amp; Chiến Pháp" sinh ra.</para>
    ///
    /// <para>Vì sao đáng có riêng: chiến pháp là chỗ bề mặt config RỘNG NHẤT (chọn ai · điều kiện ·
    /// làm gì, mỗi ô một danh sách giá trị), và cũng là chỗ server nuốt im lặng nhiều nhất — gõ
    /// sai một tên là chiêu nhắm nhầm mục tiêu mà không ai hay.</para>
    ///
    /// <para>Mọi thứ trong thư mục TẠM. Không đụng Server/data.</para>
    /// </summary>
    public class EndToEndTacticTests
    {
        private readonly ITestOutputHelper _out;
        public EndToEndTacticTests(ITestOutputHelper o) { _out = o; }

        static string ThuMucTam()
        {
            string d = Path.Combine(Path.GetTempPath(), "ctxd_e2e_ct_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        /// <summary>Một bước rule, viết bằng JObject y như trình soạn trên tab dựng ra.</summary>
        static JObject Buoc(string scope, string rows, string action,
                            double powerScale = 1.0, string[] locBinhChung = null,
                            string dieuKien = null, double condValue = 0)
        {
            var o = new JObject { ["Scope"] = scope, ["Rows"] = rows, ["Action"] = action, ["PowerScale"] = powerScale };
            if (locBinhChung != null) o["TroopFilter"] = new JArray(locBinhChung);
            if (dieuKien != null) { o["Condition"] = dieuKien; o["CondValue"] = condValue; }
            return o;
        }

        static JObject Tuong(string id, string ten, string binhChung, int quan, JObject mainTactic = null)
        {
            var o = new JObject
            {
                ["Id"] = id, ["DisplayName"] = ten, ["Troop"] = binhChung, ["TroopCapacity"] = quan,
                ["NormalAtk"] = 600, ["NormalDef"] = 300, ["TacticAtk"] = 620, ["TacticDef"] = 280,
                ["Strategy"] = 85, ["Resilience"] = 0.1, ["Rows"] = 4,
                ["FiveStar"] = true,   // nộ đầy ngay hiệp 1 → thả được chiến pháp sớm
            };
            if (mainTactic != null) o["MainTactic"] = mainTactic;
            return o;
        }

        [Fact]
        public void Tu_Soan_Chien_Phap_Rule_Engine_Roi_THA_TRONG_TRAN()
        {
            string dir = ThuMucTam();
            try
            {
                // ═══ Chiến pháp ghép 2 bước: nướng cung binh toàn sân, rồi hồi quân mình ═══
                var chienPhap = new JObject
                {
                    ["Id"] = "hoathieucung",
                    ["Name"] = "Hoả Thiêu Cung Trận",
                    ["Power"] = 1.8,
                    ["RowsHit"] = 2,
                    ["Program"] = new JArray
                    {
                        // Bước 1: đánh MỌI hàng địch, chỉ nhắm cung binh.
                        Buoc("EnemyAll", "AllRows", "Damage", 1.8, locBinhChung: new[] { "CungBinh" }),
                        // Bước 2: hồi quân cho phe mình.
                        Buoc("AllyActive", "FrontRow", "Heal", 1.0),
                    }
                };

                var kichBan = new JObject
                {
                    ["Terrain"] = "Forest",
                    ["Seed"] = 424242,
                    ["OffenseNation"] = "Thục",
                    ["DefenseNation"] = "Cung Thủ Trại",
                    ["Offense"] = new JArray { Tuong("hoatuong", "Hoả Tướng", "MuuSi", 14000, chienPhap) },
                    ["Defense"] = new JArray { Tuong("cungtrai", "Trại Chủ Cung", "CungBinh", 14000) },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_ct.json", kichBan.ToString(), out var e1), e1);

                var roster = new JObject { ["Generals"] = new JArray { Tuong("hoatuong", "Hoả Tướng", "MuuSi", 14000, chienPhap) } };
                Assert.True(ConfigDocStore.Write(dir, "roster.json", roster.ToString(), out var e2), e2);

                var stages = new JObject
                {
                    ["Stages"] = new JArray { new JObject {
                        ["Id"] = "stage_ct", ["Name"] = "Trại Cung Thủ", ["Terrain"] = "Forest",
                        ["DefenseNation"] = "Cung Thủ Trại", ["Desc"] = "Bài tự soạn chiến pháp.",
                        ["EnemyCount"] = 1, ["Locked"] = false } }
                };
                Assert.True(ConfigDocStore.Write(dir, "stages.json", stages.ToString(), out var e3), e3);

                // ═══ Soát lỗi: chiến pháp tự soạn phải SẠCH ═══
                var input = ConfigDocStore.LoadForValidation(dir, null, out var hong);
                Assert.Empty(hong);
                var loi = ConfigValidator.Validate(input);
                foreach (var i in loi) _out.WriteLine("    " + i);
                Assert.Empty(loi);
                _out.WriteLine("[1] Chiến pháp 2 bước tự soạn — bộ soát lỗi: 0 phát hiện");

                // ═══ Nạp lại rồi ĐÁNH, có THẢ chiến pháp ═══
                var kb = Wire.Deserialize<ScenarioDto>(File.ReadAllText(Path.Combine(dir, "stage_ct.json")));
                var setup = kb.ToSetup(FormationLoader.Load(dir));
                Assert.Equal(Terrain.Forest, setup.Terrain);

                var phien = new BattleSession(setup);
                phien.Begin();

                var truoc = phien.Snapshot();
                Assert.True(truoc.Offense.Queue[0].CanCast, "tướng 5 sao vào trận nộ đầy nên phải thả được chiến pháp");
                int quanDichTruoc = truoc.Defense.Queue[0].Troops;

                // Hiệp 1: thả chiến pháp.
                var suKien = phien.Step(new TurnInput(Stance.TanCong, awaken: false, cast: true));
                // TacticCast là sự kiện thả chiến pháp THẬT trong vòng đánh.
                // (SkillCast là sự kiện của API thử nghiệm — bấm nút test tay, không phải đường này.)
                bool daTha = suKien.Any(s => s.Type == BattleEventType.TacticCast);
                Assert.True(daTha, "phải có sự kiện thả chiến pháp trong hiệp vừa bấm");

                int quanDichSau = phien.Snapshot().Defense.Queue[0].Troops;
                _out.WriteLine($"[2] Thả 'Hoả Thiêu Cung Trận': địch {quanDichTruoc} → {quanDichSau} quân");
                Assert.True(quanDichSau < quanDichTruoc, "chiến pháp nhắm cung binh phải làm địch mất quân");

                // Đánh nốt cho tới ngã ngũ.
                int hiep = 1;
                while (phien.Snapshot().Outcome == BattleOutcome.Ongoing && hiep < 200)
                {
                    phien.Step(new TurnInput(Stance.TanCong, awaken: false, cast: hiep % 5 == 0));
                    hiep++;
                }
                var ketQua = phien.Snapshot().Outcome;
                _out.WriteLine($"[3] TRẬN KẾT THÚC sau {hiep} hiệp — kết quả: {ketQua}");
                Assert.NotEqual(BattleOutcome.Ongoing, ketQua);
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>
        /// Gõ SAI một tên trong chiến pháp thì bộ soát lỗi phải kêu VÀ gợi ý đúng — đây là lý do
        /// cả bộ công cụ tồn tại: server hiện nuốt im lặng và chiêu nhắm nhầm mục tiêu.
        /// </summary>
        [Fact]
        public void Go_Sai_Ten_Trong_Chien_Phap_Thi_Soat_Loi_KEU_Va_Goi_Y_Dung()
        {
            string dir = ThuMucTam();
            try
            {
                var chienPhapHong = new JObject
                {
                    ["Id"] = "sai", ["Name"] = "Chiêu Gõ Sai", ["Power"] = 1.5,
                    ["Program"] = new JArray
                    {
                        // "EnemyActiv" thiếu chữ e, và "BoBinh" là bẫy kinh điển (bộ binh = ThuongBinh).
                        Buoc("EnemyActiv", "AllRows", "Damage", 1.5, locBinhChung: new[] { "BoBinh" }),
                    }
                };
                var roster = new JObject
                {
                    ["Generals"] = new JArray { Tuong("gosai", "Tướng Gõ Sai", "KyBinh", 9000, chienPhapHong) }
                };
                Assert.True(ConfigDocStore.Write(dir, "roster.json", roster.ToString(), out var e), e);
                Assert.True(ConfigDocStore.Write(dir, "stages.json", new JObject { ["Stages"] = new JArray() }.ToString(), out _));

                var input = ConfigDocStore.LoadForValidation(dir, null, out _);
                var loi = ConfigValidator.Validate(input);
                foreach (var i in loi) _out.WriteLine("    " + i);

                var scope = loi.FirstOrDefault(i => i.Path.Contains("Scope"));
                Assert.NotNull(scope);
                Assert.Contains("EnemyActive", scope.Suggestion);

                var troop = loi.FirstOrDefault(i => i.Path.Contains("TroopFilter"));
                Assert.NotNull(troop);
                Assert.Contains("ThuongBinh", troop.Suggestion);

                _out.WriteLine("[✓] Cả hai lỗi gõ sai đều bị bắt kèm gợi ý đúng");
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
