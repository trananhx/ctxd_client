// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. File này phải qua lọt cả ba
// đường biên dịch (Server/CtxdServer.csproj, bộ test, và Unity), vì cả ba đều glob Assets/Ctxd/Config/**.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Ctxd.Server;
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

        /// <summary>Ba file gốc; mọi <c>*.json</c> còn lại trong thư mục dữ liệu là một kịch bản trận,
        /// và tên file chính là Id màn.</summary>
        static readonly string[] FileGoc = { "roster.json", FormationLoader.FileName, "stages.json" };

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
            try
            {
                // Sao lưu TRƯỚC. Nếu WriteAllText chết giữa chừng (hết đĩa, mất điện) thì bản cũ vẫn
                // còn nguyên ở .bak — đây chính là lý do sao lưu, chứ không phải để cho đẹp.
                if (File.Exists(path)) File.Copy(path, path + BackupSuffix, true);
                File.WriteAllText(path, json, Utf8KhongBOM);
            }
            catch (Exception e)
            {
                error = $"không ghi được '{path}': {e.Message}";
                return false;
            }
            error = "";
            return true;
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

        static bool LaFileGoc(string ten)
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
        static bool TenHopLe(string file, out string error)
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
