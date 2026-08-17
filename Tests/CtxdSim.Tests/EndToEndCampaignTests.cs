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
    /// TỰ CONFIG NỐT CÁC NÚT VẶN CÒN LẠI CỦA MÀN CHƠI — mảnh thứ ba của bài tự chơi thử.
    ///
    /// <para><see cref="EndToEndWorkbenchTests"/> đi chuỗi đội hình, <see cref="EndToEndTacticTests"/>
    /// đi chuỗi chiến pháp. Còn lại là những nút vặn ở TẦNG MÀN CHƠI — thứ người được bàn giao sẽ
    /// chỉnh nhiều nhất vì đây là chỗ quyết định màn dễ hay khó: <b>độ khó · Mượn Binh · phó tướng ·
    /// địa hình · trụ tên công thành</b>.</para>
    ///
    /// <para>Mỗi bài dưới đây đều đi ĐỦ đường: soạn JSON → soát lỗi → nạp lại từ đĩa → dựng trận thật
    /// → đọc số trong trận. Không bài nào tin vào lời khai của lớp trung gian.</para>
    ///
    /// <para>Mọi thứ trong thư mục TẠM. Không đụng Server/data.</para>
    /// </summary>
    public class EndToEndCampaignTests
    {
        private readonly ITestOutputHelper _out;
        public EndToEndCampaignTests(ITestOutputHelper o) { _out = o; }

        static string ThuMucTam()
        {
            string d = Path.Combine(Path.GetTempPath(), "ctxd_e2e_mc_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        static JObject Tuong(string id, string ten, string binhChung, int quan, int hang = 3)
            => new JObject
            {
                ["Id"] = id, ["DisplayName"] = ten, ["Troop"] = binhChung, ["TroopCapacity"] = quan,
                ["NormalAtk"] = 500, ["NormalDef"] = 300, ["TacticAtk"] = 500, ["TacticDef"] = 300,
                ["Strategy"] = 70, ["Resilience"] = 0.1, ["Rows"] = hang,
            };

        static ScenarioDto NapTuDia(string dir, string file)
            => Wire.Deserialize<ScenarioDto>(File.ReadAllText(Path.Combine(dir, file)));

        // ═══════════════════════════════════════════════════════════════════════════════
        //  1. ĐỘ KHÓ — chỉ nhân quân phe THỦ, không đụng phe Công
        // ═══════════════════════════════════════════════════════════════════════════════

        [Theory]
        [InlineData(1, 10000, "Dễ")]
        [InlineData(2, 10000, "Thường")]
        [InlineData(3, 16000, "Khó")]
        [InlineData(4, 24000, "Địa Ngục")]
        [InlineData(5, 35000, "Chiến Thần")]
        public void Chinh_Do_Kho_Thi_Quan_DICH_Day_Len_Dung_He_So(int bac, int quanDichMongDoi, string tenBac)
        {
            string dir = ThuMucTam();
            try
            {
                var kb = new JObject
                {
                    ["Terrain"] = "Plain", ["Seed"] = 777,
                    ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                    ["Offense"] = new JArray { Tuong("congA", "Tướng Công", "KyBinh", 10000) },
                    ["Defense"] = new JArray { Tuong("thuA", "Tướng Thủ", "ThuongBinh", 10000) },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_dk.json", kb.ToString(), out var e), e);

                var dto = NapTuDia(dir, "stage_dk.json");
                dto.ApplyDifficulty(bac);

                Assert.Equal(quanDichMongDoi, dto.Defense[0].TroopCapacity);
                Assert.Equal(10000, dto.Offense[0].TroopCapacity);   // phe Công KHÔNG bị đụng

                // …và con số ấy phải đi tới tận trận đánh, không rơi rớt ở lớp nào.
                var phien = new BattleSession(dto.ToSetup(FormationLoader.Load(dir)));
                phien.Begin();
                var anh = phien.Snapshot();
                Assert.Equal(quanDichMongDoi, anh.Defense.Queue[0].MaxTroops);
                Assert.Equal(10000, anh.Offense.Queue[0].MaxTroops);

                _out.WriteLine($"[{tenBac}] địch 10000 → {anh.Defense.Queue[0].MaxTroops} quân · " +
                               $"phe Công giữ nguyên {anh.Offense.Queue[0].MaxTroops}");
            }
            finally { Directory.Delete(dir, true); }
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        //  2. MƯỢN BINH (借兵) — viện binh MẠNH NHẤT vào trước, và không bao giờ trống tay
        // ═══════════════════════════════════════════════════════════════════════════════

        [Fact]
        public void Khai_Quan_Du_Bi_Thi_Muon_Binh_Goi_Nguoi_MANH_NHAT_Truoc()
        {
            string dir = ThuMucTam();
            try
            {
                // Cố ý xếp SAI thứ tự: yếu nhất đứng đầu danh sách. Nếu code lấy phần tử [0]
                // thay vì lấy người mạnh nhất thì bài này đỏ.
                var kb = new JObject
                {
                    ["Terrain"] = "Plain", ["Seed"] = 9090,
                    ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                    ["Offense"] = new JArray { Tuong("chuLuc", "Chủ Lực", "KyBinh", 9000) },
                    ["Defense"] = new JArray { Tuong("dich", "Địch", "ThuongBinh", 60000) },
                    ["OffenseReserve"] = new JArray
                    {
                        Tuong("duBiYeu",  "Lính Mới",  "ThuongBinh", 3000),
                        Tuong("duBiManh", "Lão Tướng", "ChienXa",   12000),   // ← người này phải vào trước
                        Tuong("duBiVua",  "Kỵ Trưởng", "KyBinh",     7000),
                    },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_mb.json", kb.ToString(), out var e), e);

                var phien = new BattleSession(NapTuDia(dir, "stage_mb.json").ToSetup(FormationLoader.Load(dir)));
                phien.Begin();
                Assert.Single(phien.Snapshot().Offense.Queue);

                // Bấm Mượn Binh lần 1 → phải là Lão Tướng (12000 quân), không phải Lính Mới đứng đầu bảng.
                var ev1 = phien.TestApi(TestApiKind.AddUnit, Faction.Offense);
                var hang = phien.Snapshot().Offense.Queue;
                Assert.Equal(2, hang.Count);
                Assert.Contains("Lão Tướng", hang[1].DisplayName);
                Assert.Equal(12000, hang[1].MaxTroops);
                Assert.Contains(ev1, s => s.Type == BattleEventType.UnitAdded);
                _out.WriteLine($"[1] Mượn lần 1 → {hang[1].DisplayName} ({hang[1].MaxTroops} quân) — đúng người mạnh nhất");

                // Lần 2 → Kỵ Trưởng (7000). Lần 3 → Lính Mới (3000).
                phien.TestApi(TestApiKind.AddUnit, Faction.Offense);
                phien.TestApi(TestApiKind.AddUnit, Faction.Offense);
                hang = phien.Snapshot().Offense.Queue;
                Assert.Equal(4, hang.Count);
                Assert.Contains("Kỵ Trưởng", hang[2].DisplayName);
                Assert.Contains("Lính Mới", hang[3].DisplayName);
                _out.WriteLine($"[2] Mượn tiếp → {hang[2].DisplayName}, rồi {hang[3].DisplayName} — đúng thứ tự mạnh→yếu");

                // Lần 4: dự bị đã CẠN. Theo tài liệu, nút này KHÔNG BAO GIỜ trống tay —
                // game tự dựng một tướng viện binh chung chung. Đây là thứ người config
                // rất dễ hiểu nhầm ("bỏ trống = không mượn được"), nên phải có bài chốt lại.
                phien.TestApi(TestApiKind.AddUnit, Faction.Offense);
                hang = phien.Snapshot().Offense.Queue;
                Assert.Equal(5, hang.Count);
                Assert.True(hang[4].MaxTroops > 0, "viện binh tự sinh vẫn phải có quân");
                _out.WriteLine($"[3] Hết dự bị mà vẫn mượn được: {hang[4].DisplayName} ({hang[4].MaxTroops} quân) " +
                               "— đúng như tài liệu cảnh báo, bỏ trống KHÔNG có nghĩa là chặn Mượn Binh");
            }
            finally { Directory.Delete(dir, true); }
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        //  3. PHÓ TƯỚNG — cắt một hàng của tướng chính, và CÁI BẪY khi tướng chính chỉ 1 hàng
        // ═══════════════════════════════════════════════════════════════════════════════

        [Fact]
        public void Khai_Pho_Tuong_Thi_No_CAT_Mot_Hang_Cua_Tuong_Chinh()
        {
            string dir = ThuMucTam();
            try
            {
                var chinh = Tuong("chuTuong", "Chủ Tướng", "KyBinh", 12000, hang: 3);
                chinh["Deputy"] = Tuong("phoTuong", "Phó Tướng", "CungBinh", 999999, hang: 5);

                var kb = new JObject
                {
                    ["Terrain"] = "Plain", ["Seed"] = 4141,
                    ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                    ["Offense"] = new JArray { chinh },
                    ["Defense"] = new JArray { Tuong("dich", "Địch", "ThuongBinh", 12000) },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_pt.json", kb.ToString(), out var e), e);

                var phien = new BattleSession(NapTuDia(dir, "stage_pt.json").ToSetup(FormationLoader.Load(dir)));
                phien.Begin();
                var hang = phien.Snapshot().Offense.Queue;

                Assert.Equal(2, hang.Count);   // chủ tướng + phó tướng = HAI đơn vị ra trận
                var main = hang[0]; var pho = hang[1];

                // Chủ tướng khai 3 hàng / 12000 quân → còn 2 hàng, quân co lại tương ứng.
                Assert.Equal(2, main.Rows);
                Assert.Equal(8000, main.MaxTroops);

                // Phó tướng: ĐÚNG 1 hàng, và quân của nó = một hàng của chủ tướng (4000).
                // TroopCapacity 999999 khai cho phó tướng bị VỨT HOÀN TOÀN — đây là điều
                // tài liệu cảnh báo và là chỗ người config hay tưởng mình chỉnh được.
                Assert.Equal(1, pho.Rows);
                Assert.Equal(4000, pho.MaxTroops);
                Assert.Contains("(Phó)", pho.DisplayName);

                // …nhưng CHỈ SỐ thì là của riêng nó: binh chủng khai CungBinh phải được giữ.
                Assert.Equal(TroopType.CungBinh, pho.Troop);

                _out.WriteLine($"[1] Chủ Tướng 3 hàng/12000 → {main.Rows} hàng/{main.MaxTroops} quân");
                _out.WriteLine($"[2] {pho.DisplayName}: {pho.Rows} hàng/{pho.MaxTroops} quân, binh chủng {pho.Troop} " +
                               "— khai 999999 quân bị vứt đúng như tài liệu nói");
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>
        /// CÁI BẪY KHÓ TÌM NHẤT theo tài liệu: tướng chính chỉ có 1 hàng thì phó tướng biến mất
        /// ÂM THẦM — không một dòng cảnh báo. Bài này ghim hành vi đó lại để nó không lặng lẽ đổi,
        /// và để người đọc test biết mà tránh.
        /// </summary>
        [Fact]
        public void Tuong_Chinh_Chi_MOT_Hang_Thi_Pho_Tuong_Bien_Mat_Am_Tham()
        {
            string dir = ThuMucTam();
            try
            {
                var chinh = Tuong("motHang", "Tướng Một Hàng", "KyBinh", 6000, hang: 1);
                chinh["Deputy"] = Tuong("phoMatTich", "Phó Mất Tích", "CungBinh", 6000);

                var kb = new JObject
                {
                    ["Terrain"] = "Plain", ["Seed"] = 5252,
                    ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                    ["Offense"] = new JArray { chinh },
                    ["Defense"] = new JArray { Tuong("dich", "Địch", "ThuongBinh", 6000) },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_bay.json", kb.ToString(), out var e), e);

                var phien = new BattleSession(NapTuDia(dir, "stage_bay.json").ToSetup(FormationLoader.Load(dir)));
                phien.Begin();
                var hang = phien.Snapshot().Offense.Queue;

                Assert.Single(hang);   // ← phó tướng KHÔNG ra trận
                Assert.DoesNotContain(hang, u => u.DisplayName.Contains("Phó"));
                Assert.Equal(6000, hang[0].MaxTroops);   // chủ tướng giữ nguyên quân, không bị cắt

                _out.WriteLine("[!] Tướng chính 1 hàng → phó tướng BIẾN MẤT, server không in một chữ nào. " +
                               "Đây là hành vi hiện tại, đã ghim lại; tài liệu bàn giao có ghi cảnh báo.");
            }
            finally { Directory.Delete(dir, true); }
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        //  4. SÁU ĐỊA HÌNH — mỗi cái phải đi được tới trận, không cái nào rơi về mặc định
        // ═══════════════════════════════════════════════════════════════════════════════

        [Theory]
        [InlineData("Plain", Terrain.Plain)]
        [InlineData("Mountain", Terrain.Mountain)]
        [InlineData("Forest", Terrain.Forest)]
        [InlineData("Water", Terrain.Water)]
        [InlineData("City", Terrain.City)]
        [InlineData("Pass", Terrain.Pass)]
        public void Moi_Dia_Hinh_Deu_Di_Duoc_Toi_Tran(string ten, Terrain mongDoi)
        {
            string dir = ThuMucTam();
            try
            {
                var kb = new JObject
                {
                    ["Terrain"] = ten, ["Seed"] = 6060,
                    ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                    ["Offense"] = new JArray { Tuong("a", "A", "KyBinh", 8000) },
                    ["Defense"] = new JArray { Tuong("b", "B", "ThuongBinh", 8000) },
                };
                Assert.True(ConfigDocStore.Write(dir, $"stage_{ten}.json", kb.ToString(), out var e), e);

                var setup = NapTuDia(dir, $"stage_{ten}.json").ToSetup(FormationLoader.Load(dir));
                Assert.Equal(mongDoi, setup.Terrain);

                var phien = new BattleSession(setup);
                phien.Begin();
                int hiep = 0;
                while (phien.Snapshot().Outcome == BattleOutcome.Ongoing && hiep < 300)
                { phien.Step(new TurnInput(Stance.TanCong, false, false)); hiep++; }
                Assert.NotEqual(BattleOutcome.Ongoing, phien.Snapshot().Outcome);
                _out.WriteLine($"[{ten}] → {mongDoi}, trận xong sau {hiep} hiệp");
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>
        /// SỰ THẬT DỄ HIỂU NHẦM NHẤT VỀ ĐỊA HÌNH: tự nó KHÔNG làm gì cả.
        ///
        /// <para>Người nhận bàn giao gần như chắc chắn sẽ đổi <c>Terrain</c> từ "Plain" sang "Mountain"
        /// rồi chờ trận đánh khác đi — và không có gì khác đi hết. Địa hình chỉ là cái CÔNG TẮC; phải
        /// có tướng khai <c>TerrainBonus</c> (hoặc chiến pháp gắn <c>TerrainTag</c>) thì nó mới bật
        /// được cái gì.</para>
        ///
        /// <para>Bài này chứng minh cả hai vế bằng trận thật, cùng hạt ngẫu nhiên: không khai thiên phú
        /// thì hai địa hình cho kết quả GIỐNG HỆT; khai vào thì tách ra.</para>
        /// </summary>
        [Fact]
        public void Doi_Dia_Hinh_Ma_Khong_Tuong_Nao_Khai_Thien_Phu_Thi_Tran_Danh_Y_HET_Nhau()
        {
            string dir = ThuMucTam();
            try
            {
                JObject Man(string diaHinh, bool coThienPhu)
                {
                    var cong = Tuong("son", "Sơn Tướng", "KyBinh", 12000);
                    if (coThienPhu) cong["TerrainBonus"] = new JObject { ["Mountain"] = 0.5 };
                    return new JObject
                    {
                        ["Terrain"] = diaHinh, ["Seed"] = 31337,
                        ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                        ["Offense"] = new JArray { cong },
                        ["Defense"] = new JArray { Tuong("dich", "Địch", "ThuongBinh", 12000) },
                    };
                }

                int QuanDichConLaiSau5Hiep(string diaHinh, bool coThienPhu)
                {
                    string f = $"s_{diaHinh}_{coThienPhu}.json";
                    Assert.True(ConfigDocStore.Write(dir, f, Man(diaHinh, coThienPhu).ToString(), out var e), e);
                    var p = new BattleSession(NapTuDia(dir, f).ToSetup(FormationLoader.Load(dir)));
                    p.Begin();
                    for (int i = 0; i < 5 && p.Snapshot().Outcome == BattleOutcome.Ongoing; i++)
                        p.Step(new TurnInput(Stance.TanCong, false, false));
                    return p.Snapshot().Defense.Queue.Sum(u => u.Troops);
                }

                // Vế 1 — KHÔNG khai thiên phú: đồng bằng và vùng núi cho ra CÙNG MỘT con số.
                int khongThienPhu_DongBang = QuanDichConLaiSau5Hiep("Plain", false);
                int khongThienPhu_VungNui = QuanDichConLaiSau5Hiep("Mountain", false);
                Assert.Equal(khongThienPhu_DongBang, khongThienPhu_VungNui);
                _out.WriteLine($"[1] KHÔNG khai TerrainBonus → đồng bằng {khongThienPhu_DongBang} quân, " +
                               $"vùng núi {khongThienPhu_VungNui} quân — GIỐNG HỆT. Đổi địa hình không đổi gì cả.");

                // Vế 2 — khai TerrainBonus Mountain 0.5: giờ vùng núi mới đánh đau hơn.
                int coThienPhu_DongBang = QuanDichConLaiSau5Hiep("Plain", true);
                int coThienPhu_VungNui = QuanDichConLaiSau5Hiep("Mountain", true);
                Assert.Equal(khongThienPhu_DongBang, coThienPhu_DongBang);   // đồng bằng: thiên phú không khớp → y nguyên
                Assert.True(coThienPhu_VungNui < coThienPhu_DongBang,
                    "khai TerrainBonus Mountain rồi thì đánh ở vùng núi phải đau hơn đồng bằng");
                _out.WriteLine($"[2] KHAI TerrainBonus {{Mountain: 0.5}} → đồng bằng {coThienPhu_DongBang} quân, " +
                               $"vùng núi {coThienPhu_VungNui} quân — giờ mới tách ra.");
                _out.WriteLine("[→] Kết luận cho người config: Terrain là CÔNG TẮC, không phải hiệu ứng. " +
                               "Không tướng nào khai TerrainBonus thì đổi địa hình chỉ đổi mỗi chữ trên màn hình.");
            }
            finally { Directory.Delete(dir, true); }
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        //  5. TRỤ TÊN CÔNG THÀNH — bật ở địa hình khác thì KHÔNG có gì xảy ra
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Tài liệu nói `EnableCityTower` "CHỈ CÓ TÁC DỤNG KHI Terrain = City". Đây là loại câu
        /// dễ viết sai trong tài liệu nhất — bài này kiểm chứng nó bằng trận thật, cả hai chiều.
        /// </summary>
        [Theory]
        [InlineData("City", true)]
        [InlineData("Plain", false)]
        public void Tru_Ten_Chi_Moc_Len_O_Dia_Hinh_Thanh_Tri(string diaHinh, bool moiCoTru)
        {
            string dir = ThuMucTam();
            try
            {
                var kb = new JObject
                {
                    ["Terrain"] = diaHinh, ["Seed"] = 7070, ["EnableCityTower"] = true,
                    ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                    ["Offense"] = new JArray { Tuong("a", "A", "KyBinh", 9000) },
                    ["Defense"] = new JArray { Tuong("b", "B", "ThuongBinh", 9000) },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_tru.json", kb.ToString(), out var e), e);

                var phien = new BattleSession(NapTuDia(dir, "stage_tru.json").ToSetup(FormationLoader.Load(dir)));
                phien.Begin();
                var tru = phien.Snapshot().Defense.Tower;

                if (moiCoTru) Assert.NotNull(tru);
                else Assert.Null(tru);

                _out.WriteLine($"[{diaHinh}] EnableCityTower=true → trụ tên {(tru != null ? "CÓ mọc" : "KHÔNG mọc")} " +
                               "— khớp với tài liệu");
            }
            finally { Directory.Delete(dir, true); }
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        //  6. CHỌN TƯỚNG TỪ SỔ TAY — tướng người chơi chọn THAY đội hình mặc định của màn
        // ═══════════════════════════════════════════════════════════════════════════════

        [Fact]
        public void Tuong_Nguoi_Choi_Chon_THAY_Doi_Hinh_Mac_Dinh_Cua_Man()
        {
            string dir = ThuMucTam();
            try
            {
                var kb = new JObject
                {
                    ["Terrain"] = "Plain", ["Seed"] = 8080,
                    ["OffenseNation"] = "Thục", ["DefenseNation"] = "Nguỵ",
                    ["Offense"] = new JArray { Tuong("macDinh", "Tướng Mặc Định", "KyBinh", 5000) },
                    ["Defense"] = new JArray { Tuong("dich", "Địch", "ThuongBinh", 5000) },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_chon.json", kb.ToString(), out var e), e);

                var soTay = new JObject
                {
                    ["Generals"] = new JArray
                    {
                        Tuong("quanVu",   "Quan Vũ",   "KyBinh",     11000),
                        Tuong("truongPhi","Trương Phi","ThuongBinh", 13000),
                        Tuong("khongMinh","Khổng Minh","MuuSi",       7000),
                    }
                };
                Assert.True(ConfigDocStore.Write(dir, "roster.json", soTay.ToString(), out var e2), e2);
                Assert.True(ConfigDocStore.Write(dir, "stages.json",
                    new JObject { ["Stages"] = new JArray() }.ToString(), out _));

                // Soát lỗi trước đã — sổ tay và màn vừa soạn phải sạch.
                var loi = ConfigValidator.Validate(ConfigDocStore.LoadForValidation(dir, null, out _));
                foreach (var i in loi) _out.WriteLine("    " + i);
                Assert.Empty(loi);

                var dto = NapTuDia(dir, "stage_chon.json");
                var roster = Wire.Deserialize<RosterDto>(File.ReadAllText(Path.Combine(dir, "roster.json")));

                // Chọn 2 tướng, cố ý CHÈN một id không có thật ở giữa — nó phải bị bỏ qua
                // lặng lẽ chứ không được làm hỏng cả lượt chọn.
                dto.OverrideOffense(new[] { "truongPhi", "khongCoTuongNay", "quanVu" }, roster.Generals);

                Assert.Equal(2, dto.Offense.Count);
                Assert.Equal("truongPhi", dto.Offense[0].Id);
                Assert.Equal("quanVu", dto.Offense[1].Id);

                var phien = new BattleSession(dto.ToSetup(FormationLoader.Load(dir)));
                phien.Begin();
                var hang = phien.Snapshot().Offense.Queue;
                Assert.Equal(2, hang.Count);
                Assert.DoesNotContain(hang, u => u.DisplayName.Contains("Mặc Định"));

                _out.WriteLine($"[1] Chọn 3 id (1 id ma) → ra trận {hang.Count} tướng: " +
                               string.Join(", ", hang.Select(u => u.DisplayName)));
                _out.WriteLine("[2] Tướng mặc định của màn đã bị thay hẳn, id không có thật bị bỏ qua");
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
