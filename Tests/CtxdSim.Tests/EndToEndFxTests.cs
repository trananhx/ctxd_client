using System.Collections.Generic;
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
    /// TỰ GÁN NGOẠI HÌNH RỒI SOI XEM NÓ CÓ RA TỚI SÂN KHÔNG — mảnh cuối của bài tự chơi thử.
    ///
    /// <para>Ba mảnh trước đi đội hình, chiến pháp, màn chơi. Còn tầng FX/ngoại hình — thứ tab thứ tư
    /// sinh ra. Đây là tầng DỄ TƯỞNG BỞ NHẤT: gán mã hình xong, file lưu thành công, bộ soát lỗi im
    /// re, mà trên sân không có gì đổi.</para>
    ///
    /// <para>Mọi thứ trong thư mục TẠM. Không đụng Server/data.</para>
    /// </summary>
    public class EndToEndFxTests
    {
        private readonly ITestOutputHelper _out;
        public EndToEndFxTests(ITestOutputHelper o) { _out = o; }

        static string ThuMucTam()
        {
            string d = Path.Combine(Path.GetTempPath(), "ctxd_e2e_fx_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        static JObject Tuong(string id, string ten, string binhChung, int quan)
            => new JObject
            {
                ["Id"] = id, ["DisplayName"] = ten, ["Troop"] = binhChung, ["TroopCapacity"] = quan,
                ["NormalAtk"] = 500, ["NormalDef"] = 300, ["TacticAtk"] = 500, ["TacticDef"] = 300,
                ["Strategy"] = 70, ["Resilience"] = 0.1, ["Rows"] = 3,
            };

        /// <summary>Mọi mã hình có trong nhóm của một tướng, sau khi trận đã dựng xong.</summary>
        static List<string> MaHinhTrenSan(CombatantSnapshot u)
            => u.Formation == null ? new List<string>()
             : u.Formation.SelectMany(r => r.Groups ?? new List<GroupSnapshot>())
                          .Select(g => g.VisualId ?? "")
                          .ToList();

        // ═══════════════════════════════════════════════════════════════════════════════
        //  1. Gán mã hình bằng ĐÚNG API tab FX dùng, rồi soi nó trên sân
        // ═══════════════════════════════════════════════════════════════════════════════

        [Fact]
        public void Tu_Gan_Ma_Hinh_Bang_API_Tab_FX_Roi_Soi_No_TREN_SAN()
        {
            string dir = ThuMucTam();
            try
            {
                var tuong = Tuong("hoTuong", "Hổ Tướng", "KyBinh", 9000);

                // Gán qua FxEditModel.Gan — đúng đường tab FX đi, không viết tay vào JSON.
                var truong = FxEditModel.TruongMaHinhCua("general");
                var fVisual = truong.First(f => f.Name == "VisualId");
                Assert.True(FxEditModel.Gan(tuong, fVisual, "102", out var loiGan), loiGan);
                Assert.Equal("102", tuong["VisualId"]?.ToString());
                _out.WriteLine($"[1] Tab FX có {truong.Count} ô mã hình: " +
                               string.Join(", ", truong.Select(f => f.Name)));

                var kb = new JObject
                {
                    ["Terrain"] = "Plain", ["Seed"] = 1212,
                    ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                    ["Offense"] = new JArray { tuong },
                    ["Defense"] = new JArray { Tuong("dich", "Địch", "ThuongBinh", 9000) },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_fx.json", kb.ToString(), out var e), e);

                var phien = new BattleSession(
                    Wire.Deserialize<ScenarioDto>(File.ReadAllText(Path.Combine(dir, "stage_fx.json")))
                        .ToSetup(FormationLoader.Load(dir)));
                phien.Begin();

                var ma = MaHinhTrenSan(phien.Snapshot().Offense.Queue[0]);
                Assert.NotEmpty(ma);
                Assert.All(ma, m => Assert.Equal("102", m));
                _out.WriteLine($"[2] Mã \"102\" ra tới sân: cả {ma.Count} nhóm đều mang đúng mã");
            }
            finally { Directory.Delete(dir, true); }
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        //  2. CÁI BẪY LỚN NHẤT CỦA TẦNG FX: dùng đội hình thư viện là mất sạch tầng này
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// LUẬT TRANH CHẤP GIỮA Ô VÀ TƯỚNG, đo bằng trận thật — vì đây là chỗ đoán mò chắc chắn sai.
        ///
        /// <para>Đường đi mà người nhận bàn giao sẽ đi: xếp đội hình ở tab 1 (sinh ra
        /// <c>FormationId</c>), rồi sang tab 4 gán ngoại hình cho tướng. Câu hỏi là cái nào thắng.</para>
        ///
        /// <para>Đọc <c>FormationBuilder.NewCellGroup</c> thì thấy thứ tự: áp style của TƯỚNG trước,
        /// rồi để Ô ĐÈ LÊN. Nên luật là <b>ô thắng tướng, xét theo TỪNG TRƯỜNG một</b>:</para>
        /// <list type="bullet">
        ///   <item>Ô có khai <c>VisualId</c> → mã của tướng bị bỏ; ô để trống → mã của tướng được dùng.</item>
        ///   <item><c>Scale</c> / <c>SpriteCols</c> / <c>SpriteRows</c>: y hệt.</item>
        ///   <item>Bộ ba <c>LastRowMiddle*</c>: <b>LUÔN LUÔN</b> bị bỏ, vì khối mã ấy chỉ nằm trên
        ///         đường cũ (<c>Uniform</c>), <c>FromCells</c> không hề đi qua.</item>
        /// </list>
        ///
        /// <para>Phân biệt được ba mức này là điều kiện để bộ soát lỗi kêu ĐÚNG chỗ. Kêu oan một lần
        /// là người dùng tắt nó đi, và mất sạch giá trị.</para>
        /// </summary>
        [Fact]
        public void O_Thang_Tuong_Theo_TUNG_TRUONG_Rieng_LastRowMiddle_Thi_Luon_Bi_Vut()
        {
            string dir = ThuMucTam();
            try
            {
                // Thư viện: 3 ô. Mỗi ô khai VisualId RIÊNG nhưng KHÔNG ô nào khai Scale —
                // cố ý dựng thế để đo được cả hai vế của luật tranh chấp trong một trận.
                var thuVien = new JObject
                {
                    ["Formations"] = new JArray { new JObject {
                        ["Id"] = "muiTen", ["Name"] = "Mũi Tên",
                        ["Cells"] = new JArray {
                            new JObject { ["X"] = 0, ["Y"] = -1, ["Row"] = 0, ["VisualId"] = "31" },
                            new JObject { ["X"] = -1, ["Y"] = 0, ["Row"] = 1, ["VisualId"] = "31" },
                            new JObject { ["X"] = 1, ["Y"] = 0, ["Row"] = 1, ["VisualId"] = "31" },
                        } } }
                };
                Assert.True(ConfigDocStore.Write(dir, FormationLoader.FileName, thuVien.ToString(), out var e0), e0);

                // Tướng khai ĐỦ tầng FX — và trỏ vào đội hình thư viện.
                var tuong = Tuong("keoCo", "Kéo Cờ", "KyBinh", 9000);
                tuong["FormationId"] = "muiTen";
                tuong["VisualId"] = "1001";               // ← mã khác hẳn mã trên Ô
                tuong["UnitScale"] = 2.5;
                tuong["LastRowMiddleSingle"] = true;
                tuong["LastRowMiddleVisualId"] = "43";
                tuong["LastRowMiddleScale"] = 3.0;

                var kb = new JObject
                {
                    ["Terrain"] = "Plain", ["Seed"] = 1313,
                    ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                    ["Offense"] = new JArray { tuong },
                    ["Defense"] = new JArray { Tuong("dich", "Địch", "ThuongBinh", 9000) },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_bay.json", kb.ToString(), out var e), e);

                var phien = new BattleSession(
                    Wire.Deserialize<ScenarioDto>(File.ReadAllText(Path.Combine(dir, "stage_bay.json")))
                        .ToSetup(FormationLoader.Load(dir)));
                phien.Begin();
                var u = phien.Snapshot().Offense.Queue[0];

                Assert.Equal("muiTen", u.FormationId);   // đội hình thư viện đã thắng

                // ── Vế 1: Ô CÓ khai VisualId → mã của tướng bị bỏ hoàn toàn.
                var ma = MaHinhTrenSan(u);
                Assert.NotEmpty(ma);
                Assert.DoesNotContain("1001", ma);
                Assert.All(ma, m => Assert.Equal("31", m));

                // ── Vế 2: KHÔNG ô nào khai Scale → UnitScale của tướng VẪN tới nơi.
                //    (Đây là chỗ dễ đoán sai nhất: "FormationId nuốt sạch tầng FX" là SAI.)
                var coHinh = u.Formation.SelectMany(r => r.Groups).Select(g => g.Scale).Distinct().ToList();
                Assert.Contains(2.5f, coHinh);

                // ── Vế 3: bộ ba LastRowMiddle* thì LUÔN bị vứt, bất kể ô khai gì.
                Assert.DoesNotContain("43", ma);          // mã hình lớn bay hơi
                Assert.DoesNotContain(3.0f, coHinh);      // cỡ hình lớn cũng vậy

                _out.WriteLine("    Tướng khai: VisualId=1001 · UnitScale=2.5 · LastRowMiddle{Single, VisualId=43, Scale=3}");
                _out.WriteLine("    Ô trong thư viện khai: VisualId=31 · (không khai Scale)");
                _out.WriteLine($"[1] Mã hình trên sân: {string.Join("/", ma.Distinct())} — ô THẮNG, mã 1001 của tướng bị bỏ");
                _out.WriteLine($"[2] Cỡ hình trên sân: {string.Join("/", coHinh)} — ô im lặng nên UnitScale 2.5 của tướng ĐƯỢC DÙNG");
                _out.WriteLine("[3] LastRowMiddle{VisualId=43, Scale=3}: không dấu vết — LUÔN bị vứt khi dùng FormationId");
                _out.WriteLine("[→] Luật: ô thắng tướng theo TỪNG TRƯỜNG. Chỉ bộ ba LastRowMiddle* là mất vô điều kiện.");
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>
        /// Bộ soát lỗi phải kêu ĐÚNG BA MỨC mà bài trên đo được — không hơn, không kém.
        ///
        /// <para>Đây là bài khó nhất trong nhóm, vì nó canh chính cái ranh giới giữa "hữu ích" và
        /// "phiền tới mức bị tắt đi": kêu thiếu thì người dùng ngồi soi vì sao ngoại hình không đổi;
        /// kêu thừa thì họ tắt bộ soát lỗi và mất luôn cả những tiếng kêu đúng.</para>
        /// </summary>
        [Fact]
        public void Bo_Soat_Loi_Kieu_DUNG_Ba_Muc_Cua_Luat_Tranh_Chap()
        {
            string dir = ThuMucTam();
            try
            {
                // Hai đội hình: một cái MỌI ô đều khai VisualId, một cái KHÔNG ô nào khai.
                var thuVien = new JObject
                {
                    ["Formations"] = new JArray {
                        new JObject { ["Id"] = "oCoArt", ["Name"] = "Ô Có Art", ["Cells"] = new JArray {
                            new JObject { ["X"] = 0, ["Y"] = 0, ["Row"] = 0, ["VisualId"] = "31" },
                            new JObject { ["X"] = 1, ["Y"] = 0, ["Row"] = 0, ["VisualId"] = "33" } } },
                        new JObject { ["Id"] = "oTrong", ["Name"] = "Ô Trống", ["Cells"] = new JArray {
                            new JObject { ["X"] = 0, ["Y"] = 0, ["Row"] = 0 },
                            new JObject { ["X"] = 1, ["Y"] = 0, ["Row"] = 0 } } } }
                };
                Assert.True(ConfigDocStore.Write(dir, FormationLoader.FileName, thuVien.ToString(), out var e0), e0);
                Assert.True(ConfigDocStore.Write(dir, "stages.json",
                    new JObject { ["Stages"] = new JArray() }.ToString(), out _));

                List<ConfigIssue> Soat(JObject g)
                {
                    Assert.True(ConfigDocStore.Write(dir, "roster.json",
                        new JObject { ["Generals"] = new JArray { g } }.ToString(), out var e), e);
                    return ConfigValidator.Validate(ConfigDocStore.LoadForValidation(dir, null, out _));
                }

                // ── MỨC 1: bộ ba LastRowMiddle* — luôn bị vứt, luôn phải kêu.
                var t1 = Tuong("m1", "Mức 1", "KyBinh", 9000);
                t1["FormationId"] = "oTrong";
                t1["LastRowMiddleSingle"] = true;
                t1["LastRowMiddleVisualId"] = "43";
                t1["LastRowMiddleScale"] = 3.0;
                var l1 = Soat(t1);
                foreach (var i in l1) _out.WriteLine("    " + i);
                foreach (string ten in new[] { "LastRowMiddleSingle", "LastRowMiddleVisualId", "LastRowMiddleScale" })
                {
                    var c = l1.FirstOrDefault(i => i.Path.EndsWith("." + ten));
                    Assert.True(c != null, $"phải kêu '{ten}' — nó LUÔN bị vứt khi có FormationId");
                    Assert.Equal(IssueLevel.Warning, c.Level);   // trận vẫn chạy → cảnh báo, không phải lỗi
                }
                _out.WriteLine("[1] Bộ ba LastRowMiddle* — kêu đủ 3, đúng mức cảnh báo");

                // ── MỨC 2: VisualId khi MỌI ô đều có art riêng → giá trị của tướng chắc chắn vô hình.
                var t2 = Tuong("m2", "Mức 2", "KyBinh", 9000);
                t2["FormationId"] = "oCoArt";
                t2["VisualId"] = "1001";
                var l2 = Soat(t2);
                foreach (var i in l2) _out.WriteLine("    " + i);
                Assert.Contains(l2, i => i.Path.EndsWith(".VisualId"));
                _out.WriteLine("[2] VisualId + đội hình mà MỌI ô đã có art riêng — kêu đúng");

                // ── MỨC 3: KHÔNG ĐƯỢC KÊU. Ô để trống thì giá trị của tướng vẫn dùng được.
                var t3 = Tuong("m3", "Mức 3", "KyBinh", 9000);
                t3["FormationId"] = "oTrong";
                t3["VisualId"] = "1001";
                t3["UnitScale"] = 2.5;
                var l3 = Soat(t3);
                foreach (var i in l3) _out.WriteLine("    " + i);
                Assert.DoesNotContain(l3, i => i.Path.EndsWith(".VisualId"));
                Assert.DoesNotContain(l3, i => i.Path.EndsWith(".UnitScale"));
                _out.WriteLine("[3] Cùng hai trường ấy nhưng ô để trống — IM LẶNG, vì chúng thật sự có tác dụng");

                // ── MỨC 4: không có FormationId thì im lặng tuyệt đối.
                var t4 = Tuong("m4", "Mức 4", "KyBinh", 9000);
                t4["VisualId"] = "1001";
                t4["UnitScale"] = 2.5;
                t4["LastRowMiddleSingle"] = true;
                Assert.Empty(Soat(t4));
                _out.WriteLine("[4] Không FormationId — im lặng tuyệt đối");
                _out.WriteLine("[→] Kêu oan một lần là người dùng tắt bộ soát lỗi đi, và mất luôn cả tiếng kêu đúng.");
            }
            finally { Directory.Delete(dir, true); }
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        //  3. Mã hình không có thật phải bị bắt, kèm gợi ý
        // ═══════════════════════════════════════════════════════════════════════════════

        [Fact]
        public void Gan_Ma_Hinh_Khong_Co_That_Thi_Bi_Bat()
        {
            string dir = ThuMucTam();
            try
            {
                var tuong = Tuong("mo", "Mơ Mộng", "KyBinh", 9000);
                tuong["VisualId"] = "9999";   // không có unit_9999.asset nào

                Assert.True(ConfigDocStore.Write(dir, "roster.json",
                    new JObject { ["Generals"] = new JArray { tuong } }.ToString(), out var e), e);
                Assert.True(ConfigDocStore.Write(dir, "stages.json",
                    new JObject { ["Stages"] = new JArray() }.ToString(), out _));

                // Kho mã hình được TIÊM vào, không tự đọc đĩa — đúng nguyên tắc của bộ soát lỗi.
                var input = ConfigDocStore.LoadForValidation(dir, null, out _);
                input.KnownVisualIds = new HashSet<string> { "2", "10", "31", "33", "43", "67", "102", "1001" };

                var loi = ConfigValidator.Validate(input);
                foreach (var i in loi) _out.WriteLine("    " + i);

                var c = loi.FirstOrDefault(i => i.Path.EndsWith(".VisualId"));
                Assert.NotNull(c);
                _out.WriteLine($"[✓] Mã hình ma bị bắt: {c.Message}");
            }
            finally { Directory.Delete(dir, true); }
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        //  4. Tra "mã hình này đang dùng ở đâu" — chức năng tab FX dùng để đổi art hàng loạt
        // ═══════════════════════════════════════════════════════════════════════════════

        [Fact]
        public void Tra_Duoc_Ma_Hinh_Nao_Dang_Dung_O_Dau_Va_Ma_Nao_La()
        {
            var roster = new JObject
            {
                ["Generals"] = new JArray
                {
                    new JObject { ["Id"] = "a", ["VisualId"] = "102" },
                    new JObject { ["Id"] = "b", ["VisualId"] = "102", ["LowHpVisualId"] = "43" },
                    new JObject { ["Id"] = "c", ["VisualId"] = "9999" },   // ← mã lạ
                }
            };
            var cacFile = new Dictionary<string, JObject> { ["roster.json"] = roster };

            var noiDung = FxEditModel.TimNoiDung(cacFile, "102");
            Assert.Equal(2, noiDung.Count);
            _out.WriteLine($"[1] Mã \"102\" đang dùng ở {noiDung.Count} chỗ: {string.Join(" · ", noiDung)}");

            var dem = FxEditModel.DemNoiDung(cacFile);
            Assert.Equal(2, dem["102"]);
            Assert.Equal(1, dem["43"]);
            _out.WriteLine($"[2] Bảng đếm: {string.Join(", ", dem.OrderByDescending(k => k.Value).Select(k => $"{k.Key}×{k.Value}"))}");

            var kho = new HashSet<string> { "2", "10", "31", "33", "43", "67", "102", "1001" };
            var la = FxEditModel.MaLaDangDung(cacFile, kho);
            Assert.Single(la);
            Assert.Contains("9999", la[0]);
            _out.WriteLine($"[3] Mã lạ đang bị dùng: {la[0]}");
        }
    }
}
