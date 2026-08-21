// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. File này phải qua lọt cả ba
// đường biên dịch (Server/CtxdServer.csproj, bộ test, và Unity), vì cả ba đều glob Assets/Ctxd/Config/**.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Ctxd.Battle.Sim.Net;
using Ctxd.Server;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Chỗ DUY NHẤT của công cụ được phép chạm vào đĩa. Mọi thứ có thể làm hỏng dữ liệu thật của
    /// chủ dự án đều bị chặn ở đây, chứ không rải ra từng tab:
    /// <list type="bullet">
    /// <item>tên file phải nằm GỌN trong thư mục dữ liệu — không leo cha, không xuống con, không ổ đĩa;</item>
    /// <item>JSON phải hợp lệ TRƯỚC khi ghi — một file cụt là cả game không nạp được nữa;</item>
    /// <item>ghi đè thì SAO LƯU ra <c>.bak</c> trước, để lúc nào cũng còn một đường lùi.</item>
    /// </list>
    /// <para>Phần vẽ (<c>OnGUI</c>) gần như không kiểm thử tự động được, nên mọi quyết định "có ghi
    /// hay không" phải nằm ở đây để <c>dotnet test</c> khoá được. Thấy mình sắp viết
    /// <c>File.WriteAllText</c> trong một tab Editor thì đó là dấu hiệu đặt sai chỗ.</para>
    /// </summary>
    public static class ConfigDocStore
    {
        /// <summary>Đuôi bản sao lưu. Trùng với dòng <c>Server/data/*.bak</c> trong .gitignore — bản
        /// lùi là chuyện cục bộ của máy đang sửa, không phải thứ đem commit.</summary>
        public const string BackupSuffix = ".bak";

        /// <summary>Đuôi file TẠM của lần ghi đang dở. Nội dung mới luôn rơi vào đây trước, rồi mới
        /// HOÁN ĐỔI sang tên thật — xem <see cref="Write"/>. Cũng đã nằm trong .gitignore (dòng
        /// <c>*.tmp</c>), và <c>.tmp</c> thì <see cref="TenHopLe"/> từ chối nên không ai ghi đè lên nó được.</summary>
        public const string TempSuffix = ".tmp";

        /// <summary>Tên THIẾT BỊ của Windows. <c>CON.json</c> KHÔNG phải một file: nó là cái console,
        /// nên <c>File.WriteAllText</c> chạy trót lọt, trả về không lỗi, mà trên đĩa KHÔNG có gì —
        /// đúng ca "báo đã lưu mà chưa lưu" tệ nhất. Chặn trên MỌI hệ điều hành để công cụ cư xử
        /// giống nhau ở mọi máy (và để bộ test không phụ thuộc nền).
        /// <para>Quy tắc của Windows xét phần tên TRƯỚC dấu chấm đầu tiên, nên <c>COM1.json</c>,
        /// <c>con.txt.json</c> đều dính; <c>CONFIG.json</c> thì không.</para></summary>
        static readonly string[] TenThietBi =
        {
            "CON", "PRN", "AUX", "NUL", "CLOCK$", "CONIN$", "CONOUT$",
            "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /// <summary>Ba file gốc; mọi <c>*.json</c> còn lại trong thư mục dữ liệu là một kịch bản trận,
        /// và tên file chính là Id màn.</summary>
        static readonly string[] FileGoc = { "roster.json", FormationLoader.FileName, "stages.json" };

        /// <summary>Bản chỉ-đọc của <see cref="FileGoc"/> cho nơi khác dùng (luật đặt Id màn chơi phải
        /// biết ba cái tên này để từ chối Id "roster"). Trả bản SAO — mảng tĩnh trao thẳng ra ngoài là
        /// mời người ta ghi đè phần tử.</summary>
        public static string[] TenBaFileGoc() => (string[])FileGoc.Clone();

        /// <summary>UTF-8 KHÔNG BOM: file cấu hình được người dùng đọc/sửa bằng tay và được git so
        /// từng dòng; ba byte BOM lạ ở đầu làm bẩn diff mà chẳng ai hiểu vì sao.</summary>
        static readonly UTF8Encoding Utf8KhongBOM = new UTF8Encoding(false);

        // ── Đọc ──────────────────────────────────────────────────────────────────

        /// <summary>Nội dung thô của một file trong thư mục dữ liệu; <c>null</c> khi thiếu file, tên
        /// file không hợp lệ, hoặc thư mục chưa dò ra. Không bao giờ ném lỗi — công cụ dò sai đường
        /// dẫn thì cửa sổ phải mở lên được để người dùng còn sửa lại đường dẫn.</summary>
        public static string Read(string dataDir, string file)
        {
            string bo_qua;
            if (!TenHopLe(file, out bo_qua)) return null;
            if (string.IsNullOrWhiteSpace(dataDir)) return null;
            try
            {
                string path = Path.Combine(dataDir, file);
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// "Dấu" nhận dạng một file trên đĩa — THỜI ĐIỂM SỬA (UTC, theo tick) kèm ĐỘ DÀI, vd
        /// <c>"638912345678901234:2737"</c>. <c>""</c> = không có file (hay tên/thư mục không dùng được).
        /// <para>Dùng để trả lời đúng MỘT câu hỏi: "kể từ lúc tôi đọc file này, có ai sửa nó từ bên
        /// ngoài không?" — server ghi đè, <c>git checkout</c>, hay người thứ hai đang mở cùng dự án.
        /// Không có nó thì công cụ khôi phục bản sửa dở rồi bấm Lưu là ĐÈ MẤT thay đổi của người kia
        /// mà không ai hay.</para>
        /// <para>Kèm cả độ dài chứ không chỉ thời điểm: hai lần ghi rơi vào cùng một mốc thời gian là
        /// chuyện có thật trên hệ tệp thô hạt. Vẫn còn một khe lý thuyết (sửa trong cùng một tick MÀ
        /// giữ nguyên đúng số byte) — chấp nhận, vì cái giá của việc chắc chắn hơn là đọc và băm cả
        /// file ở mỗi lần nạp.</para>
        /// </summary>
        public static string DauFile(string dataDir, string file)
        {
            string bo_qua;
            if (!TenHopLe(file, out bo_qua)) return "";
            if (string.IsNullOrWhiteSpace(dataDir)) return "";
            try
            {
                var fi = new FileInfo(Path.Combine(dataDir, file));
                if (!fi.Exists) return "";
                return fi.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture)
                       + ":" + fi.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch { return ""; }
        }

        /// <summary>
        /// Kể từ lúc nơi gọi chụp <paramref name="dauLucNap"/>, file có bị SỬA TỪ BÊN NGOÀI không.
        /// <para>Một dòng so chuỗi, nhưng đặt ở đây có lý do: nó là câu hỏi phải hỏi ngay TRƯỚC MỖI
        /// LẦN GHI, không riêng lúc khôi phục phiên. Bàn công cụ có tới hai tab mở được cùng một file
        /// (tab Tướng và tab FX cùng sửa <c>roster.json</c>; tab Tướng và tab Màn chơi cùng sửa
        /// <c>stage_*.json</c>), nên "ai đó vừa sửa file" còn có nghĩa là CHÍNH CỬA SỔ NÀY ở tab bên
        /// cạnh — và ghi đè lúc đó là xoá việc vừa làm xong ở tab kia.</para>
        /// <para><paramref name="dauLucNap"/> rỗng nghĩa là "lúc nạp chưa có file" — file nay đã có
        /// thì vẫn tính là đổi, vì lần ghi tới sẽ đè lên một file ta chưa hề đọc.</para>
        /// </summary>
        public static bool FileDaDoiTuLucNap(string dataDir, string file, string dauLucNap)
            => !string.Equals(DauFile(dataDir, file), dauLucNap ?? "", StringComparison.Ordinal);

        // ── Ghi ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// Ghi một file cấu hình. Trả về false kèm <paramref name="error"/> nói RÕ vì sao — nơi gọi
        /// phải hiện câu đó lên, vì "lưu thất bại" trong im lặng đúng là căn bệnh mà cả nhánh công
        /// cụ này sinh ra để chữa.
        /// <para>Thứ tự cố ý: kiểm tên → kiểm thư mục → kiểm nội dung → SAO LƯU → ghi. Mọi lối từ
        /// chối đều xảy ra TRƯỚC khi đụng vào đĩa, nên một lần gọi hỏng không để lại vết gì (kể cả
        /// một file <c>.bak</c> vô nghĩa đè mất bản lùi tốt trước đó).</para>
        /// </summary>
        public static bool Write(string dataDir, string file, string json, out string error)
        {
            if (!TenHopLe(file, out error)) return false;
            if (!ThuMucCoThat(dataDir, out error)) return false;

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "nội dung rỗng — không ghi đè bản đang chạy được bằng một file trắng.";
                return false;
            }
            if (!JsonHopLe(json, out error)) return false;

            string path = Path.Combine(dataDir, file);
            string tam = path + TempSuffix;
            try
            {
                // GHI RA FILE TẠM RỒI HOÁN ĐỔI — tuyệt đối không `WriteAllText` thẳng lên bản gốc.
                // `WriteAllText` cắt cụt file đích NGAY khi mở, rồi mới rót nội dung mới vào; chết
                // giữa chừng (hết đĩa, mất điện, Unity bị kill) là bản gốc thành file cụt, mà `Read`
                // lại từ chối tên `.bak` nên chính công cụ này không mở lại được bản lùi. Đổi tên thì
                // hệ tệp lo phần nguyên tử: người đọc luôn thấy HOẶC bản cũ trọn vẹn HOẶC bản mới
                // trọn vẹn, không bao giờ thấy nửa vời.
                File.WriteAllText(tam, json, Utf8KhongBOM);

                if (File.Exists(path))
                    // File.Replace làm luôn cả bản lùi: đích cũ thành .bak, file tạm thành đích.
                    // ignoreMetadataErrors = true để một lỗi chép ACL/thuộc tính không làm hỏng cả
                    // lần lưu — nội dung mới ra được đĩa quan trọng hơn nhiều so với siêu dữ liệu.
                    File.Replace(tam, path, path + BackupSuffix, true);
                else
                    File.Move(tam, path);          // lần ghi ĐẦU: chưa có gì để lùi, không sinh .bak rỗng
            }
            catch (Exception e)
            {
                DonFileTam(tam);
                error = $"không ghi được '{path}': {e.Message}";
                return false;
            }
            error = "";
            return true;
        }

        /// <summary>Dọn file tạm của một lần ghi hỏng. Nuốt lỗi vì đây đã là đường THẤT BẠI rồi:
        /// câu lỗi phải nói về việc ghi không xong, chứ không phải về việc dọn dẹp không xong.</summary>
        static void DonFileTam(string tam)
        {
            try { if (File.Exists(tam)) File.Delete(tam); } catch { }
        }

        // ── Đọc thư viện đội hình ────────────────────────────────────────────────

        /// <summary>
        /// Đọc <c>formations.json</c> thành DTO để sửa. Cặp đôi của <see cref="WriteFormations"/>:
        /// đọc bằng DTO chứ không bằng <see cref="FormationLoader.Load"/>, vì Load dựng ra
        /// <c>FormationSpec</c> (bản đã diễn giải) — ghi ngược từ đó là mất mọi thứ Spec không giữ.
        /// <para>null + <paramref name="error"/> khi thiếu file hoặc file hỏng. Tab Editor phải hiện
        /// câu đó lên chứ KHÔNG được lặng lẽ mở ra một thư viện rỗng rồi cho người dùng bấm Lưu —
        /// một lần Lưu như thế là xoá trắng đội hình của cả dự án.</para>
        /// </summary>
        public static FormationLibraryDto ReadFormations(string dataDir, out string error)
        {
            string json = Read(dataDir, FormationLoader.FileName);
            if (json == null)
            {
                error = $"không đọc được '{FormationLoader.FileName}' trong '{dataDir}'.";
                return null;
            }
            try
            {
                var dto = Wire.Deserialize<FormationLibraryDto>(json);
                if (dto == null)
                {
                    error = $"'{FormationLoader.FileName}' không dựng ra thư viện nào — file rỗng hay hỏng?";
                    return null;
                }
                if (dto.Formations == null) dto.Formations = new List<FormationDto>();
                error = "";
                return dto;
            }
            catch (Exception e)
            {
                error = $"'{FormationLoader.FileName}' không phải JSON hợp lệ nên KHÔNG mở được: {e.Message}";
                return null;
            }
        }

        /// <summary>
        /// Ghi thư viện đội hình. BẮT BUỘC đi qua <see cref="FormationLoader.ToJson"/>: định dạng
        /// "mỗi ô đúng một dòng" là MỘT PHẦN CỦA TÍNH NĂNG — chủ dự án sửa file này trực tiếp và bàn
        /// giao cho người khác config. Kết xuất bằng <c>SerializeObject(Indented)</c> sẽ nở mỗi ô
        /// thành 14 dòng toàn <c>null</c>/<c>0.0</c> và nghiền nát file người ta đã viết tay gọn gàng.
        /// </summary>
        public static bool WriteFormations(string dataDir, FormationLibraryDto dto, out string error)
        {
            if (dto == null)
            {
                error = "không có thư viện đội hình để ghi.";
                return false;
            }
            return Write(dataDir, FormationLoader.FileName, FormationLoader.ToJson(dto), out error);
        }

        // ── Đọc / ghi một file cấu hình dưới dạng cây JSON thô ───────────────────

        /// <summary>Đọc một file thành cây JSON THÔ để sửa bằng form. <c>null</c> + lý do khi thiếu
        /// file hoặc file hỏng — nơi gọi PHẢI hiện câu đó lên chứ không được lặng lẽ mở ra một cây
        /// rỗng rồi cho bấm Lưu, vì một lần Lưu như thế là xoá trắng cả file.</summary>
        public static JObject ReadJObject(string dataDir, string file, out string error)
        {
            string json = Read(dataDir, file);
            if (json == null)
            {
                error = $"không đọc được '{file}' trong '{dataDir}'.";
                return null;
            }
            try
            {
                var o = JObject.Parse(json);
                error = "";
                return o;
            }
            catch (Exception e)
            {
                error = $"'{file}' không phải JSON hợp lệ nên KHÔNG mở được: {e.Message}";
                return null;
            }
        }

        /// <summary>Ghi một cây JSON, kết xuất theo lối CHO NGƯỜI ĐỌC (xem
        /// <see cref="ToJsonNguoiDoc"/>). Mọi chốt chặn của <see cref="Write"/> vẫn nguyên.</summary>
        public static bool WriteJObject(string dataDir, string file, JObject doc, out string error)
        {
            if (doc == null)
            {
                error = "không có nội dung để ghi.";
                return false;
            }
            return Write(dataDir, file, ToJsonNguoiDoc(doc), out error);
        }

        // ── Kết xuất cho người đọc ───────────────────────────────────────────────

        /// <summary>Bề rộng tối đa của một dòng gộp. Chọn 160 để <c>"MainTactic": { … }</c> — khối được
        /// gộp một dòng nhiều nhất trong roster.json viết tay — vẫn nằm gọn trên một dòng.</summary>
        const int RongToiDa = 160;

        /// <summary>
        /// Kết xuất cây JSON CHO NGƯỜI ĐỌC VÀ SỬA TAY: khối nào đủ ngắn thì gộp về MỘT DÒNG, dài
        /// mới xuống dòng.
        /// <para><b>Vì sao không dùng <c>Formatting.Indented</c>:</b> nó nở
        /// <c>"TerrainBonus": { "Plain": 0.25, "City": 0.25 }</c> thành bốn dòng và
        /// <c>"Formation"</c> của Trương Phi thành BỐN MƯƠI dòng — file 90 dòng người ta viết tay
        /// thành 400 dòng ngay lần Lưu đầu tiên. Cùng một lý do đã tốn hẳn một vòng sửa ở
        /// <see cref="Ctxd.Server.FormationLoader.ToJson"/>.</para>
        /// <para><b>Điều này KHÔNG giữ nguyên được từng dòng người ta gõ</b> — không thư viện JSON
        /// nào làm được thế. File vẫn bị xếp lại một lần ở lần Lưu đầu; nơi gọi phải NÓI TRƯỚC cho
        /// người dùng biết. Bù lại: nội dung không suy suyển (có test trên dữ liệu thật), và bản cũ
        /// còn nguyên ở <c>.bak</c>.</para>
        /// </summary>
        public static string ToJsonNguoiDoc(JObject goc)
        {
            if (goc == null) return "{}\n";
            var sb = new StringBuilder();
            Viet(goc, sb, 0);
            sb.Append('\n');            // file cấu hình luôn kết thúc bằng một dòng trống
            return sb.ToString();
        }

        static void Viet(JToken t, StringBuilder sb, int cap)
        {
            string mot_dong = MotDong(t);
            if (mot_dong != null && cap * 2 + mot_dong.Length <= RongToiDa)
            {
                sb.Append(mot_dong);
                return;
            }

            var o = t as JObject;
            if (o != null)
            {
                sb.Append("{\n");
                bool dau = true;
                foreach (var p in o.Properties())
                {
                    if (!dau) sb.Append(",\n");
                    dau = false;
                    Le(sb, cap + 1).Append(Khoa(p.Name)).Append(": ");
                    Viet(p.Value, sb, cap + 1);
                }
                sb.Append('\n');
                Le(sb, cap).Append('}');
                return;
            }

            var arr = t as JArray;
            if (arr != null)
            {
                sb.Append("[\n");
                for (int i = 0; i < arr.Count; i++)
                {
                    if (i > 0) sb.Append(",\n");
                    Le(sb, cap + 1);
                    Viet(arr[i], sb, cap + 1);
                }
                sb.Append('\n');
                Le(sb, cap).Append(']');
                return;
            }

            sb.Append(t.ToString(Formatting.None));
        }

        /// <summary>Dạng MỘT DÒNG của một token. Đối tượng có khoảng đệm trong ngoặc, mảng thì không
        /// — đúng thói quen đang có trong các file cấu hình viết tay của dự án.
        /// <para>ĐỆ QUY chứ không gọi <c>ToString(Formatting.None)</c> cho phần con: nếu không thì
        /// cùng một đối tượng lại được viết theo hai lối khác nhau tuỳ nó nằm trong một khối đã gộp
        /// hay chưa — và người đọc file sẽ tưởng hai lối ấy có nghĩa khác nhau.</para></summary>
        static string MotDong(JToken t)
        {
            var o = t as JObject;
            if (o != null)
            {
                var phan = new List<string>();
                foreach (var p in o.Properties())
                    phan.Add(Khoa(p.Name) + ": " + MotDong(p.Value));
                return phan.Count == 0 ? "{}" : "{ " + string.Join(", ", phan.ToArray()) + " }";
            }

            var arr = t as JArray;
            if (arr != null)
            {
                var phan = new List<string>();
                for (int i = 0; i < arr.Count; i++) phan.Add(MotDong(arr[i]));
                return phan.Count == 0 ? "[]" : "[" + string.Join(", ", phan.ToArray()) + "]";
            }

            return t == null ? "null" : t.ToString(Formatting.None);
        }

        /// <summary>Tên khoá đã bọc ngoặc kép và thoát ký tự ĐÚNG CÁCH — tự ghép
        /// <c>"\"" + ten + "\""</c> là một khoá có dấu nháy trong tên đủ làm hỏng cả file.</summary>
        static string Khoa(string ten) => new JValue(ten ?? "").ToString(Formatting.None);

        static StringBuilder Le(StringBuilder sb, int cap) => sb.Append(' ', cap * 2);

        // ── Gom cả thư mục cho bộ soát lỗi ───────────────────────────────────────

        /// <summary>
        /// Đọc cả thư mục dữ liệu thành đầu vào cho <see cref="ConfigValidator.Validate"/>.
        /// <para>Phần gom file nằm ở đây (thuần C#, có test) chứ KHÔNG nằm trong <c>OnGUI</c>: khay
        /// soát lỗi của cửa sổ không được tự viết một luật nào, nó chỉ gom rồi đưa cho bộ soát lỗi.</para>
        /// <para><paramref name="hong"/> = những file KHÔNG PARSE NỔI. Chúng không vào được đầu vào
        /// (không có gì để soát), nhưng phải hiện lên khay — im lặng ở đây nghĩa là báo "sạch" cho
        /// một thư mục mà game còn chẳng nạp được.</para>
        /// <para><paramref name="knownVisualIds"/> để <c>null</c> nghĩa là BỎ QUA kiểm ngoại hình,
        /// không phải "kho art rỗng" — đúng quy ước của <see cref="ValidationInput"/>.</para>
        /// </summary>
        public static ValidationInput LoadForValidation(string dataDir, HashSet<string> knownVisualIds,
                                                        out List<ConfigIssue> hong)
        {
            hong = new List<ConfigIssue>();
            var input = new ValidationInput { KnownVisualIds = knownVisualIds };

            string loi;
            if (!ThuMucCoThat(dataDir, out loi))
            {
                hong.Add(new ConfigIssue
                {
                    Level = IssueLevel.Error,
                    File = string.IsNullOrWhiteSpace(dataDir) ? "(chưa dò ra thư mục dữ liệu)" : dataDir,
                    Path = "",
                    Message = loi,
                    Suggestion = "kiểm lại xem thư mục Server/data còn nằm cạnh thư mục Assets không.",
                });
                return input;   // KnownStageFiles để null → bộ soát lỗi bỏ qua kiểm file kịch bản
            }

            input.KnownStageFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            input.Roster = DocJson(dataDir, "roster.json", hong);
            input.Formations = DocJson(dataDir, FormationLoader.FileName, hong);
            input.Stages = DocJson(dataDir, "stages.json", hong);

            foreach (string duong in Directory.GetFiles(dataDir, "*.json"))
            {
                // GetFiles("*.json") trên Windows còn vớ cả tên 8.3, phải soi lại đuôi cho chắc.
                if (!string.Equals(Path.GetExtension(duong), ".json", StringComparison.OrdinalIgnoreCase))
                    continue;
                string ten = Path.GetFileName(duong);
                if (LaFileGoc(ten)) continue;

                // File CÓ MẶT thì ghi nhận là màn có kịch bản, kể cả khi nội dung hỏng: nếu không,
                // một file hỏng sẽ bị kêu hai lần (một câu "JSON hỏng" + một câu "màn thiếu kịch bản"),
                // và người đọc tưởng có hai chỗ sai.
                string id = Path.GetFileNameWithoutExtension(duong);
                input.KnownStageFiles.Add(id);
                var o = DocJson(dataDir, ten, hong);
                if (o != null) input.Scenarios[id] = o;
            }
            return input;
        }

        /// <summary>
        /// Đọc MỌI file <c>*.json</c> trong thư mục dữ liệu thành cây JSON THÔ, tra theo TÊN FILE
        /// ("roster.json", "stage_khanhvang.json"…). Đầu vào cho
        /// <see cref="FormationLibraryEdit.TimNoiDungDoiHinh"/>.
        /// <para>Khác <see cref="LoadForValidation"/> ở chỗ KHÔNG chia sẵn thành roster/stages/kịch
        /// bản: câu hỏi "còn ai trỏ tới đội hình này" không quan tâm file nào là file gì, nó chỉ cần
        /// mọi cây JSON có trên đĩa.</para>
        /// <para><paramref name="khongDocDuoc"/> = file có mặt mà KHÔNG parse nổi (đã sắp thứ tự).
        /// Nơi gọi phải nói ra: đếm được 0 chỗ trỏ tới trong khi có file không đọc được thì con số
        /// 0 đó là lời hứa suông, mà người dùng lại sắp dựa vào nó để bấm Xoá.</para>
        /// </summary>
        public static Dictionary<string, JObject> DocMoiFileJson(string dataDir, out List<string> khongDocDuoc)
        {
            var ra = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
            khongDocDuoc = new List<string>();

            string loi;
            if (!ThuMucCoThat(dataDir, out loi))
            {
                khongDocDuoc.Add("(cả thư mục dữ liệu — " + loi + ")");
                return ra;
            }

            foreach (string duong in Directory.GetFiles(dataDir, "*.json"))
            {
                // GetFiles("*.json") trên Windows còn vớ cả tên 8.3, phải soi lại đuôi cho chắc.
                if (!string.Equals(Path.GetExtension(duong), ".json", StringComparison.OrdinalIgnoreCase))
                    continue;
                string ten = Path.GetFileName(duong);
                string noi_dung = Read(dataDir, ten);
                if (noi_dung == null) { khongDocDuoc.Add(ten); continue; }
                try { ra[ten] = JObject.Parse(noi_dung); }
                catch { khongDocDuoc.Add(ten); }
            }

            khongDocDuoc.Sort(StringComparer.Ordinal);
            return ra;
        }

        // ── Mấy hàm dùng chung ───────────────────────────────────────────────────

        static JObject DocJson(string dataDir, string ten, List<ConfigIssue> hong)
        {
            string noi_dung = Read(dataDir, ten);
            if (noi_dung == null) return null;      // không có file = không có gì để soát, không phải lỗi
            try { return JObject.Parse(noi_dung); }
            catch (Exception e)
            {
                hong.Add(new ConfigIssue
                {
                    Level = IssueLevel.Error,
                    File = ten,
                    Path = "",
                    Message = $"file không phải JSON hợp lệ nên KHÔNG soát được, và game cũng không nạp " +
                              $"nổi nó: {e.Message}",
                });
                return null;
            }
        }

        /// <summary>Tên này có phải MỘT TRONG BA file gốc không (roster / formations / stages).
        /// <para>Công khai vì luật đặt Id màn chơi cần đúng câu trả lời ấy: Id màn TRỞ THÀNH tên file,
        /// nên Id "roster" nghĩa là kịch bản của màn đó ghi đè lên sổ tướng dùng chung. Hỏi ở đây chứ
        /// không chép ba cái tên sang chỗ khác.</para></summary>
        public static bool LaFileGoc(string ten)
        {
            foreach (var g in FileGoc)
                if (string.Equals(ten, g, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// Tên file phải là một tên TRẦN nằm gọn trong thư mục dữ liệu. Một tên lọt lưới là công cụ
        /// ghi đè được bất cứ file nào trên máy chủ dự án, nên đây là bảng chặn chứ không phải kiểm
        /// tra cho vui.
        /// <para>Ba dấu <c>/</c> <c>\</c> <c>:</c> phải soi TAY chứ không tin vào
        /// <c>Path.GetInvalidFileNameChars()</c>: trên Linux hàm đó chỉ trả về <c>\0</c> và <c>/</c>,
        /// nên <c>C:\Windows\x.json</c> lọt thẳng — mà bộ test này chạy được cả trên Linux.</para>
        /// </summary>
        /// <para>Công khai vì Id màn chơi TRỞ THÀNH tên file: luật đặt Id phải chạy đúng bảng chặn này
        /// TRƯỚC khi người dùng gõ xong, chứ không phải để tới lúc bấm Lưu mới từ chối — lúc đó họ đã
        /// điền xong cả một kịch bản dưới một cái Id không ghi ra đĩa được.</para>
        public static bool TenHopLe(string file, out string error)
        {
            if (string.IsNullOrWhiteSpace(file))
            {
                error = "chưa cho biết ghi vào file nào.";
                return false;
            }
            if (file != file.Trim())
            {
                error = $"tên file '{file}' có khoảng trắng thừa ở đầu/cuối — Windows tự cắt đi rồi ghi " +
                        "vào một file KHÁC với cái bạn tưởng.";
                return false;
            }
            if (file.IndexOf("..", StringComparison.Ordinal) >= 0)
            {
                error = $"tên file '{file}' có '..' — công cụ chỉ được ghi TRONG thư mục dữ liệu.";
                return false;
            }
            if (file.IndexOf('/') >= 0 || file.IndexOf('\\') >= 0 || file.IndexOf(':') >= 0)
            {
                error = $"tên file '{file}' có dấu ngăn đường dẫn — phải là tên TRẦN, nằm ngay trong " +
                        "thư mục dữ liệu.";
                return false;
            }
            foreach (char c in Path.GetInvalidFileNameChars())
                if (file.IndexOf(c) >= 0)
                {
                    error = $"tên file '{file}' có ký tự hệ điều hành không cho phép đặt tên.";
                    return false;
                }
            if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                error = $"tên file '{file}' không kết thúc bằng '.json' — công cụ chỉ ghi file cấu hình JSON.";
                return false;
            }
            // Chốt chặn CUỐI, và là chốt lọt qua cả bốn chốt trên: 'CON.json' không có ký tự cấm,
            // không có dấu ngăn đường, đúng đuôi .json — nhưng nó KHÔNG PHẢI FILE. Windows đưa nó
            // thẳng vào thiết bị console, nên lần ghi "thành công" mà trên đĩa không có gì.
            string than = file.Split('.')[0];
            foreach (var d in TenThietBi)
                if (string.Equals(than, d, StringComparison.OrdinalIgnoreCase))
                {
                    error = $"tên file '{file}' trùng tên THIẾT BỊ của Windows ('{d}') — Windows sẽ ghi vào " +
                            "thiết bị đó chứ không ra đĩa, tức là báo đã lưu mà thật ra chưa lưu gì. Đổi tên khác.";
                    return false;
                }
            error = "";
            return true;
        }

        /// <summary>Thư mục dữ liệu phải CÓ THẬT. Tự tạo cây thư mục ở một đường dẫn dò sai nghĩa là
        /// rải file cấu hình lung tung rồi cửa sổ báo "đã lưu", trong khi server vẫn đọc bản cũ.</summary>
        static bool ThuMucCoThat(string dataDir, out string error)
        {
            if (string.IsNullOrWhiteSpace(dataDir))
            {
                error = "chưa dò ra thư mục dữ liệu (Server/data).";
                return false;
            }
            if (!Directory.Exists(dataDir))
            {
                error = $"không thấy thư mục dữ liệu '{dataDir}' — công cụ KHÔNG tự tạo, vì tạo nhầm chỗ " +
                        "thì file ghi ra không ai đọc mà cửa sổ vẫn báo đã lưu.";
                return false;
            }
            error = "";
            return true;
        }

        /// <summary>Nội dung phải là một ĐỐI TƯỢNG JSON đọc trọn vẹn được. Mọi file cấu hình của dự án
        /// đều có gốc là <c>{ … }</c>, và <c>JObject.Parse</c> còn chặn cả rác thừa phía sau — thứ mà
        /// một lần kết xuất cụt sẽ để lại.</summary>
        static bool JsonHopLe(string json, out string error)
        {
            try
            {
                JObject.Parse(json);
                error = "";
                return true;
            }
            catch (Exception e)
            {
                error = $"nội dung không phải JSON hợp lệ nên KHÔNG ghi — bản trên đĩa giữ nguyên. {e.Message}";
                return false;
            }
        }
    }
}
