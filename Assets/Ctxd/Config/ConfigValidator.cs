using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Mọi thứ bộ soát lỗi cần, TIÊM TỪ NGOÀI VÀO — nó không tự đọc đĩa và không đụng Unity.
    /// <para>Dữ liệu vào là JSON THÔ chứ không phải DTO đã dựng, và đó là quyết định then chốt.
    /// Hai lý do: (1) DTO nằm ở Server/ — ngoài Assets/ — nên bộ soát lỗi đọc DTO thì Unity không
    /// biên dịch nổi, tức là tab Editor không bao giờ chạy được nó; (2) quan trọng hơn, khoá JSON
    /// gõ sai BỐC HƠI ngay lúc nạp (Wire.cs không đặt MissingMemberHandling), nên nhìn qua DTO thì
    /// không còn gì để mà soát. Đọc thô là cách duy nhất thấy được loại lỗi đó.</para>
    /// </summary>
    public sealed class ValidationInput
    {
        /// <summary>Nội dung roster.json — <c>{ "Generals": [ … ] }</c>.</summary>
        public JObject Roster;
        /// <summary>Nội dung formations.json — <c>{ "Formations": [ … ] }</c>.</summary>
        public JObject Formations;
        /// <summary>Nội dung stages.json — <c>{ "Stages": [ … ] }</c>.</summary>
        public JObject Stages;
        /// <summary>Trận đánh thật, tra theo Id màn: "stage_khanhvang" → nội dung stage_khanhvang.json.</summary>
        public Dictionary<string, JObject> Scenarios = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Mã ngoại hình CÓ THẬT trong kho art.
        /// <para><b>null nghĩa là "BỎ QUA kiểm này"</b>, KHÔNG phải "kho rỗng" — nơi gọi chạy ngoài
        /// Unity thì không có cách nào biết kho art, và kêu lỗi lúc đó là kêu oan toàn bộ.</para></summary>
        public HashSet<string> KnownVisualIds;

        /// <summary>Id màn CÓ THẬT file kịch bản kèm theo (tên file bỏ đuôi .json).
        /// null cũng nghĩa là bỏ qua kiểm, cùng lý do với <see cref="KnownVisualIds"/>.</summary>
        public HashSet<string> KnownStageFiles;
    }

    /// <summary>
    /// Bộ soát lỗi dữ liệu config — liều thuốc cho căn bệnh lớn nhất của dự án: mọi thứ khai sai
    /// đều bị NUỐT IM LẶNG. Enum gõ sai thì <c>Enum.TryParse</c> hỏng rồi rơi về mặc định; khoá gõ
    /// sai thì Newtonsoft vứt thẳng. Cả hai đều để trận chạy tiếp như không có chuyện gì.
    /// Ở đây ta nói thẳng ra chỗ sai, kèm "ý bạn là X phải không".
    /// <para>Bộ soát lỗi duyệt theo BẢNG MÔ TẢ (<see cref="ConfigSchema"/>) chứ không theo lớp C#,
    /// nên thêm trường mới vào bảng là nó biết soát ngay, không phải sửa ở đây.</para>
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

            SoatFileDoiHinh(input, known, issues);
            SoatFileTuong(input, known, issues);
            SoatFileManChoi(input, known, issues);
            SoatCacKichBan(input, known, issues);
            return issues;
        }

        // ── Bốn file gốc ─────────────────────────────────────────────────────────

        static void SoatFileDoiHinh(ValidationInput input, Known known, List<ConfigIssue> issues)
        {
            var arr = MangGoc(input.Formations, "Formations", FileFormations, issues);
            if (arr == null) return;
            var spec = ConfigSchema.Get("formation");
            var daGap = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < arr.Count; i++)
            {
                var f = arr[i] as JObject;
                if (f == null) { KhongPhaiDoiTuong(FileFormations, $"Formations[{i}]", arr[i], issues); continue; }

                string id = ChuoiCua(f, "Id");
                // Kèm Id ngay trong đường dẫn: người đọc nhận ra đội hình mình vừa sửa nhanh hơn
                // nhiều so với việc đếm xem "Formations[7]" là cái nào.
                string path = string.IsNullOrEmpty(id) ? $"Formations[{i}]" : $"Formations[{i}]({id})";

                if (!string.IsNullOrEmpty(id) && !daGap.Add(id))
                    Them(issues, IssueLevel.Error, FileFormations, Noi(path, "Id"),
                         $"Id '{id}' bị trùng với một đội hình khai trước — thư viện chỉ giữ được một bản, " +
                         "bản kia mất hút mà không ai hay.");

                SoatDoiTuong(f, spec, FileFormations, path, known, issues);
            }
        }

        static void SoatFileTuong(ValidationInput input, Known known, List<ConfigIssue> issues)
        {
            var arr = MangGoc(input.Roster, "Generals", FileRoster, issues);
            if (arr == null) return;
            var spec = ConfigSchema.Get("general");
            var daGap = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < arr.Count; i++)
            {
                var g = arr[i] as JObject;
                if (g == null) { KhongPhaiDoiTuong(FileRoster, $"Generals[{i}]", arr[i], issues); continue; }
                SoatDoiTuong(g, spec, FileRoster, $"Generals[{i}]", known, issues);

                // Id TRÙNG. Chỉ soát ở roster, vì đây là nơi Id được dùng làm KHOÁ TRA: màn chơi và
                // ô chọn tướng gọi tướng bằng đúng chuỗi đó, và ScenarioLoader.OverrideOffense lấy
                // bản ĐẦU TIÊN rồi bỏ qua phần còn lại trong im lặng. Đội hình ra trận thì được phép
                // lặp cùng một tướng, nên KHÔNG soát ở kịch bản.
                string id = ChuoiCua(g, "Id");
                if (!string.IsNullOrEmpty(id) && !daGap.Add(id))
                    Them(issues, IssueLevel.Error, FileRoster, $"Generals[{i}].Id",
                         $"Id '{id}' bị trùng với một tướng khai trước — chỗ nào gọi tướng bằng Id cũng " +
                         "chỉ nhận được bản đầu tiên, bản này coi như không tồn tại.");
            }
        }

        static void SoatFileManChoi(ValidationInput input, Known known, List<ConfigIssue> issues)
        {
            var arr = MangGoc(input.Stages, "Stages", FileStages, issues);
            if (arr == null) return;
            var spec = ConfigSchema.Get("stage");

            for (int i = 0; i < arr.Count; i++)
            {
                var st = arr[i] as JObject;
                if (st == null) { KhongPhaiDoiTuong(FileStages, $"Stages[{i}]", arr[i], issues); continue; }

                string id = ChuoiCua(st, "Id");
                string path = string.IsNullOrEmpty(id) ? $"Stages[{i}]" : $"Stages[{i}]({id})";

                // Báo thiếu Id TRƯỚC khi soát cả thẻ: luật "trường bắt buộc" chung (chạy ở cuối
                // SoatDoiTuong) nhường lời cho chỗ nào đã báo rồi, mà câu ở đây nói kỹ hơn hẳn.
                if (string.IsNullOrEmpty(id))
                    Them(issues, IssueLevel.Error, FileStages, Noi(path, "Id"),
                         "màn chơi không có Id — Id vừa là khoá vừa LÀ TÊN FILE kịch bản, thiếu nó thì " +
                         "không bấm vào màn được.");

                SoatDoiTuong(st, spec, FileStages, path, known, issues);
                if (string.IsNullOrEmpty(id)) continue;

                if (known.StageFiles != null && !known.StageFiles.Contains(id))
                    Them(issues, IssueLevel.Error, FileStages, Noi(path, "Id"),
                         $"màn chơi '{id}' không có file kịch bản '{id}.json' — bấm vào màn sẽ không tìm " +
                         "thấy trận và game rơi về một trận mặc định dựng sẵn.",
                         GoiY(id, known.StageFileList));

                SoatCheoTheMan(st, id, path, input, issues);
            }
        }

        static void SoatCacKichBan(ValidationInput input, Known known, List<ConfigIssue> issues)
        {
            if (input.Scenarios == null) return;
            var spec = ConfigSchema.Get("scenario");
            // Duyệt theo khoá đã SẮP XẾP: Dictionary không hứa thứ tự, mà danh sách lỗi nhảy lung
            // tung giữa hai lần chạy thì không so được với lần trước.
            foreach (var id in SapXep(input.Scenarios.Keys))
            {
                var sc = input.Scenarios[id];
                if (sc == null) continue;
                SoatDoiTuong(sc, spec, string.IsNullOrEmpty(id) ? "scenario.json" : id + ".json", "", known, issues);
            }
        }

        /// <summary>
        /// Thẻ màn (stages.json) là LỜI QUẢNG CÁO gõ tay, trận thật nằm ở &lt;Id&gt;.json. Hai file
        /// không tự đồng bộ và trước nay KHÔNG có gì báo khi chúng lệch — sửa địa hình trong kịch bản
        /// rồi quên sửa thẻ thì thẻ cứ thế nói dối người chơi, mãi mãi.
        /// <para>Cảnh báo chứ không phải lỗi: trận vẫn đánh được, chỉ là thẻ sai.</para>
        /// </summary>
        static void SoatCheoTheMan(JObject st, string id, string path, ValidationInput input, List<ConfigIssue> issues)
        {
            if (input.Scenarios == null) return;
            JObject sc;
            if (!input.Scenarios.TryGetValue(id, out sc) || sc == null) return;

            string theDiaHinh = ChuoiCua(st, "Terrain"), thatDiaHinh = ChuoiCua(sc, "Terrain");
            if (!string.IsNullOrEmpty(theDiaHinh) && !string.IsNullOrEmpty(thatDiaHinh)
                && !string.Equals(theDiaHinh, thatDiaHinh, StringComparison.OrdinalIgnoreCase))
                Them(issues, IssueLevel.Warning, FileStages, Noi(path, "Terrain"),
                     $"thẻ màn ghi địa hình '{theDiaHinh}' nhưng trận thật trong '{id}.json' đánh ở " +
                     $"'{thatDiaHinh}' — thẻ hứa một đằng, đánh ra một nẻo.");

            string thePhe = ChuoiCua(st, "DefenseNation"), thatPhe = ChuoiCua(sc, "DefenseNation");
            if (!string.IsNullOrEmpty(thePhe) && !string.IsNullOrEmpty(thatPhe)
                && !string.Equals(thePhe, thatPhe, StringComparison.Ordinal))
                Them(issues, IssueLevel.Warning, FileStages, Noi(path, "DefenseNation"),
                     $"thẻ màn ghi phe địch là '{thePhe}' nhưng trong trận tên phe hiện ra là '{thatPhe}'.");

            // Bỏ trống khoá = "dùng mặc định, không kêu", đúng nguyên tắc ghi ở đầu file — y như
            // Terrain và DefenseNation ngay trên. Chỉ so khi thẻ màn THẬT SỰ có khoe một con số.
            if (Lay(st, "EnemyCount") == null) return;

            var def = MangCua(sc, "Defense");
            int thatSu = def == null ? 0 : def.Count;
            int khoe = SoNguyenCua(st, "EnemyCount", 0);
            if (khoe != thatSu)
                Them(issues, IssueLevel.Warning, FileStages, Noi(path, "EnemyCount"),
                     $"thẻ màn khoe {khoe} tướng địch nhưng trận thật có {thatSu} — con số này gõ tay, " +
                     "KHÔNG tự đếm từ file kịch bản.");
        }

        // ── Duyệt một đối tượng theo bảng mô tả ──────────────────────────────────

        /// <summary>
        /// Soát MỘT đối tượng JSON theo bảng mô tả của nó, rồi đi tiếp xuống các đối tượng lồng bên
        /// trong. Đây là chỗ bắt được loại lỗi VÔ HÌNH: khoá gõ sai. Newtonsoft vứt khoá lạ đi không
        /// một lời nào (Wire.cs không đặt MissingMemberHandling), nên `"Trooop": "KyBinh"` làm tướng
        /// im lặng giữ nguyên binh chủng mặc định — người config đinh ninh mình vừa đổi xong.
        /// </summary>
        static void SoatDoiTuong(JObject obj, TypeSpec spec, string file, string path, Known known,
                                 List<ConfigIssue> issues)
        {
            if (obj == null || spec == null) return;

            foreach (var p in obj.Properties())
            {
                var f = spec.Field(p.Name);
                if (f == null)
                {
                    // Tên ĐÃ BỎ thì nói đích danh tên mới, THAY CHO câu chung chung — chứ không thêm
                    // vào. Hai câu cho một chỗ sai làm người đọc tưởng có hai chỗ sai (xem luật
                    // "thiếu Id chỉ kêu MỘT câu"). Và câu chung chung không đoán ra "Skill2" →
                    // "MainTactic": khoảng cách chuỗi quá xa, GoiY sẽ im.
                    string cauDaBo = CauChoTenDaBo(p.Name);
                    Them(issues, IssueLevel.Error, file, Noi(path, p.Name),
                         cauDaBo
                         ?? $"'{p.Name}' không phải trường của {spec.Name} — Newtonsoft vứt khoá lạ đi trong " +
                            "im lặng, nên thứ bạn vừa khai KHÔNG hề tới được trận đánh.",
                         cauDaBo != null ? "" : GoiY(p.Name, TenTruong(spec)));
                    continue;
                }
                // Đường dẫn giữ nguyên cách gõ TRONG FILE (p.Name) chứ không phải tên chuẩn trong
                // bảng — để tool nhảy tới đúng dòng người dùng đang nhìn.
                SoatTruong(f, p.Value, file, Noi(path, p.Name), known, issues);
            }

            // Luật riêng theo LOẠI. Đặt ở đây (chứ không ở vòng lặp file) để phó tướng và tướng
            // trong kịch bản cũng được soát y như tướng ở roster.
            if (Trung(spec.Id, "general")) LuatRiengTuong(obj, file, path, known, issues);
            else if (Trung(spec.Id, "formation")) LuatRiengDoiHinh(obj, file, path, issues);

            // SAU CÙNG, xem ghi chú trong hàm: luật chung nhường lời cho luật riêng.
            SoatTruongBatBuoc(obj, spec, file, path, issues);
        }

        /// <summary>
        /// Trường khai <see cref="FieldSpec.Required"/> mà VẮNG MẶT (hoặc để chuỗi rỗng) thì báo lỗi.
        /// <para>Trước đây cờ này chỉ có TÀI LIỆU đọc — <see cref="ConfigDocGen"/> in thêm chữ
        /// "(bắt buộc)" — còn bộ soát lỗi không hề biết tới nó, nên bốn trường <c>general.Id</c>,
        /// <c>tactic.Id</c>, <c>scenario.Offense</c>, <c>scenario.Defense</c> in ra là bắt buộc mà bỏ
        /// trống thì bộ soát lỗi vẫn bảo "sạch". Tài liệu bàn giao nói một đằng, công cụ làm một nẻo —
        /// đúng loại lệch mà cả nhánh này sinh ra để chữa.</para>
        /// <para>Chạy SAU luật riêng và bỏ qua chỗ đã có người báo: luật riêng nói kỹ hơn (đội hình
        /// thiếu Id còn giải thích thư viện bỏ nó lúc nạp), nên nhường lời cho nó thay vì nói trùng.</para>
        /// <para>Danh sách RỖNG thì KHÔNG tính là thiếu: <c>"Cells": []</c> là chuyện khác hẳn
        /// <c>Cells</c> vắng mặt, và đã có luật riêng của đội hình lo — trộn hai ca vào một câu là
        /// bắt người đọc đoán.</para>
        /// </summary>
        static void SoatTruongBatBuoc(JObject obj, TypeSpec spec, string file, string path,
                                      List<ConfigIssue> issues)
        {
            foreach (var f in spec.Fields)
            {
                if (!f.Required) continue;
                var v = Lay(obj, f.Name);   // Lay: vắng mặt VÀ khai null đều trả về null
                if (v != null && !(v is JValue && string.IsNullOrWhiteSpace(v.ToString()))) continue;

                string p = Noi(path, f.Name);
                if (DaBaoODay(issues, file, p)) continue;
                Them(issues, IssueLevel.Error, file, p,
                     $"thiếu '{f.Name}' — {spec.Name} BẮT BUỘC phải có trường này (tài liệu tra cứu " +
                     "cũng đánh dấu nó là bắt buộc), bỏ trống là dữ liệu hỏng.");
            }
        }

        /// <summary>Đã có phát hiện nào ở ĐÚNG chỗ này chưa. Chỉ dùng để luật chung khỏi nói trùng lời
        /// với luật riêng — một chỗ sai mà kêu hai câu thì người đọc tưởng có hai chỗ sai.</summary>
        static bool DaBaoODay(List<ConfigIssue> issues, string file, string path)
        {
            foreach (var i in issues)
                if (Trung(i.File, file) && string.Equals(i.Path, path, StringComparison.Ordinal)) return true;
            return false;
        }

        static void SoatTruong(FieldSpec f, JToken val, string file, string path, Known known,
                               List<ConfigIssue> issues)
        {
            if (val == null || val.Type == JTokenType.Null) return;   // bỏ trống = dùng mặc định

            switch (f.Kind)
            {
                case FieldKind.Enum:
                {
                    var s = ChuoiDon(val);
                    if (s == null) { SaiHinhDang(file, path, "một giá trị đơn", val, issues); return; }
                    SoatGiaTriEnum(f.Allowed, s, file, path, issues);
                    return;
                }
                case FieldKind.Ref:
                {
                    var s = ChuoiDon(val);
                    if (s == null) { SaiHinhDang(file, path, "một giá trị đơn", val, issues); return; }
                    SoatThamChieu(f, s, file, path, known, issues);
                    return;
                }
                case FieldKind.ArtId:
                {
                    var s = ChuoiDon(val);
                    if (s == null) { SaiHinhDang(file, path, "một giá trị đơn", val, issues); return; }
                    SoatNgoaiHinh(known, s, file, path, issues);
                    return;
                }
                case FieldKind.List: SoatDanhSach(f, val, file, path, issues); return;
                case FieldKind.Map: SoatBangCap(f, val, file, path, issues); return;
                case FieldKind.Nested: SoatLong(f, val, file, path, known, issues); return;
                case FieldKind.Int: SoatSo(val, true, file, path, issues); return;
                case FieldKind.Number: SoatSo(val, false, file, path, issues); return;
                case FieldKind.Bool: SoatDungSai(val, file, path, issues); return;
                case FieldKind.Text: SoatChu(val, file, path, issues); return;
            }
        }

        // ── Kiểm hình dạng của bốn kiểu vô hướng ─────────────────────────────────
        //
        //  Newtonsoft ÉP KIỂU khá rộng tay: chuỗi "9000" vẫn vào lọt ô số, số 200 vẫn vào lọt ô chữ.
        //  Kêu ở những chỗ đó là KÊU OAN. Chỉ kêu đúng thứ nó KHÔNG nuốt nổi — chuỗi không phải số,
        //  mảng, đối tượng — vì lúc đó cả file NÉM LỖI lúc nạp và không màn nào chơi được nữa.
        //  Loại hỏng này ồn ào chứ không im lặng, nhưng bộ soát lỗi mà bảo "sạch" cho một file không
        //  nạp nổi thì vẫn là nói dối.

        static void SoatSo(JToken val, bool nguyen, string file, string path, List<ConfigIssue> issues)
        {
            switch (val.Type)
            {
                case JTokenType.Integer:
                    return;
                case JTokenType.Float:
                    if (!nguyen) return;
                    Them(issues, IssueLevel.Error, file, path,
                         $"phải là số NGUYÊN, nhưng đang khai là {val} — nạp lên sẽ ném lỗi.");
                    return;
                case JTokenType.String:
                {
                    var s = val.ToString();
                    long n; double d;
                    if (nguyen ? long.TryParse(s, out n)
                               : double.TryParse(s, System.Globalization.NumberStyles.Float,
                                                 System.Globalization.CultureInfo.InvariantCulture, out d))
                        return;   // Newtonsoft ép được chuỗi số → không phải lỗi
                    break;
                }
            }
            SaiHinhDang(file, path, nguyen ? "một số nguyên" : "một con số", val, issues);
        }

        static void SoatDungSai(JToken val, string file, string path, List<ConfigIssue> issues)
        {
            if (val.Type == JTokenType.Boolean) return;
            bool b;
            if (val.Type == JTokenType.String && bool.TryParse(val.ToString(), out b)) return;
            // Newtonsoft nhận 0/1 thay cho false/true; số khác thì ném.
            if (val.Type == JTokenType.Integer && (val.ToString() == "0" || val.ToString() == "1")) return;
            SaiHinhDang(file, path, "true hoặc false", val, issues);
        }

        static void SoatChu(JToken val, string file, string path, List<ConfigIssue> issues)
        {
            // Số / true-false vẫn vào lọt ô chữ (Newtonsoft tự đổi thành chuỗi) nên không kêu.
            // Chỉ mảng và đối tượng mới làm nạp hỏng.
            if (val is JValue) return;
            SaiHinhDang(file, path, "một chuỗi", val, issues);
        }

        /// <summary>Danh sách mà từng PHẦN TỬ là tên enum. Có một trường LỒNG hai tầng
        /// (<c>general.Formation</c> = hàng × nhóm) nên phải mở thêm một lớp mảng nữa.</summary>
        static void SoatDanhSach(FieldSpec f, JToken val, string file, string path, List<ConfigIssue> issues)
        {
            var arr = val as JArray;
            if (arr == null) { SaiHinhDang(file, path, "một danh sách [...]", val, issues); return; }
            if (f.Allowed == null || f.Allowed.Length == 0) return;

            for (int i = 0; i < arr.Count; i++)
            {
                var hang = arr[i] as JArray;
                if (hang != null)
                    for (int j = 0; j < hang.Count; j++)
                        SoatGiaTriEnum(f.Allowed, ChuoiDon(hang[j]), file, $"{path}[{i}][{j}]", issues);
                else
                    SoatGiaTriEnum(f.Allowed, ChuoiDon(arr[i]), file, $"{path}[{i}]", issues);
            }
        }

        /// <summary>Bảng cặp KHOÁ→SỐ mà KHOÁ là tên enum (TerrainBonus, CounterVsTroop). Khoá gõ sai
        /// bị server bỏ qua, tướng mất trắng phần thiên phú mà người config tưởng đã cho nó.</summary>
        static void SoatBangCap(FieldSpec f, JToken val, string file, string path, List<ConfigIssue> issues)
        {
            var obj = val as JObject;
            if (obj == null) { SaiHinhDang(file, path, "một bảng { \"Khoá\": số }", val, issues); return; }
            if (f.Allowed == null || f.Allowed.Length == 0) return;
            foreach (var p in obj.Properties())
                SoatGiaTriEnum(f.Allowed, p.Name, file, $"{path}[{p.Name}]", issues);
        }

        static void SoatLong(FieldSpec f, JToken val, string file, string path, Known known,
                             List<ConfigIssue> issues)
        {
            var con = ConfigSchema.Get(f.RefTarget);
            if (con == null) return;

            if (!f.IsList)
            {
                var o = val as JObject;
                if (o == null) { SaiHinhDang(file, path, "một đối tượng {...}", val, issues); return; }
                SoatDoiTuong(o, con, file, path, known, issues);
                return;
            }

            var arr = val as JArray;
            if (arr == null) { SaiHinhDang(file, path, "một danh sách [...]", val, issues); return; }
            for (int i = 0; i < arr.Count; i++)
            {
                var o = arr[i] as JObject;
                if (o == null) { KhongPhaiDoiTuong(file, $"{path}[{i}]", arr[i], issues); continue; }
                SoatDoiTuong(o, con, file, $"{path}[{i}]", known, issues);
            }
        }

        static void SoatThamChieu(FieldSpec f, string giaTri, string file, string path, Known known,
                                  List<ConfigIssue> issues)
        {
            if (string.IsNullOrEmpty(giaTri)) return;
            // Chỉ tra được thứ ta có sổ: đội hình. NextTacticId trỏ tới chiến pháp khai NGAY TRONG
            // trận đấu, không có sổ tra nào cả — kêu ở đây chỉ tổ kêu oan.
            if (!Trung(f.RefTarget, "formation")) return;
            // null = không được đưa thư viện, nên không có tư cách phán ai hỏng.
            if (known.FormationIds == null) return;
            if (known.FormationIds.Contains(giaTri)) return;
            Them(issues, IssueLevel.Error, file, path,
                 $"đội hình '{giaTri}' không có trong thư viện — server cho tướng rơi về đường cũ, " +
                 "và tướng KHÔNG ăn được hệ số thưởng của đội hình.",
                 GoiY(giaTri, known.FormationIdList));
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
                 GoiY(giaTri, known.VisualIdList));
        }

        // ── Luật riêng của từng loại đối tượng ───────────────────────────────────

        /// <summary>
        /// Tầng NGOẠI HÌNH khai trên tướng, khi tướng dùng đội hình thư viện. Chia đúng hai mức mà
        /// trận thật đo được (xem <c>EndToEndFxTests</c>):
        ///
        /// <list type="number">
        ///   <item><b>Luôn mất:</b> bộ ba <c>LastRowMiddle*</c>. Khối mã áp chúng chỉ nằm trên đường
        ///         cũ (<c>FormationBuilder.Uniform</c>); <c>FromCells</c> không đi qua đó bao giờ.</item>
        ///   <item><b>Mất tuỳ ô:</b> <c>VisualId</c> · <c>UnitScale</c> · <c>SpriteCols</c> ·
        ///         <c>SpriteRows</c>. Ô đè lên tướng, nên chỉ khi MỌI ô đều tự khai thì giá trị trên
        ///         tướng mới thành vô hình. Còn một ô để trống là nó vẫn hiện ở đó → im lặng.</item>
        /// </list>
        ///
        /// <para>Ranh giới ấy là toàn bộ giá trị của luật này. Kêu thiếu thì người dùng ngồi soi vì
        /// sao ngoại hình không đổi; kêu thừa thì họ tắt bộ soát lỗi đi và mất luôn cả tiếng kêu đúng.</para>
        /// </summary>
        static void LuatFxBiDoiHinhNuot(JObject g, string file, string path, Known known, List<ConfigIssue> issues)
        {
            // ── Mức 1: luôn mất, không cần biết đội hình nào ────────────────────────
            foreach (string ten in new[] { "LastRowMiddleSingle", "LastRowMiddleVisualId", "LastRowMiddleScale" })
            {
                if (!CoKhaiThat(g, ten)) continue;
                Them(issues, IssueLevel.Warning, file, Noi(path, ten),
                     $"khai cả FormationId lẫn {ten} — đội hình thư viện KHÔNG có khái niệm \"nhóm giữa hàng " +
                     "cuối\", nên trường này bị bỏ hoàn toàn và trên sân không có gì đổi. Muốn một ô to hơn " +
                     "thì mở tab Xếp Đội Hình, chọn đúng ô ấy rồi khai Scale / SpriteCols / SpriteRows ngay trên nó.");
            }

            // ── Mức 2: mất hay không là tuỳ ô ───────────────────────────────────────
            // Không biết thư viện (bỏ qua kiểm) hay Id trỏ vào chỗ không có → im lặng: chỗ khác đã kêu rồi.
            if (known?.MoiODeuKhai == null) return;
            string idDoiHinh = ChuoiCua(g, "FormationId");
            if (!known.MoiODeuKhai.TryGetValue(idDoiHinh, out var deuKhai) || deuKhai.Count == 0) return;

            foreach (var cap in Known.TruongTuongUngCuaO)
            {
                if (!deuKhai.Contains(cap.Value)) continue;   // còn ô để trống → giá trị của tướng vẫn dùng được
                if (!CoKhaiThat(g, cap.Key)) continue;
                Them(issues, IssueLevel.Warning, file, Noi(path, cap.Key),
                     $"khai {cap.Key} nhưng MỌI ô của đội hình '{idDoiHinh}' đều tự khai {cap.Value} — ô đè lên " +
                     "tướng, nên giá trị này không hiện ra ở đâu cả. Sửa thẳng trên các ô trong tab Xếp Đội Hình, " +
                     $"hoặc xoá {cap.Value} khỏi ô nào muốn theo tướng.");
            }
        }

        /// <summary>Có khai THẬT hay không: <c>0</c>, chuỗi rỗng và <c>false</c> đều là "để mặc định",
        /// kêu chúng là kêu oan vì chúng vốn đã chẳng làm gì.</summary>
        static bool CoKhaiThat(JObject g, string ten)
        {
            var v = Lay(g, ten);
            if (v == null || v.Type == JTokenType.Null) return false;
            switch (v.Type)
            {
                case JTokenType.String: return !string.IsNullOrEmpty(v.ToString());
                case JTokenType.Boolean: return v.Value<bool>();
                case JTokenType.Integer:
                case JTokenType.Float: return v.Value<double>() > 0;
                default: return true;
            }
        }

        static void LuatRiengTuong(JObject g, string file, string path, Known known, List<ConfigIssue> issues)
        {
            bool coDoiHinh = !string.IsNullOrEmpty(ChuoiCua(g, "FormationId"));
            var formation = MangCua(g, "Formation");

            // [ĐƯỜNG ĐÃ BỎ 2026-08-20] RowShape/RowShapes chết hẳn — server bỏ qua chúng bất kể có
            // FormationId hay không, nên soi Ở ĐÂY, TRƯỚC nhánh coDoiHinh, cho mọi tướng đều bị bắt.
            if (!string.IsNullOrEmpty(ChuoiCua(g, "RowShape")))
                Them(issues, IssueLevel.Warning, file, Noi(path, "RowShape"),
                     "RowShape là đường ĐÃ BỎ — server bỏ qua, quân dàn hàng ngang. Muốn hàng cong/cánh thì " +
                     "trỏ FormationId vào thư viện formations.json (vd \"canhcung\", \"canhcung3\").");
            var rowShapes = MangCua(g, "RowShapes");
            if (rowShapes != null && rowShapes.Count > 0)
                Them(issues, IssueLevel.Warning, file, Noi(path, "RowShapes"),
                     "RowShapes là đường ĐÃ BỎ — server bỏ qua, quân dàn hàng ngang. Đội hình tách cánh giờ " +
                     "khai bằng ô Neo trong thư viện formations.json (vd \"tachcanh\").");

            // Khai thừa — không hỏng trận, nhưng người config tưởng mình vừa chỉnh một thứ mà thật
            // ra nó bị vứt đi. Cảnh báo, không phải lỗi.
            if (coDoiHinh)
            {
                if (Lay(g, "Deputy") != null)
                    Them(issues, IssueLevel.Warning, file, Noi(path, "Deputy"),
                         "khai cả FormationId lẫn Deputy — server giữ đội hình thư viện và BỎ QUA phó tướng.");
                if (formation != null && formation.Count > 0)
                    Them(issues, IssueLevel.Warning, file, Noi(path, "Formation"),
                         "khai cả FormationId lẫn Formation — đội hình thư viện thắng, Formation bị bỏ qua.");

                LuatFxBiDoiHinhNuot(g, file, path, known, issues);
                return;   // có FormationId thì Rows cũng bị bỏ qua nốt — xét tiếp là kêu thừa
            }

            // Lệch cấu trúc của ĐƯỜNG CŨ. Mặc định 4 hàng lấy theo GeneralDto.Rows.
            if (formation != null && formation.Count > 0)
            {
                int rows = SoNguyenCua(g, "Rows", 4);
                if (rows != formation.Count)
                    Them(issues, IssueLevel.Warning, file, Noi(path, "Rows"),
                         $"Formation khai {formation.Count} hàng nhưng Rows = {rows} — trận đánh theo Formation, " +
                         "còn thẻ tướng ở màn \"Chọn tướng\" khoe theo Rows, nên thẻ nói dối người chơi.");
            }
        }

        static void LuatRiengDoiHinh(JObject f, string file, string path, List<ConfigIssue> issues)
        {
            if (string.IsNullOrEmpty(ChuoiCua(f, "Id")))
                Them(issues, IssueLevel.Error, file, Noi(path, "Id"),
                     "đội hình không có Id — không tướng nào gọi tới được, và thư viện bỏ nó lúc nạp.");

            var cells = MangCua(f, "Cells");
            if (cells == null || cells.Count == 0)
                Them(issues, IssueLevel.Error, file, Noi(path, "Cells"),
                     "đội hình không có ô nào — server cảnh báo rồi cho tướng rơi về khối vuông mặc định, " +
                     "và tướng KHÔNG ăn được hệ số thưởng của đội hình.");
        }

        // ── Mấy hàm dùng chung ───────────────────────────────────────────────────

        /// <summary>Lấy mảng ở khoá gốc của file, và kêu nếu khoá gốc sai. Gõ nhầm "Generalss" thì
        /// Newtonsoft trả về danh sách RỖNG — cả roster bốc hơi, game chạy với 0 tướng chọn được,
        /// và không một dòng cảnh báo nào. Trả null nghĩa là không có gì để soát tiếp.</summary>
        static JArray MangGoc(JObject goc, string khoa, string file, List<ConfigIssue> issues)
        {
            if (goc == null) return null;   // nơi gọi không cung cấp file này → bỏ qua

            JToken dung = null;
            foreach (var p in goc.Properties())
            {
                if (Trung(p.Name, khoa)) { dung = p.Value; continue; }
                Them(issues, IssueLevel.Error, file, p.Name,
                     $"'{p.Name}' không có nghĩa gì ở gốc {file} — Newtonsoft vứt nó đi trong im lặng.",
                     GoiY(p.Name, new[] { khoa }));
            }

            if (dung == null || dung.Type == JTokenType.Null)
            {
                Them(issues, IssueLevel.Error, file, khoa,
                     $"{file} thiếu khoá gốc '{khoa}' — nạp lên thì danh sách RỖNG, và không một dòng " +
                     "cảnh báo nào cho biết vì sao.");
                return null;
            }

            var mang = dung as JArray;
            if (mang == null) SaiHinhDang(file, khoa, "một danh sách [...]", dung, issues);
            return mang;
        }

        static void SaiHinhDang(string file, string path, string canLa, JToken val, List<ConfigIssue> issues)
            => Them(issues, IssueLevel.Error, file, path,
                    $"phải là {canLa}, nhưng đang khai là {LoaiJson(val)} — nạp lên sẽ hỏng hoặc bị bỏ qua.");

        static void KhongPhaiDoiTuong(string file, string path, JToken val, List<ConfigIssue> issues)
            => SaiHinhDang(file, path, "một đối tượng {...}", val, issues);

        static string LoaiJson(JToken v)
        {
            if (v == null) return "trống";
            switch (v.Type)
            {
                case JTokenType.Array: return "một danh sách";
                case JTokenType.Object: return "một đối tượng";
                case JTokenType.String: return "một chuỗi";
                case JTokenType.Integer:
                case JTokenType.Float: return "một con số";
                case JTokenType.Boolean: return "đúng/sai";
                default: return v.Type.ToString();
            }
        }

        static void Them(List<ConfigIssue> issues, IssueLevel level, string file, string path, string message,
                         string suggestion = "")
            => issues.Add(new ConfigIssue
            {
                Level = level, File = file, Path = path, Message = message, Suggestion = suggestion ?? "",
            });

        /// <summary>Câu riêng cho những tên trường ĐÃ BỎ; null nếu tên này không nằm trong số đó.
        /// <para>Ở đây chứ không ở luật riêng của tướng, vì hai lý do. Một: tên cũ lạc vào đâu cũng
        /// được — phó tướng, tướng trong kịch bản, quân dự bị — nên bắt tại chỗ phát hiện khoá lạ là
        /// bắt được hết. Hai: nó THAY câu chung chung chứ không thêm câu thứ hai, vì kêu hai câu cho
        /// một chỗ sai làm người đọc tưởng có hai chỗ sai.</para>
        /// <para>Câu chung chung không tự đoán ra được: khoảng cách chuỗi từ "Skill2" tới "MainTactic"
        /// quá xa nên <see cref="GoiY"/> sẽ im, và người sửa không có manh mối nào.</para></summary>
        static string CauChoTenDaBo(string ten)
        {
            if (string.Equals(ten, "Skill1", StringComparison.OrdinalIgnoreCase))
                return "'Skill1' là ô chiến pháp phụ, đã BỎ HẲN ngày 2026-08-21 — nó chưa bao giờ được "
                     + "tung ra trong trận, nên tướng chỉ khai mỗi ô này là cả trận chỉ đánh thường. "
                     + "Chuyển nội dung sang 'MainTactic'; nếu tướng đã có 'MainTactic' rồi thì xoá "
                     + "'Skill1' đi, vì nó vốn không làm gì cả.";
            if (string.Equals(ten, "Skill2", StringComparison.OrdinalIgnoreCase))
                return "'Skill2' là tên CŨ, đã đổi thành 'MainTactic' ngày 2026-08-21. Để nguyên thì "
                     + "server vứt khoá này đi trong im lặng — tướng sẽ không tung chiến pháp nào cả trận.";
            if (string.Equals(ten, "Skill2Variants", StringComparison.OrdinalIgnoreCase))
                return "'Skill2Variants' là tên CŨ, đã đổi thành 'TacticVariants' ngày 2026-08-21. Để "
                     + "nguyên thì server vứt khoá này đi trong im lặng — tướng mất hết biến thể theo "
                     + "địa hình.";
            return null;
        }

        static string GoiY(string sai, IEnumerable<string> ungVien)
        {
            var gan = Suggest.Closest(sai, ungVien);
            return string.IsNullOrEmpty(gan) ? "" : $"ý bạn là {gan}?";
        }

        static List<string> TenTruong(TypeSpec spec)
        {
            var l = new List<string>();
            foreach (var f in spec.Fields) l.Add(f.Name);
            return l;
        }

        /// <summary>Nối đường dẫn, bỏ dấu chấm thừa ở gốc file (kịch bản khai trường ngay ở gốc).</summary>
        static string Noi(string path, string truong)
            => string.IsNullOrEmpty(path) ? truong : path + "." + truong;

        static bool Trung(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        static List<string> SapXep(IEnumerable<string> nguon)
        {
            var l = new List<string>(nguon);
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        // ── Đọc JSON không phân biệt hoa thường, khớp cách Newtonsoft khớp tên trường ──

        static JToken Lay(JObject o, string ten)
        {
            if (o == null) return null;
            foreach (var p in o.Properties())
                if (Trung(p.Name, ten))
                    return p.Value == null || p.Value.Type == JTokenType.Null ? null : p.Value;
            return null;
        }

        /// <summary>Giá trị đơn dưới dạng chuỗi; null nếu chỗ này lại là mảng/đối tượng (khai sai hình dạng).</summary>
        static string ChuoiDon(JToken v) => v is JValue ? v.ToString() : null;

        static string ChuoiCua(JObject o, string ten) => ChuoiDon(Lay(o, ten));

        static JArray MangCua(JObject o, string ten) => Lay(o, ten) as JArray;

        static int SoNguyenCua(JObject o, string ten, int macDinh)
        {
            var t = Lay(o, ten);
            if (!(t is JValue)) return macDinh;
            int v;
            return int.TryParse(t.ToString(), out v) ? v : macDinh;
        }

        /// <summary>Tra cứu dựng sẵn một lần cho cả lượt soát.</summary>
        sealed class Known
        {
            /// <summary>Id đội hình có thật. <b>null = BỎ QUA kiểm tham chiếu</b>, đúng quy ước của
            /// <see cref="VisualIds"/> và <see cref="StageFiles"/>: nơi gọi không đưa formations.json
            /// thì nó KHÔNG BIẾT có những đội hình nào, chứ không phải "chẳng có đội hình nào".
            /// <para>Ba ca dễ lẫn, phân biệt cho rõ: không đưa file (null → im lặng) · đưa file mà gõ
            /// sai khoá gốc · mảng rỗng — hai ca sau cho tập RỖNG và PHẢI kêu, vì lúc đó thư viện
            /// bay hơi thật và mọi FormationId hỏng thật.</para></summary>
            public readonly HashSet<string> FormationIds;
            /// <summary>Cùng nội dung với <see cref="FormationIds"/> nhưng giữ thứ tự khai — dùng làm
            /// ứng viên gợi ý, để "ý bạn là…" luôn ra cùng một đáp án giữa các lần chạy.</summary>
            public readonly List<string> FormationIdList;
            public readonly HashSet<string> VisualIds;
            public readonly HashSet<string> StageFiles;
            /// <summary>Ứng viên gợi ý cho hai tập trên, đã sắp thứ tự. HashSet không cam kết thứ tự
            /// duyệt, mà <see cref="Suggest.Closest"/> lấy ứng viên ĐẦU TIÊN trong số hoà điểm — không
            /// sắp trước thì cùng một lỗi có thể ra hai gợi ý khác nhau ở hai lần chạy.</summary>
            public readonly List<string> VisualIdList, StageFileList;

            /// <summary>Với mỗi đội hình: những trường mà <b>MỌI ô</b> đều tự khai.
            ///
            /// <para>Dùng để biết khi nào giá trị khai trên TƯỚNG chắc chắn không bao giờ hiện ra.
            /// Luật thật nằm ở <c>FormationBuilder.NewCellGroup</c>: áp style của tướng trước, rồi để
            /// ô đè lên — nên ô thắng tướng, xét theo TỪNG TRƯỜNG. Chỉ khi mọi ô đều khai thì giá trị
            /// của tướng mới thành vô hình hoàn toàn; còn một ô để trống là nó vẫn có tác dụng ở đó,
            /// và kêu lúc ấy là kêu oan.</para></summary>
            public readonly Dictionary<string, HashSet<string>> MoiODeuKhai;

            /// <summary>Trường trên TƯỚNG → trường tương ứng trên Ô. Tên hai bên KHÔNG giống nhau
            /// (<c>UnitScale</c> ↔ <c>Scale</c>), nên phải khai tay chứ không suy được.</summary>
            public static readonly Dictionary<string, string> TruongTuongUngCuaO =
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["VisualId"] = "VisualId",
                    ["UnitScale"] = "Scale",
                    ["SpriteCols"] = "SpriteCols",
                    ["SpriteRows"] = "SpriteRows",
                };

            public Known(ValidationInput input)
            {
                VisualIds = input.KnownVisualIds;
                StageFiles = input.KnownStageFiles;
                VisualIdList = VisualIds == null ? null : SapXep(VisualIds);
                StageFileList = StageFiles == null ? null : SapXep(StageFiles);

                if (input.Formations == null) return;   // để null → bỏ qua kiểm tham chiếu

                FormationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                FormationIdList = new List<string>();
                MoiODeuKhai = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                var arr = Lay(input.Formations, "Formations") as JArray;
                if (arr == null) return;
                foreach (var t in arr)
                {
                    var f = t as JObject;
                    string id = ChuoiCua(f, "Id");
                    if (string.IsNullOrEmpty(id) || !FormationIds.Add(id)) continue;
                    FormationIdList.Add(id);
                    MoiODeuKhai[id] = TruongMoiODeuKhai(f);
                }
            }

            /// <summary>Giao của các tập trường có mặt trên từng ô. Đội hình không có ô nào → tập
            /// RỖNG (không phải "mọi trường"): lúc ấy chẳng ô nào đè được gì cả.</summary>
            static HashSet<string> TruongMoiODeuKhai(JObject f)
            {
                var ket = new HashSet<string>(StringComparer.Ordinal);
                var cells = Lay(f, "Cells") as JArray;
                if (cells == null || cells.Count == 0) return ket;

                bool dau = true;
                foreach (var c in cells)
                {
                    var o = c as JObject;
                    var cua_o = new HashSet<string>(StringComparer.Ordinal);
                    if (o != null)
                        foreach (var ten in TruongTuongUngCuaO.Values)
                        {
                            var v = Lay(o, ten);
                            // Khai 0 / rỗng KHÔNG tính là đè: NewCellGroup chỉ đè khi > 0 hoặc chuỗi khác rỗng.
                            if (v == null || v.Type == JTokenType.Null) continue;
                            if (v.Type == JTokenType.String) { if (!string.IsNullOrEmpty(v.ToString())) cua_o.Add(ten); }
                            else if (v.Type == JTokenType.Integer || v.Type == JTokenType.Float)
                            { if (v.Value<double>() > 0) cua_o.Add(ten); }
                        }
                    if (dau) { ket.UnionWith(cua_o); dau = false; }
                    else ket.IntersectWith(cua_o);
                    if (ket.Count == 0) break;
                }
                return ket;
            }
        }
    }
}
