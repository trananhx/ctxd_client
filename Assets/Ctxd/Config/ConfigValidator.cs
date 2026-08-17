// ─────────────────────────────────────────────────────────────────────────────
//  FILE NÀY CỐ Ý KHÔNG BIÊN DỊCH TRONG UNITY — đọc trước khi gỡ #if.
//
//  Bộ soát lỗi phải đọc được các DTO (GeneralDto, ScenarioDto, FormationDto…),
//  mà chúng nằm ở Server/ScenarioLoader.cs + Server/FormationLoader.cs — NGOÀI
//  thư mục Assets/. Unity chỉ biên dịch những gì trong Assets/ và Packages/, nên
//  Assembly-CSharp KHÔNG hề có namespace Ctxd.Server: để file này lọt vào Unity
//  là cả client đứng biên dịch (CS0234), không riêng gì bộ soát lỗi.
//
//  Hai project ĐANG dùng file này biên dịch bình thường vì chúng nạp cả hai phía:
//    · Tests/CtxdSim.Tests/CtxdSim.Tests.csproj — Assets/Ctxd/Config + Server/*.cs
//    · Server/CtxdServer.csproj — Server/*.cs (thêm Assets/Ctxd/Config khi cần)
//
//  Tab Editor ở kế hoạch sau muốn gọi ConfigValidator thì phải giải bài toán DTO
//  trước (đưa DTO vào Assets/, hoặc tách một assembly dùng chung) — GỠ #if MÀ
//  KHÔNG LÀM VIỆC ĐÓ thì Unity đỏ ngay. Lúc ấy lỗi sẽ nổ ở chỗ gọi ("không tìm
//  thấy ConfigValidator"), đúng nơi cần sửa, chứ không phải nổ trên đầu cả client.
// ─────────────────────────────────────────────────────────────────────────────
#if !UNITY_5_3_OR_NEWER

using System;
using System.Collections.Generic;
using Ctxd.Battle.Sim.Net;
using Ctxd.Server;

namespace Ctxd.Config
{
    /// <summary>
    /// Mọi thứ bộ soát lỗi cần, TIÊM TỪ NGOÀI VÀO — nó không tự đọc đĩa và không đụng Unity.
    /// <para>Nhờ vậy test chạy tất định (không phụ thuộc file thật trong Server/data đang là gì),
    /// và phần chỉ Unity mới biết — danh sách ngoại hình CÓ THẬT trong kho art — do tab Editor
    /// nạp giúp ở đợt sau.</para>
    /// </summary>
    public sealed class ValidationInput
    {
        /// <summary>Tướng chọn được, từ roster.json.</summary>
        public List<GeneralDto> Roster = new List<GeneralDto>();
        /// <summary>Thư viện đội hình, từ formations.json.</summary>
        public FormationLibraryDto Formations;
        /// <summary>Thẻ giới thiệu màn chơi, từ stages.json.</summary>
        public List<StageInfo> Stages = new List<StageInfo>();
        /// <summary>Trận đánh thật, tra theo Id màn: "stage_khanhvang" → nội dung stage_khanhvang.json.</summary>
        public Dictionary<string, ScenarioDto> Scenarios = new Dictionary<string, ScenarioDto>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Mã ngoại hình CÓ THẬT trong kho art.
        /// <para><b>null nghĩa là "BỎ QUA kiểm này"</b>, KHÔNG phải "kho rỗng" — nơi gọi chạy ngoài
        /// Unity thì không có cách nào biết kho art, và kêu lỗi lúc đó là kêu oan toàn bộ.</para></summary>
        public HashSet<string> KnownVisualIds;

        /// <summary>Id màn CÓ THẬT file kịch bản kèm theo (tên file bỏ đuôi .json).
        /// null cũng nghĩa là bỏ qua kiểm, cùng lý do với <see cref="KnownVisualIds"/>.</summary>
        public HashSet<string> KnownStageFiles;
    }

    /// <summary>
    /// Bộ soát lỗi dữ liệu config — liều thuốc cho căn bệnh lớn nhất của dự án: server NUỐT IM LẶNG
    /// mọi enum gõ sai (<c>Enum.TryParse</c> hỏng thì rơi về mặc định, trận vẫn chạy, không ai hay).
    /// Ở đây ta nói thẳng ra chỗ sai, kèm "ý bạn là X phải không".
    /// <para><b>Dữ liệu sạch thì trả về danh sách RỖNG.</b> Đây là ràng buộc thiết kế chứ không phải
    /// chi tiết cài đặt: bộ soát lỗi kêu vu vơ thì người dùng tắt nó đi, và thế là mất sạch giá trị.
    /// Vì vậy mọi trường bỏ trống đều được coi là "dùng mặc định" — hợp lệ, không kêu.</para>
    /// </summary>
    public static class ConfigValidator
    {
        const string FileRoster = "roster.json";
        const string FileFormations = "formations.json";
        const string FileStages = "stages.json";

        public static List<ConfigIssue> Validate(ValidationInput input)
        {
            var issues = new List<ConfigIssue>();
            if (input == null) return issues;
            var known = new Known(input);

            SoatThuVienDoiHinh(input, known, issues);

            if (input.Roster != null)
                for (int i = 0; i < input.Roster.Count; i++)
                    SoatTuong(input.Roster[i], FileRoster, $"Generals[{i}]", known, issues);

            SoatManChoi(input, known, issues);

            // Duyệt theo khoá đã SẮP XẾP: Dictionary không hứa thứ tự, mà danh sách lỗi nhảy lung
            // tung giữa hai lần chạy thì không so được với lần trước.
            if (input.Scenarios != null)
                foreach (var id in SapXep(input.Scenarios.Keys))
                    SoatKichBan(input.Scenarios[id], string.IsNullOrEmpty(id) ? "scenario.json" : id + ".json",
                                known, issues);

            return issues;
        }

        // ── Thư viện đội hình ────────────────────────────────────────────────────

        static void SoatThuVienDoiHinh(ValidationInput input, Known known, List<ConfigIssue> issues)
        {
            var lib = input.Formations;
            if (lib == null || lib.Formations == null) return;

            var daGap = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lib.Formations.Count; i++)
            {
                var f = lib.Formations[i];
                if (f == null) continue;
                // Kèm Id ngay trong đường dẫn: người đọc nhận ra đội hình mình vừa sửa nhanh hơn
                // nhiều so với việc đếm xem "Formations[7]" là cái nào.
                string path = string.IsNullOrEmpty(f.Id) ? $"Formations[{i}]" : $"Formations[{i}]({f.Id})";

                if (string.IsNullOrEmpty(f.Id))
                    Them(issues, IssueLevel.Error, FileFormations, Noi(path, "Id"),
                         "đội hình không có Id — không tướng nào gọi tới được, và thư viện bỏ nó lúc nạp.");
                else if (!daGap.Add(f.Id))
                    Them(issues, IssueLevel.Error, FileFormations, Noi(path, "Id"),
                         $"Id '{f.Id}' bị trùng với một đội hình khai trước — thư viện chỉ giữ được một bản, " +
                         "bản kia mất hút mà không ai hay.");

                if (f.Cells == null || f.Cells.Count == 0)
                    Them(issues, IssueLevel.Error, FileFormations, Noi(path, "Cells"),
                         "đội hình không có ô nào — server cảnh báo rồi cho tướng rơi về khối vuông mặc định, " +
                         "và tướng KHÔNG ăn được hệ số thưởng của đội hình.");

                SoatDanhSachEnum("formation", "FavouredTroops", f.FavouredTroops, FileFormations, path, issues);

                if (f.Cells == null) continue;
                for (int c = 0; c < f.Cells.Count; c++)
                {
                    var o = f.Cells[c];
                    if (o == null) continue;
                    string cpath = $"{path}.Cells[{c}]";
                    SoatEnum("cell", "Troop", o.Troop, FileFormations, cpath, issues);
                    SoatNgoaiHinh(known, o.VisualId, FileFormations, Noi(cpath, "VisualId"), issues);
                }
            }
        }

        // ── Tướng (đệ quy: phó tướng, chiến pháp, biến thể, chương trình rule) ───

        static void SoatTuong(GeneralDto g, string file, string path, Known known, List<ConfigIssue> issues)
        {
            if (g == null) return;

            // (1) enum gõ sai — chỗ server nuốt im lặng nhiều nhất
            SoatEnum("general", "Troop", g.Troop, file, path, issues);
            SoatEnum("general", "RowShape", g.RowShape, file, path, issues);
            SoatDanhSachEnum("general", "RowShapes", g.RowShapes, file, path, issues);
            SoatKhoaBang("general", "TerrainBonus", g.TerrainBonus, file, path, issues);
            SoatKhoaBang("general", "CounterVsTroop", g.CounterVsTroop, file, path, issues);

            // Formation là BẢNG hai chiều (hàng × nhóm) nên không dùng lại được hàm danh sách phẳng.
            var fSpec = Spec("general", "Formation");
            if (g.Formation != null && fSpec != null)
                for (int r = 0; r < g.Formation.Count; r++)
                {
                    var hang = g.Formation[r];
                    if (hang == null) continue;
                    for (int c = 0; c < hang.Count; c++)
                        SoatGiaTriEnum(fSpec.Allowed, hang[c], file, $"{path}.Formation[{r}][{c}]", issues);
                }

            // (2) tham chiếu đội hình hỏng
            bool coDoiHinh = !string.IsNullOrEmpty(g.FormationId);
            if (coDoiHinh && !known.FormationIds.Contains(g.FormationId))
                Them(issues, IssueLevel.Error, file, Noi(path, "FormationId"),
                     $"đội hình '{g.FormationId}' không có trong thư viện — server cho tướng rơi về đường cũ, " +
                     "và tướng KHÔNG ăn được hệ số thưởng của đội hình.",
                     GoiY(g.FormationId, known.FormationIdList));

            // (3) ngoại hình không có trong kho
            SoatNgoaiHinh(known, g.VisualId, file, Noi(path, "VisualId"), issues);
            SoatNgoaiHinh(known, g.LowHpVisualId, file, Noi(path, "LowHpVisualId"), issues);
            SoatNgoaiHinh(known, g.LastRowMiddleVisualId, file, Noi(path, "LastRowMiddleVisualId"), issues);

            // (4) khai thừa — không hỏng trận, nhưng người config tưởng mình vừa chỉnh một thứ
            //     mà thật ra nó bị vứt đi. Cảnh báo, không phải lỗi.
            if (coDoiHinh)
            {
                if (g.Deputy != null)
                    Them(issues, IssueLevel.Warning, file, Noi(path, "Deputy"),
                         "khai cả FormationId lẫn Deputy — server giữ đội hình thư viện và BỎ QUA phó tướng.");
                if (!string.IsNullOrEmpty(g.RowShape))
                    Them(issues, IssueLevel.Warning, file, Noi(path, "RowShape"),
                         "khai cả FormationId lẫn RowShape — đội hình thư viện thắng, RowShape bị bỏ qua.");
                if (g.RowShapes != null && g.RowShapes.Count > 0)
                    Them(issues, IssueLevel.Warning, file, Noi(path, "RowShapes"),
                         "khai cả FormationId lẫn RowShapes — đội hình thư viện thắng, RowShapes bị bỏ qua.");
                if (g.Formation != null && g.Formation.Count > 0)
                    Them(issues, IssueLevel.Warning, file, Noi(path, "Formation"),
                         "khai cả FormationId lẫn Formation — đội hình thư viện thắng, Formation bị bỏ qua.");
            }

            // (8) lệch cấu trúc của ĐƯỜNG CŨ. Chỉ xét khi không có FormationId: có rồi thì cả hai
            //     trường đều bị bỏ qua, kêu thêm ở đây chỉ là kêu hai lần một chuyện.
            if (!coDoiHinh && g.Formation != null && g.Formation.Count > 0 && g.Rows != g.Formation.Count)
                Them(issues, IssueLevel.Warning, file, Noi(path, "Rows"),
                     $"Formation khai {g.Formation.Count} hàng nhưng Rows = {g.Rows} — trận đánh theo Formation, " +
                     "còn thẻ tướng ở màn \"Chọn tướng\" khoe theo Rows, nên thẻ nói dối người chơi.");

            if (g.Deputy != null) SoatTuong(g.Deputy, file, Noi(path, "Deputy"), known, issues);
            if (g.Skill1 != null) SoatChienPhap(g.Skill1, file, Noi(path, "Skill1"), issues);
            if (g.Skill2 != null) SoatChienPhap(g.Skill2, file, Noi(path, "Skill2"), issues);
            if (g.Skill2Variants != null)
                for (int i = 0; i < g.Skill2Variants.Count; i++)
                    SoatChienPhap(g.Skill2Variants[i], file, $"{path}.Skill2Variants[{i}]", issues);
        }

        static void SoatChienPhap(TacticDto t, string file, string path, List<ConfigIssue> issues)
        {
            if (t == null) return;
            SoatEnum("tactic", "Kind", t.Kind, file, path, issues);
            SoatEnum("tactic", "TerrainTag", t.TerrainTag, file, path, issues);
            if (t.Program == null) return;
            for (int i = 0; i < t.Program.Count; i++)
                SoatBuocRule(t.Program[i], file, $"{path}.Program[{i}]", issues);
        }

        static void SoatBuocRule(RuleStepDto s, string file, string path, List<ConfigIssue> issues)
        {
            if (s == null) return;
            SoatEnum("rulestep", "Scope", s.Scope, file, path, issues);
            SoatEnum("rulestep", "Rows", s.Rows, file, path, issues);
            SoatEnum("rulestep", "Condition", s.Condition, file, path, issues);
            SoatEnum("rulestep", "CondTerrain", s.CondTerrain, file, path, issues);
            SoatEnum("rulestep", "CondTroop", s.CondTroop, file, path, issues);
            SoatEnum("rulestep", "Action", s.Action, file, path, issues);
            SoatEnum("rulestep", "Dist", s.Dist, file, path, issues);
            SoatDanhSachEnum("rulestep", "TroopFilter", s.TroopFilter, file, path, issues);
        }

        // ── Màn chơi + soát chéo thẻ màn ↔ trận thật ─────────────────────────────

        static void SoatManChoi(ValidationInput input, Known known, List<ConfigIssue> issues)
        {
            if (input.Stages == null) return;
            for (int i = 0; i < input.Stages.Count; i++)
            {
                var st = input.Stages[i];
                if (st == null) continue;
                string path = string.IsNullOrEmpty(st.Id) ? $"Stages[{i}]" : $"Stages[{i}]({st.Id})";

                SoatEnum("stage", "Terrain", st.Terrain, FileStages, path, issues);

                if (string.IsNullOrEmpty(st.Id))
                {
                    Them(issues, IssueLevel.Error, FileStages, Noi(path, "Id"),
                         "màn chơi không có Id — Id vừa là khoá vừa LÀ TÊN FILE kịch bản, thiếu nó thì " +
                         "không bấm vào màn được.");
                    continue;
                }

                // (7) thiếu file kịch bản
                if (known.StageFiles != null && !known.StageFiles.Contains(st.Id))
                    Them(issues, IssueLevel.Error, FileStages, Noi(path, "Id"),
                         $"màn chơi '{st.Id}' không có file kịch bản '{st.Id}.json' — bấm vào màn sẽ không tìm " +
                         "thấy trận và game rơi về một trận mặc định dựng sẵn.",
                         GoiY(st.Id, known.StageFiles));

                SoatCheoTheMan(st, path, input, issues);
            }
        }

        /// <summary>
        /// Thẻ màn (stages.json) là LỜI QUẢNG CÁO gõ tay, trận thật nằm ở &lt;Id&gt;.json. Hai file
        /// không tự đồng bộ và trước nay KHÔNG có gì báo khi chúng lệch — sửa địa hình trong kịch bản
        /// rồi quên sửa thẻ thì thẻ cứ thế nói dối người chơi, mãi mãi.
        /// <para>Cảnh báo chứ không phải lỗi: trận vẫn đánh được, chỉ là thẻ sai.</para>
        /// </summary>
        static void SoatCheoTheMan(StageInfo st, string path, ValidationInput input, List<ConfigIssue> issues)
        {
            if (input.Scenarios == null) return;
            ScenarioDto sc;
            if (!input.Scenarios.TryGetValue(st.Id, out sc) || sc == null) return;

            if (!string.IsNullOrEmpty(st.Terrain) && !string.IsNullOrEmpty(sc.Terrain)
                && !string.Equals(st.Terrain, sc.Terrain, StringComparison.OrdinalIgnoreCase))
                Them(issues, IssueLevel.Warning, FileStages, Noi(path, "Terrain"),
                     $"thẻ màn ghi địa hình '{st.Terrain}' nhưng trận thật trong '{st.Id}.json' đánh ở " +
                     $"'{sc.Terrain}' — thẻ hứa một đằng, đánh ra một nẻo.");

            if (!string.IsNullOrEmpty(st.DefenseNation) && !string.IsNullOrEmpty(sc.DefenseNation)
                && !string.Equals(st.DefenseNation, sc.DefenseNation, StringComparison.Ordinal))
                Them(issues, IssueLevel.Warning, FileStages, Noi(path, "DefenseNation"),
                     $"thẻ màn ghi phe địch là '{st.DefenseNation}' nhưng trong trận tên phe hiện ra là " +
                     $"'{sc.DefenseNation}'.");

            int thatSu = sc.Defense == null ? 0 : sc.Defense.Count;
            if (st.EnemyCount != thatSu)
                Them(issues, IssueLevel.Warning, FileStages, Noi(path, "EnemyCount"),
                     $"thẻ màn khoe {st.EnemyCount} tướng địch nhưng trận thật có {thatSu} — con số này gõ tay, " +
                     "KHÔNG tự đếm từ file kịch bản.");
        }

        // ── Kịch bản ─────────────────────────────────────────────────────────────

        static void SoatKichBan(ScenarioDto sc, string file, Known known, List<ConfigIssue> issues)
        {
            if (sc == null) return;
            SoatEnum("scenario", "Terrain", sc.Terrain, file, "", issues);
            SoatDoiQuan(sc.Offense, "Offense", file, known, issues);
            SoatDoiQuan(sc.Defense, "Defense", file, known, issues);
            SoatDoiQuan(sc.OffenseReserve, "OffenseReserve", file, known, issues);
            SoatDoiQuan(sc.DefenseReserve, "DefenseReserve", file, known, issues);
        }

        static void SoatDoiQuan(List<GeneralDto> ds, string ten, string file, Known known, List<ConfigIssue> issues)
        {
            if (ds == null) return;
            for (int i = 0; i < ds.Count; i++) SoatTuong(ds[i], file, $"{ten}[{i}]", known, issues);
        }

        // ── Mấy hàm dùng chung ───────────────────────────────────────────────────

        /// <summary>Giá trị enum khai sai → LỖI kèm gợi ý. Bỏ trống KHÔNG phải lỗi: server dùng mặc định
        /// và bảng mô tả đã ghi rõ mặc định là gì.</summary>
        static void SoatEnum(string bang, string truong, string giaTri, string file, string path,
                             List<ConfigIssue> issues)
        {
            var spec = Spec(bang, truong);
            if (spec != null) SoatGiaTriEnum(spec.Allowed, giaTri, file, Noi(path, truong), issues);
        }

        /// <summary>Danh sách mà từng PHẦN TỬ là tên enum (FavouredTroops, RowShapes, TroopFilter…).</summary>
        static void SoatDanhSachEnum(string bang, string truong, IList<string> ds, string file, string path,
                                     List<ConfigIssue> issues)
        {
            var spec = Spec(bang, truong);
            if (spec == null || ds == null) return;
            for (int i = 0; i < ds.Count; i++)
                SoatGiaTriEnum(spec.Allowed, ds[i], file, $"{Noi(path, truong)}[{i}]", issues);
        }

        /// <summary>Bảng cặp KHOÁ→SỐ mà KHOÁ là tên enum (TerrainBonus, CounterVsTroop). Khoá gõ sai
        /// bị server bỏ qua, tướng mất trắng phần thiên phú mà người config tưởng đã cho nó.</summary>
        static void SoatKhoaBang(string bang, string truong, Dictionary<string, double> map, string file,
                                 string path, List<ConfigIssue> issues)
        {
            var spec = Spec(bang, truong);
            if (spec == null || map == null) return;
            foreach (var khoa in SapXep(map.Keys))
                SoatGiaTriEnum(spec.Allowed, khoa, file, $"{Noi(path, truong)}[{khoa}]", issues);
        }

        static void SoatGiaTriEnum(string[] allowed, string giaTri, string file, string duongDan,
                                   List<ConfigIssue> issues)
        {
            if (allowed == null || allowed.Length == 0 || string.IsNullOrEmpty(giaTri)) return;
            foreach (var a in allowed)
                if (string.Equals(a, giaTri, StringComparison.OrdinalIgnoreCase)) return;
            Them(issues, IssueLevel.Error, file, duongDan,
                 $"'{giaTri}' không nằm trong danh sách hợp lệ ({string.Join(" · ", allowed)}) — " +
                 "server nuốt im lặng rồi dùng giá trị mặc định, trận vẫn chạy nhưng chạy sai.",
                 GoiY(giaTri, allowed));
        }

        static void SoatNgoaiHinh(Known known, string giaTri, string file, string duongDan, List<ConfigIssue> issues)
        {
            // null = nơi gọi KHÔNG BIẾT kho art (chạy ngoài Unity) → bỏ qua, chứ không phải "kho rỗng".
            if (known.VisualIds == null || string.IsNullOrEmpty(giaTri)) return;
            if (known.VisualIds.Contains(giaTri)) return;
            Them(issues, IssueLevel.Error, file, duongDan,
                 $"ngoại hình '{giaTri}' không có trong kho art — quân sẽ hiện bằng hình mặc định theo binh chủng.",
                 GoiY(giaTri, known.VisualIds));
        }

        static void Them(List<ConfigIssue> issues, IssueLevel level, string file, string path, string message,
                         string suggestion = "")
            => issues.Add(new ConfigIssue
            {
                Level = level, File = file, Path = path, Message = message, Suggestion = suggestion ?? "",
            });

        static string GoiY(string sai, IEnumerable<string> ungVien)
        {
            var gan = Suggest.Closest(sai, ungVien);
            return string.IsNullOrEmpty(gan) ? "" : $"ý bạn là {gan}?";
        }

        static FieldSpec Spec(string bang, string truong)
        {
            var t = ConfigSchema.Get(bang);
            return t == null ? null : t.Field(truong);
        }

        /// <summary>Nối đường dẫn, bỏ dấu chấm thừa ở gốc file (kịch bản khai trường ngay ở gốc).</summary>
        static string Noi(string path, string truong)
            => string.IsNullOrEmpty(path) ? truong : path + "." + truong;

        static List<string> SapXep(IEnumerable<string> nguon)
        {
            var l = new List<string>(nguon);
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        /// <summary>Tra cứu dựng sẵn một lần cho cả lượt soát.</summary>
        sealed class Known
        {
            public readonly HashSet<string> FormationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            /// <summary>Cùng nội dung với <see cref="FormationIds"/> nhưng giữ thứ tự khai — dùng làm
            /// ứng viên gợi ý, để "ý bạn là…" luôn ra cùng một đáp án giữa các lần chạy.</summary>
            public readonly List<string> FormationIdList = new List<string>();
            public readonly HashSet<string> VisualIds;
            public readonly HashSet<string> StageFiles;

            public Known(ValidationInput input)
            {
                VisualIds = input.KnownVisualIds;
                StageFiles = input.KnownStageFiles;
                var lib = input.Formations;
                if (lib == null || lib.Formations == null) return;
                foreach (var f in lib.Formations)
                    if (f != null && !string.IsNullOrEmpty(f.Id) && FormationIds.Add(f.Id))
                        FormationIdList.Add(f.Id);
            }
        }
    }
}

#endif
