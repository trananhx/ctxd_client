using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;
using Ctxd.Server.Workbench;

namespace Ctxd.Server
{
    /// <summary>
    /// CTXD fake server. Modes:
    ///   (default) server   — TcpListener 127.0.0.1:5005, server-authoritative battles.
    ///   selftest           — offline round-trip + in-process session smoke (no socket). Exit 0 = OK.
    ///   client             — connect to a running server and drive a scripted battle (manual e2e check).
    ///   genformations      — sinh lại 4 preset vào data/formations.json (ĐÈ bản cùng Id, có .bak).
    ///   gendocs            — sinh docs/config-reference.md từ ConfigSchema (bảng mô tả 106 trường).
    ///   validate           — soát lỗi mọi file trong Server/data/ và in ra chỗ sai. Thoát != 0 nếu có LỖI.
    ///   workbench [cổng]   — máy chủ API config, CHƯA có giao diện (mặc định 127.0.0.1:5177).
    ///                        Bàn công cụ THẬT nằm trong Unity: menu "CTXD/Bàn Công Cụ".
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "server";
            switch (mode)
            {
                case "selftest":     return SelfTest();
                case "client":       return TestClient();
                case "genformations": return GenFormations();
                case "gendocs":      return GenDocs();
                case "validate":     return Validate();
                case "workbench":    return Workbench(args);
                default:             new TcpServer().Run(); return 0;
            }
        }

        /// <summary>
        /// Bật máy chủ API config. Chạy tới khi bấm Ctrl+C.
        ///
        /// <para><b>ĐÂY KHÔNG PHẢI bàn công cụ để dùng.</b> Bàn công cụ thật là cửa sổ trong Unity —
        /// menu <c>CTXD/Bàn Công Cụ</c>. Đường web mới làm xong phần máy chủ (bảng mô tả, đọc/ghi,
        /// soát lỗi, kho art) rồi dừng lại khi chủ dự án chốt làm trong Unity; trang <c>index.html</c>
        /// hiện tại chỉ là trang tạm chứng minh cả hai đường đều thông.</para>
        ///
        /// <para>Giữ lại vì các điểm cuối này là cách duy nhất chạm tới bảng mô tả và bộ soát lỗi mà
        /// KHÔNG cần mở Unity — hữu ích cho việc dựng máy hoặc nối công cụ khác về sau. Có 43 test giữ.</para>
        ///
        /// <para>Cổng mặc định <see cref="WorkbenchHost.CongMacDinh"/> (5177), đổi được bằng
        /// <c>-- workbench 5180</c> — cần thiết khi máy đã có thứ khác chiếm cổng đó.</para>
        /// </summary>
        private static int Workbench(string[] args)
        {
            int port = WorkbenchHost.CongMacDinh;
            if (args.Length > 1)
            {
                if (!int.TryParse(args[1], out port) || port < 1 || port > 65535)
                {
                    // Nói ra chứ không lặng lẽ dùng mặc định: người gõ "workbench 51800" mà máy chủ
                    // im lặng mở 5177 thì họ sẽ ngồi chờ ở cổng không có ai.
                    Console.WriteLine($"[bàn công cụ] '{args[1]}' không phải số cổng hợp lệ (1–65535).");
                    return 1;
                }
            }

            // Nói TRƯỚC khi mở cổng: người gõ lệnh này đang mong một bàn công cụ, và im lặng để họ
            // mở trình duyệt rồi tự đoán vì sao trống trơn là đúng cái bệnh cả bộ công cụ chữa.
            Console.WriteLine("[bàn công cụ] LƯU Ý: đây mới là máy chủ API, CHƯA có giao diện.");
            Console.WriteLine("[bàn công cụ] Bàn công cụ để dùng nằm trong Unity: menu \"CTXD/Bàn Công Cụ\".");

            WorkbenchHost.Start(port, ResolveWebRoot(), ScenarioLoader.ResolveDataDir());
            return 0;
        }

        /// <summary>Tìm thư mục trang web (<c>www</c>). Cạnh exe TRƯỚC — đó là bản csproj vừa chép ra,
        /// khớp đúng với bản mã nguồn vừa biên dịch; không thấy thì lần ngược lên tìm gốc repo, cùng
        /// khuôn mẫu với <see cref="ResolveDocsDir"/> (số cấp phải lùi đổi theo cấu hình build, nên
        /// nhận ra gốc repo bằng DẤU HIỆU chứ không đếm cấp).</summary>
        private static string ResolveWebRoot()
        {
            string canhExe = Path.Combine(AppContext.BaseDirectory, "Workbench", "www");
            if (Directory.Exists(canhExe)) return canhExe;

            var d = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 8 && d != null; i++, d = d.Parent)
            {
                string ungVien = Path.Combine(d.FullName, "Server", "Workbench", "www");
                if (Directory.Exists(ungVien)) return ungVien;
            }
            // Không thấy: trả về chỗ đáng lẽ phải có — WorkbenchHost sẽ in rõ "KHÔNG TỒN TẠI"
            // ngay lúc khởi động, hơn là để người dùng gặp trang 404 trắng rồi tự đoán.
            return canhExe;
        }

        /// <summary>Số file JSON hỏng cú pháp gặp trong lượt <see cref="Validate"/>. Đếm riêng khỏi
        /// danh sách phát hiện: file không đọc nổi thì không soát được nội dung, nhưng vẫn phải làm
        /// lệnh thoát khác 0 — bảo "sạch" cho một file không nạp được là nói dối.</summary>
        private static int _fileHong;

        /// <summary>
        /// Soát toàn bộ dữ liệu config trong Server/data/ rồi in ra từng chỗ sai. Đây là ĐƯỜNG GỌI DUY
        /// NHẤT tới <see cref="Ctxd.Config.ConfigValidator"/> cho người được bàn giao: tab Editor trong
        /// Unity là kế hoạch sau, nên không có lệnh này thì thứ giá trị nhất của bộ công cụ nằm im.
        /// <para>Đọc JSON THÔ chứ không qua DTO — xem lý do ở đầu <see cref="Ctxd.Config.ValidationInput"/>:
        /// khoá gõ sai bốc hơi ngay lúc nạp, nhìn qua DTO thì không còn gì để soát.</para>
        /// <para>Thoát khác 0 khi có phát hiện mức LỖI (cảnh báo thì vẫn 0) — để sau này cắm vào quy
        /// trình tự động được mà không phải đọc chữ.</para>
        /// </summary>
        private static int Validate()
        {
            _fileHong = 0;
            string dir = ScenarioLoader.ResolveDataDir();
            Console.WriteLine($"[soát lỗi] đọc dữ liệu config trong '{dir}'");
            if (!Directory.Exists(dir))
            {
                Console.WriteLine($"[soát lỗi] KHÔNG thấy thư mục dữ liệu '{dir}' — không có gì để soát.");
                return 1;
            }

            var input = new Ctxd.Config.ValidationInput
            {
                Roster = DocJson(dir, "roster.json"),
                Formations = DocJson(dir, "formations.json"),
                Stages = DocJson(dir, "stages.json"),
                KnownVisualIds = KhoNgoaiHinh(dir),
                KnownStageFiles = new HashSet<string>(),
            };

            // Mọi *.json còn lại là một kịch bản trận đánh, tên file chính là Id màn.
            var tenKichBan = new List<string>();
            foreach (var f in Directory.GetFiles(dir, "*.json"))
            {
                if (!string.Equals(Path.GetExtension(f), ".json", StringComparison.OrdinalIgnoreCase))
                    continue;   // GetFiles("*.json") trên Windows còn vớ cả tên 8.3
                string id = Path.GetFileNameWithoutExtension(f);
                if (id == "roster" || id == "formations" || id == "stages") continue;
                input.KnownStageFiles.Add(id);
                try { input.Scenarios[id] = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(f)); }
                catch (Exception e)
                {
                    // File hỏng cú pháp: nói ngay và đi tiếp, chứ đừng để một dấu phẩy thừa làm câm
                    // cả lượt soát — người dùng cần thấy HẾT chỗ sai trong một lần chạy.
                    Console.WriteLine($"[soát lỗi] '{Path.GetFileName(f)}' KHÔNG đọc được (lỗi cú pháp JSON): {e.Message}");
                    _fileHong++;
                    continue;
                }
                tenKichBan.Add(id);
            }
            Console.WriteLine($"[soát lỗi] roster.json {Co(input.Roster)} · formations.json {Co(input.Formations)}"
                              + $" · stages.json {Co(input.Stages)} · {tenKichBan.Count} kịch bản: {IdList(tenKichBan)}");
            Console.WriteLine(input.KnownVisualIds == null
                ? "[soát lỗi] không thấy kho ngoại hình (Assets/Ctxd/Sample/Visuals) — BỎ QUA kiểm VisualId."
                : $"[soát lỗi] kho ngoại hình: {input.KnownVisualIds.Count} mã hình.");
            Console.WriteLine();

            var issues = Ctxd.Config.ConfigValidator.Validate(input);

            int loi = 0, canhBao = 0;
            string fileTruoc = null;
            foreach (var i in issues)
            {
                if (i.Level == Ctxd.Config.IssueLevel.Error) loi++; else canhBao++;
                // Một dòng trắng mỗi khi sang file khác — danh sách dài mà dính liền thì không ai đọc nổi.
                if (fileTruoc != null && fileTruoc != i.File) Console.WriteLine();
                fileTruoc = i.File;
                Console.WriteLine("  " + i);
            }

            if (issues.Count == 0 && _fileHong == 0)
            {
                Console.WriteLine($"Không phát hiện lỗi nào trong '{dir}'. Dữ liệu config SẠCH.");
                return 0;
            }

            Console.WriteLine();
            Console.WriteLine($"Tổng kết: {loi} lỗi, {canhBao} cảnh báo"
                              + (_fileHong > 0 ? $", và {_fileHong} file không đọc được." : "."));
            Console.WriteLine(loi + _fileHong > 0
                ? "  LỖI là chỗ game nuốt im lặng rồi chạy sai — phải sửa. Sửa xong chạy lại lệnh này."
                : "  Chỉ có cảnh báo: trận vẫn đánh được, nhưng có chỗ đang nói dối người chơi.");
            return loi + _fileHong > 0 ? 1 : 0;
        }

        private static string Co(Newtonsoft.Json.Linq.JObject o) => o == null ? "KHÔNG có" : "có";

        private static Newtonsoft.Json.Linq.JObject DocJson(string dir, string ten)
        {
            string p = Path.Combine(dir, ten);
            if (!File.Exists(p))
            {
                Console.WriteLine($"[soát lỗi] không thấy '{ten}' trong thư mục dữ liệu — bỏ qua file này.");
                return null;
            }
            try { return Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(p)); }
            catch (Exception e)
            {
                Console.WriteLine($"[soát lỗi] '{ten}' KHÔNG đọc được (lỗi cú pháp JSON): {e.Message}");
                _fileHong++;
                return null;
            }
        }

        /// <summary>Kho ngoại hình thật: Assets/Ctxd/Sample/Visuals/unit_&lt;id&gt;.asset. Thư mục dữ liệu
        /// là &lt;gốc&gt;/Server/data nên lùi hai cấp là về gốc repo.
        /// <para>Trả null khi không thấy kho — đúng quy ước của <see cref="Ctxd.Config.ValidationInput.KnownVisualIds"/>:
        /// null là "KHÔNG BIẾT, bỏ qua kiểm", chứ không phải "kho rỗng". Chạy tách rời repo mà kêu mọi
        /// VisualId là hỏng thì kêu oan toàn bộ.</para></summary>
        private static HashSet<string> KhoNgoaiHinh(string dataDir)
        {
            var goc = Directory.GetParent(dataDir)?.Parent;
            if (goc == null) return null;
            string vdir = Path.Combine(goc.FullName, "Assets", "Ctxd", "Sample", "Visuals");
            if (!Directory.Exists(vdir)) return null;

            var ids = new HashSet<string>();
            foreach (var f in Directory.GetFiles(vdir, "unit_*.asset"))
                ids.Add(Path.GetFileNameWithoutExtension(f).Substring("unit_".Length));
            return ids;
        }

        /// <summary>
        /// Sinh docs/config-reference.md từ bảng mô tả <see cref="Ctxd.Config.ConfigSchema"/> — tài liệu
        /// tra cứu cho người KHÔNG BIẾT LẬP TRÌNH được bàn giao repo để config game. Ghi đè toàn bộ file
        /// mỗi lần chạy (đây là nội dung SINH TỰ ĐỘNG, không có phần người dùng tự viết cần giữ lại).
        /// </summary>
        private static int GenDocs()
        {
            string docsDir = ResolveDocsDir();
            string outPath = Path.Combine(docsDir, "config-reference.md");

            string md = Ctxd.Config.ConfigDocGen.ToMarkdown();
            File.WriteAllText(outPath, md);
            Console.WriteLine($"[server] đã ghi tài liệu tra cứu config → '{outPath}'.");
            return 0;
        }

        /// <summary>Tìm thư mục docs/ ở GỐC REPO — cùng khuôn mẫu với <c>ScenarioLoader.ResolveDataDir</c>:
        /// đi ngược từ thư mục chạy exe (sâu khác nhau giữa build Debug/Release) tới khi gặp một thư mục
        /// vừa có "docs" vừa có "Server" ngay cạnh nhau (dấu hiệu chắc chắn đây là gốc repo, không phải
        /// đi lùi một số cấp cố định — số cấp đó đổi tuỳ cấu hình build).</summary>
        private static string ResolveDocsDir()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 8 && d != null; i++, d = d.Parent)
            {
                string candidate = Path.Combine(d.FullName, "docs");
                if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(d.FullName, "Server")))
                    return candidate;
            }
            // Không tìm thấy (hiếm — thường chỉ khi chạy tách rời repo): dựng ngay cạnh exe, còn hơn ném lỗi.
            string fallback = Path.Combine(AppContext.BaseDirectory, "docs");
            Directory.CreateDirectory(fallback);
            return fallback;
        }

        /// <summary>
        /// Sinh lại 4 preset đội hình ra data/formations.json. Preset ĐÈ bản cùng Id — kể cả bản người dùng đã
        /// chỉnh tay (đó chính là mục đích của lệnh: dựng lại preset chuẩn); đội hình mang Id KHÁC giữ nguyên.
        /// Vì lệnh này xoá được công sức người dùng: sao lưu .bak trước khi ghi, và in rõ id nào bị đè / id nào giữ.
        /// </summary>
        private static int GenFormations()
        {
            string outPath = Path.Combine(ScenarioLoader.ResolveDataDir(), FormationLoader.FileName);

            List<FormationDto> existing = null;
            if (File.Exists(outPath))
            {
                try { existing = Wire.Deserialize<FormationLibraryDto>(File.ReadAllText(outPath))?.Formations; }
                catch (Exception e)
                {
                    // File hỏng → DỪNG, không ghi: ghi đè lúc này là xoá mất bản người dùng đang sửa dở.
                    Console.WriteLine($"[server] '{outPath}' hỏng — KHÔNG ghi đè để giữ nguyên bản của bạn: {e.Message}");
                    return 1;
                }
                string bak = outPath + ".bak";
                File.Copy(outPath, bak, true);
                Console.WriteLine($"[server] sao lưu bản cũ → '{bak}'.");
            }

            var merged = FormationPresets.MergePresets(FormationPresets.All(4, 3), existing,
                                                       out var overwritten, out var kept);
            var dto = new FormationLibraryDto { Formations = merged };

            File.WriteAllText(outPath, FormationLoader.ToJson(dto));
            Console.WriteLine($"[server] đã ghi {dto.Formations.Count} đội hình vào '{outPath}'.");
            Console.WriteLine($"[server] đè {overwritten.Count} preset: {IdList(overwritten)}" +
                              $" | giữ {kept.Count} của người dùng: {IdList(kept)}");
            return 0;
        }

        private static string IdList(List<string> ids) => ids.Count == 0 ? "(không có)" : string.Join(", ", ids);

        // ── selftest: proves the shared P0 contract + P1 session work offline ────
        private static int _fail;
        private static void Check(string name, bool ok)
        {
            Console.WriteLine($"  [{(ok ? "ok" : "FAIL")}] {name}");
            if (!ok) _fail++;
        }

        private static int SelfTest()
        {
            Console.WriteLine("== P0 framing + wire round-trip ==");
            using (var ms = new MemoryStream())
            {
                Framing.WriteFrame(ms, Wire.Serialize(Command.TestApi(TestApiKind.KillRow, SideRef.DEF)));
                ms.Position = 0;
                var back = Wire.Deserialize<Command>(Framing.ReadFrame(ms));
                Check("Command.Type==TestApi", back.Type == ClientMsgType.TestApi);
                Check("Command.TestKind==KillRow", back.TestKind == TestApiKind.KillRow);
                Check("Command.Side==DEF", back.Side == SideRef.DEF);
                Check("Command.TargetFaction==Defense", back.TargetFaction == Faction.Defense);
            }
            using (var ms = new MemoryStream())
            {
                var events = new List<BattleEvent>
                {
                    new BattleEvent { Type = BattleEventType.UnitKilled, Exp = 42, Amount = 1234, Count = 1 },
                    new BattleEvent { Type = BattleEventType.SkillCast, TacticName = "Võ Thần Phụ Thể", Awakened = true },
                };
                Framing.WriteFrame(ms, Wire.Serialize(ServerMsg.Batch(events)));
                ms.Position = 0;
                var back = Wire.Deserialize<ServerMsg>(Framing.ReadFrame(ms));
                Check("ServerMsg.Type==Events", back.Type == ServerMsgType.Events);
                Check("Event[0].Exp==42", back.Events[0].Exp == 42);
                Check("Event[0].Type==UnitKilled", back.Events[0].Type == BattleEventType.UnitKilled);
                Check("Event[1].Awakened", back.Events[1].Awakened);
                Check("Event[1].TacticName roundtrips CJK/diacritics", back.Events[1].TacticName == "Võ Thần Phụ Thể");
            }

            Console.WriteLine("== P1 session smoke (server-authoritative, in-process) ==");
            var dto = ScenarioLoader.Load();
            var session = new BattleSession(dto.ToSetup(ScenarioLoader.LoadFormations()));
            var begin = session.Begin();
            var snap = session.Snapshot();
            Console.WriteLine($"  begin: {begin.Count} events; lineup ATT={snap.Offense.Queue.Count} DEF={snap.Defense.Queue.Count}");
            Check("BattleStart emitted", begin.Count > 0);
            Check("lineups non-empty", snap.Offense.Queue.Count > 0 && snap.Defense.Queue.Count > 0);

            // Phase-1 geometry: formation present, per-group troop types, row-by-row KillRow.
            var off0 = snap.Offense.Queue[0];
            Check("formation built (rows>0)", off0.Formation != null && off0.Formation.Count > 0);
            bool mixed = false;
            if (off0.Formation != null && off0.Formation.Count > 0)
            {
                var t0 = off0.Formation[0].Groups.Count > 0 ? off0.Formation[0].Groups[0].Troop : TroopType.ThuongBinh;
                foreach (var r in off0.Formation) foreach (var g in r.Groups) if (g.Troop != t0) mixed = true;
            }
            int gpr = off0.Formation != null && off0.Formation.Count > 0 ? off0.Formation[0].Groups.Count : 0;
            Console.WriteLine($"  {off0.DisplayName}: rows={off0.Formation?.Count}, groups/row={gpr}, mixedTroopTypes={mixed}");
            Check("offense general has mixed troop types", mixed);

            var defA = session.Snapshot().Defense; var dA = defA.Queue[defA.ActiveIndex];
            int rowsBefore = LivingRows(dA);
            session.TestApi(TestApiKind.KillRow, Faction.Defense);
            var defB = session.Snapshot().Defense; var dB = defB.Queue[defB.ActiveIndex];
            int rowsAfter = LivingRows(dB);
            Console.WriteLine($"  KillRow DEF: livingRows {rowsBefore} -> {rowsAfter}");
            Check("KillRow removes exactly 1 front row", rowsBefore - rowsAfter == 1);

            // Phase 2: deputy (phó tướng) in the lineup + reinforcement = strongest reserve.
            bool hasDeputy = false;
            foreach (var c in snap.Offense.Queue) if (c.DisplayName != null && c.DisplayName.Contains("Phó")) hasDeputy = true;
            Check("offense lineup has a deputy (phó tướng)", hasDeputy);
            int qBefore = session.Snapshot().Offense.Queue.Count;
            session.TestApi(TestApiKind.AddUnit, Faction.Offense);
            var oq = session.Snapshot().Offense.Queue;
            string added = oq.Count > qBefore ? oq[oq.Count - 1].DisplayName : "none";
            Console.WriteLine($"  AddUnit ATT → '{added}' (queue {qBefore}→{oq.Count})");
            Check("reinforcement = strongest reserve (Khương Duy)", added != null && added.Contains("Khương Duy"));

            foreach (TestApiKind k in Enum.GetValues(typeof(TestApiKind)))
                foreach (SideRef s in Enum.GetValues(typeof(SideRef)))
                {
                    var ev = session.TestApi(k, s == SideRef.ATT ? Faction.Offense : Faction.Defense);
                    string types = ev.Count > 0 ? string.Join(",", ev.ConvertAll(e => e.Type.ToString())) : "(none)";
                    Console.WriteLine($"  TEST {k}/{s}: {ev.Count} events  [{types}]");
                    Check($"TEST {k}/{s} produced events", ev.Count > 0);
                }

            for (int i = 0; i < 8 && !session.IsOver; i++)
                session.Step(new TurnInput((Stance)(i % 3), i % 2 == 0));
            Console.WriteLine($"  after stance rounds: round={session.Snapshot().Round}, outcome={session.Outcome}");

            Console.WriteLine(_fail == 0 ? "SELFTEST OK" : $"SELFTEST FAILED ({_fail} checks)");
            return _fail == 0 ? 0 : 1;
        }

        // ── client: scripted end-to-end over the real socket ─────────────────────
        private static int TestClient()
        {
            using var client = new TcpClient();
            client.Connect("127.0.0.1", 5005);
            client.NoDelay = true;
            var stream = client.GetStream();

            var reader = new Thread(() =>
            {
                try
                {
                    while (true)
                    {
                        string json = Framing.ReadFrame(stream);
                        if (json == null) break;
                        PrintMsg(Wire.Deserialize<ServerMsg>(json));
                    }
                }
                catch (Exception ex) { Console.WriteLine($"[client] reader stopped: {ex.Message}"); }
            }) { IsBackground = true };
            reader.Start();

            void Send(Command c) { Framing.WriteFrame(stream, Wire.Serialize(c)); Thread.Sleep(250); }

            Send(Command.JoinBattle());
            Send(Command.StartBattle());   // confirm lobby (default order) → battle begins
            Send(Command.TestApi(TestApiKind.Attack, SideRef.ATT));
            Send(Command.TestApi(TestApiKind.UseSkill, SideRef.ATT));
            Send(Command.TestApi(TestApiKind.KillRow, SideRef.DEF));
            Send(Command.TestApi(TestApiKind.KillRandom, SideRef.DEF));
            Send(Command.TestApi(TestApiKind.AddUnit, SideRef.DEF));
            Send(Command.ChooseStance(Stance.DotKich));
            Send(Command.ChooseStance(Stance.TanCong, awaken: true));
            Thread.Sleep(500);
            Console.WriteLine("[client] done.");
            return 0;
        }

        private static void PrintMsg(ServerMsg msg)
        {
            switch (msg.Type)
            {
                case ServerMsgType.Lobby:
                    Console.WriteLine($"[client] Lobby: {msg.Snapshot.Offense.Queue.Count} generals to arrange");
                    break;
                case ServerMsgType.BattleStart:
                    Console.WriteLine($"[client] BattleStart: {msg.Snapshot.Offense.Nation} vs {msg.Snapshot.Defense.Nation}, " +
                                      $"ATT={msg.Snapshot.Offense.Queue.Count} DEF={msg.Snapshot.Defense.Queue.Count}, +{msg.Events.Count} events");
                    break;
                case ServerMsgType.Events:
                    Console.WriteLine($"[client] Events x{msg.Events.Count}: " + string.Join(", ", msg.Events.ConvertAll(e => e.Type.ToString())));
                    foreach (var e in msg.Events) if (!string.IsNullOrEmpty(e.Text)) Console.WriteLine($"           · {e}");
                    break;
                case ServerMsgType.State:
                    Console.WriteLine($"[client] State: round {msg.Snapshot.Round}, ATT troops={Total(msg.Snapshot.Offense)} DEF troops={Total(msg.Snapshot.Defense)}");
                    break;
                case ServerMsgType.BattleEnd:
                    Console.WriteLine($"[client] BattleEnd: {msg.Outcome}");
                    break;
                case ServerMsgType.Error:
                    Console.WriteLine($"[client] Error: {msg.Text}");
                    break;
            }
        }

        private static int Total(SideSnapshot s) { int t = 0; foreach (var c in s.Queue) t += c.Troops; return t; }

        private static int LivingRows(CombatantSnapshot c)
        {
            if (c?.Formation == null) return 0;
            int n = 0;
            foreach (var r in c.Formation) { bool alive = false; foreach (var g in r.Groups) if (g.Soldiers > 0) alive = true; if (alive) n++; }
            return n;
        }
    }
}
