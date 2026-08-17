using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Ctxd.Battle.Sim.Net;
using Ctxd.Config;

namespace Ctxd.Server.Workbench
{
    /// <summary>
    /// Phần "trả lời câu hỏi" của bàn công cụ web — nơi duy nhất biến bảng mô tả
    /// <see cref="ConfigSchema"/> thành JSON cho trình duyệt đọc.
    /// <para><b>VÌ SAO có lớp này thay vì để trang web tự khai:</b> cả đợt trước dựng lên nguyên tắc
    /// "bảng mô tả 106 trường là nguồn sự thật DUY NHẤT", có test reflection ép nó không lệch khỏi
    /// code. Nếu JavaScript tự khai nhãn trường / danh sách giá trị hợp lệ thì có HAI nguồn, và chúng
    /// sẽ trôi xa nhau trong im lặng — thêm một binh chủng vào enum là trang web vẫn hiện 5 lựa chọn
    /// cũ mà không ai biết. Nên trang web KHÔNG khai gì cả, nó HỎI đường <c>/api/schema</c> này.</para>
    /// <para>Tên kiểu tiếng Việt lấy thẳng từ <see cref="ConfigDocGen.TenKieu"/> — cùng bảng dịch mà
    /// tài liệu <c>docs/config-reference.md</c> đang dùng. Cố tình KHÔNG chép ra bảng thứ hai: web và
    /// tài liệu phải gọi một trường bằng cùng một chữ, nếu không người dùng đọc tài liệu rồi mở web
    /// lại thấy hai tên khác nhau cho cùng một thứ.</para>
    /// <para>THUẦN C# — không đụng UnityEngine — để bộ test biên dịch được lớp này mà không cần Unity.</para>
    /// </summary>
    public static class WorkbenchApi
    {
        /// <summary>
        /// Toàn bộ bảng mô tả dưới dạng JSON: một MẢNG các bảng loại đối tượng, theo đúng thứ tự đăng ký
        /// trong <see cref="ConfigSchema.All"/> (tất định — trang web dựa vào đó để xếp menu).
        /// <para>Hình dạng mỗi bảng: <c>{ id, name, owner, fields: [ { name, kind, kindVi, default, desc,
        /// allowed, refTarget, required, isList } ] }</c>. Đây là HỢP ĐỒNG, có test giữ — đổi tên khoá
        /// là gãy trang web, nên đổi thì phải đổi cả hai đầu cùng lúc.</para>
        /// <para>In thụt lề chứ không nén: đây là công cụ chạy trên máy cá nhân, người dùng sẽ mở thẳng
        /// <c>/api/schema</c> trong trình duyệt để soi khi trang web hiện sai — vài KB thừa đổi lấy việc
        /// đọc được bằng mắt là món hời.</para>
        /// </summary>
        public static string SchemaJson()
        {
            var arr = new JArray();
            foreach (var t in ConfigSchema.All)
            {
                var fields = new JArray();
                foreach (var f in t.Fields)
                {
                    fields.Add(new JObject
                    {
                        ["name"]      = f.Name,
                        // kind = tên enum TIẾNG ANH: dành cho JavaScript rẽ nhánh chọn ô nhập (switch/case).
                        ["kind"]      = f.Kind.ToString(),
                        // kindVi = chữ hiện cho NGƯỜI đọc. Hai vai khác nhau nên phải là hai khoá khác nhau:
                        // gộp lại thì hoặc code rẽ nhánh theo tiếng Việt (mong manh), hoặc người dùng đọc tiếng Anh.
                        ["kindVi"]    = ConfigDocGen.TenKieu(f.Kind),
                        ["default"]   = f.Default ?? "",
                        ["desc"]      = f.Desc ?? "",
                        // CỐ TÌNH KHÔNG XUẤT FieldSpec.EnumType — đây không phải chỗ bị sót.
                        // Nó là System.Type, và (a) thừa: EnumType với Allowed luôn được khai KÈM
                        // NHAU trong bảng mô tả, nên "allowed" ngay dưới đã nói đủ; (b) JSON hoá ra
                        // chuỗi tên assembly ("Ctxd.Battle.Sim.TroopType, CtxdSim, Version=…") —
                        // JavaScript không làm gì được với nó ngoài việc hiện ra màn hình cho người
                        // dùng hoảng. Có test Schema_Json_CO_Y_Khong_Xuat_EnumType giữ chỗ bỏ này.
                        // null (chứ không phải mảng rỗng) = "trường này KHÔNG có danh sách giá trị cố định".
                        // Mảng rỗng sẽ nói dối rằng có danh sách nhưng không giá trị nào hợp lệ.
                        ["allowed"]   = f.Allowed == null ? (JToken)JValue.CreateNull() : new JArray(f.Allowed),
                        ["refTarget"] = string.IsNullOrEmpty(f.RefTarget) ? (JToken)JValue.CreateNull() : f.RefTarget,
                        ["required"]  = f.Required,
                        ["isList"]    = f.IsList,
                    });
                }

                arr.Add(new JObject
                {
                    ["id"]     = t.Id,
                    ["name"]   = t.Name,
                    ["owner"]  = t.Owner ?? "",
                    ["fields"] = fields,
                });
            }
            return arr.ToString(Formatting.Indented);
        }

        // ══ Chặn đường dẫn ═══════════════════════════════════════════════════════

        /// <summary>Đuôi file DUY NHẤT được đọc/ghi trong thư mục dữ liệu.</summary>
        private const string DuoiChoPhep = ".json";

        /// <summary>
        /// Biến tên file người dùng gửi lên thành đường dẫn thật, HOẶC từ chối kèm lý do bằng tiếng Việt.
        /// <para><b>VÌ SAO là hàm THUẦN, tách hẳn khỏi <see cref="WorkbenchHost"/>:</b> từ task này bàn
        /// công cụ có quyền GHI FILE, nên một lỗ ở đây không còn là "lộ nội dung file" mà là GHI ĐÈ file
        /// bất kỳ trên máy người dùng — <c>?file=../../../.git/config</c> chẳng hạn. Loại lỗ đó không thể
        /// chỉ thử tay bằng curl vài lần rồi tin: nó phải có test BẢNG liệt kê từng biến thể tấn công, mà
        /// muốn test bảng thì hàm phải gọi được không cần dựng máy chủ.</para>
        /// <para>Ba lớp chặn, cố ý chồng lên nhau vì mỗi lớp bịt một lỗ khác nhau — cùng khuôn với
        /// <c>WorkbenchHost.FileTinh</c>, và chặt hơn ở chỗ đây KHÔNG cho thư mục con:
        /// <list type="number">
        /// <item>soi cả chuỗi THÔ lẫn chuỗi đã giải mã <c>%xx</c> — soi mỗi bản thô thì <c>%2e%2e%2f</c>
        /// lọt thẳng qua, mà chuỗi đó đến từ query string nên rất có thể đã (hoặc chưa) được ai đó giải mã
        /// một lần rồi; không đoán, soi cả hai;</item>
        /// <item>danh sách TRẮNG đuôi <c>.json</c> — không phải danh sách đen;</item>
        /// <item>ghép xong thì đối chiếu lại phải nằm TRONG thư mục dữ liệu — lưới cuối, bắt cả những cách
        /// lách chưa ai nghĩ ra (junction, tên 8.3, ký tự lạ của Windows).</item>
        /// </list></para>
        /// </summary>
        /// <param name="full">Đường dẫn tuyệt đối đã kiểm; chỉ có nghĩa khi hàm trả về true.</param>
        /// <param name="error">Lý do từ chối, hiện thẳng cho người dùng. Rỗng khi hàm trả về true —
        /// từ chối mà im lặng thì người dùng gõ lại đúng chữ đó thêm mười lần.</param>
        public static bool SafeDataPath(string dataDir, string name, out string full, out string error)
        {
            full = null;
            error = "";

            if (string.IsNullOrWhiteSpace(dataDir)) { error = "chưa biết thư mục dữ liệu."; return false; }
            if (string.IsNullOrWhiteSpace(name)) { error = "thiếu tên file."; return false; }

            // ── Lớp 1: soi bản thô VÀ bản đã giải mã %xx ─────────────────────────
            string giaiMa;
            try { giaiMa = Uri.UnescapeDataString(name); }
            catch (Exception) { error = $"tên file '{name}' có chuỗi %xx không hợp lệ."; return false; }

            foreach (var s in new[] { name, giaiMa })
            {
                if (s.Contains("..") || s.IndexOf('/') >= 0 || s.IndexOf('\\') >= 0
                    || s.IndexOf(':') >= 0 || s.IndexOf('\0') >= 0
                    || s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    error = $"tên file '{name}' không hợp lệ — chỉ nhận TÊN FILE nằm ngay trong thư mục "
                          + "dữ liệu, không có '..', không có '/' hay '\\', không phải đường dẫn tuyệt đối.";
                    return false;
                }
                // Không tự nhiên đi được ra khỏi thư mục nữa sau các kiểm trên, nhưng vẫn chốt thêm:
                // rẻ, và bắt được những dạng lạ của Windows chưa ai nghĩ tới.
                if (s != Path.GetFileName(s))
                {
                    error = $"tên file '{name}' không phải một tên file trơn.";
                    return false;
                }
            }

            // ── Lớp 2: danh sách trắng đuôi ──────────────────────────────────────
            // Kiểm CẢ hai cách: EndsWith bắt được "roster.json\0.txt" (Win32 cắt chuỗi ở NUL, còn
            // GetExtension thì thấy ".txt"), GetExtension bắt được "roster.json " (Windows tự xén
            // khoảng trắng cuối tên file, nên chuỗi trông khác mà mở ra cùng một file).
            if (!name.EndsWith(DuoiChoPhep, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(Path.GetExtension(name), DuoiChoPhep, StringComparison.OrdinalIgnoreCase)
                || Path.GetFileNameWithoutExtension(name).Length == 0)
            {
                error = $"chỉ đọc/ghi được file '{DuoiChoPhep}' (nhận được '{name}').";
                return false;
            }

            // ── Lớp 3: lưới cuối — đường dẫn thật phải nằm TRONG thư mục dữ liệu ─
            string goc;
            string that;
            try
            {
                goc = Path.GetFullPath(dataDir);
                if (!goc.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                    goc += Path.DirectorySeparatorChar;
                that = Path.GetFullPath(Path.Combine(goc, name));
            }
            catch (Exception) { error = $"tên file '{name}' không dựng được thành đường dẫn."; return false; }

            if (!that.StartsWith(goc, StringComparison.OrdinalIgnoreCase))
            {
                error = $"tên file '{name}' trỏ ra NGOÀI thư mục dữ liệu.";
                return false;
            }

            full = that;
            return true;
        }

        /// <summary>Gốc repo suy từ thư mục dữ liệu (<c>&lt;gốc&gt;/Server/data</c> → lùi hai cấp).
        /// null nếu không lùi được — nơi gọi phải chịu được điều đó, vì công cụ có thể chạy tách rời repo.</summary>
        public static string RepoRootFromDataDir(string dataDir)
        {
            if (string.IsNullOrWhiteSpace(dataDir)) return null;
            // Xén dấu phân cách cuối trước: Directory.GetParent("…\data\") trả về chính "…\data".
            string d = dataDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            try { return Directory.GetParent(d)?.Parent?.FullName; }
            catch (Exception) { return null; }
        }

        // ══ Danh sách file dữ liệu ═══════════════════════════════════════════════

        /// <summary>
        /// Mọi file config trong thư mục dữ liệu, kèm LOẠI để trang web biết mở bằng khuôn nào:
        /// <c>[{ "name":"roster.json", "type":"roster" }, …]</c>, loại ∈ roster · formations · stages · scenario.
        /// <para>Ba file gốc lên ĐẦU theo thứ tự cố định rồi mới tới kịch bản (sắp theo tên): menu nhảy chỗ
        /// giữa hai lần mở trang là thứ làm người dùng bấm nhầm file rồi sửa nhầm.</para>
        /// <para>Thiếu thư mục → mảng RỖNG, không ném: trang web phải hiện được cả khi chạy tách rời repo.</para>
        /// </summary>
        public static string ListFiles(string dataDir)
        {
            var arr = new JArray();
            foreach (var ten in TenFileJson(dataDir))
                arr.Add(new JObject { ["name"] = ten, ["type"] = LoaiFile(ten) });
            return arr.ToString(Formatting.Indented);
        }

        /// <summary>Ba file gốc, ĐÚNG thứ tự hiện ra. Cũng là danh sách "không phải kịch bản".</summary>
        private static readonly string[] FileGoc = { "roster.json", "formations.json", "stages.json" };

        private static List<string> TenFileJson(string dataDir)
        {
            var conLai = new List<string>();
            var co = new List<string>();
            if (string.IsNullOrWhiteSpace(dataDir) || !Directory.Exists(dataDir)) return co;

            foreach (var p in Directory.GetFiles(dataDir, "*" + DuoiChoPhep))
            {
                // GetFiles("*.json") trên Windows còn vớ cả tên 8.3 — lọc lại bằng đuôi thật.
                if (!string.Equals(Path.GetExtension(p), DuoiChoPhep, StringComparison.OrdinalIgnoreCase)) continue;
                conLai.Add(Path.GetFileName(p));
            }
            conLai.Sort(StringComparer.OrdinalIgnoreCase);

            foreach (var g in FileGoc)
            {
                int i = conLai.FindIndex(x => string.Equals(x, g, StringComparison.OrdinalIgnoreCase));
                if (i < 0) continue;
                co.Add(conLai[i]);
                conLai.RemoveAt(i);
            }
            co.AddRange(conLai);
            return co;
        }

        private static string LoaiFile(string ten)
        {
            if (Trung(ten, "roster.json")) return "roster";
            if (Trung(ten, "formations.json")) return "formations";
            if (Trung(ten, "stages.json")) return "stages";
            return "scenario";   // mọi *.json còn lại là một kịch bản, tên file chính là Id màn
        }

        // ══ Đọc / ghi file dữ liệu ═══════════════════════════════════════════════

        /// <summary>
        /// Nội dung file, NGUYÊN VĂN từng ký tự trên đĩa. null = tên không hợp lệ, không có file,
        /// hoặc đọc hỏng — ba ca đều dẫn tới "không có gì để hiện", nơi gọi phân biệt bằng
        /// <see cref="SafeDataPath"/> nếu cần nói rõ lý do.
        /// <para>KHÔNG parse-rồi-in-lại: người dùng đang sửa file bằng tay, cách họ xuống dòng và thụt
        /// lề là công sức của họ — nắn lại sau lưng là cách nhanh nhất làm họ mất lòng tin vào công cụ.</para>
        /// </summary>
        public static string ReadFile(string dataDir, string name)
        {
            if (!SafeDataPath(dataDir, name, out var full, out _)) return null;
            if (!File.Exists(full)) return null;
            try { return File.ReadAllText(full, Encoding.UTF8); }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Ghi đè một file config. Trả false kèm <paramref name="error"/> tiếng Việt khi từ chối —
        /// và khi từ chối thì file trên đĩa KHÔNG bị đụng tới một byte nào.
        /// <para>Thứ tự cố định, mỗi bước chặn một tai nạn khác nhau:
        /// <list type="number">
        /// <item><see cref="SafeDataPath"/> — không cho ghi ra ngoài thư mục dữ liệu;</item>
        /// <item><b>kiểm JSON TRƯỚC KHI đụng đĩa</b> — lưu một file hỏng là server game không nạp được
        /// nữa, mà người dùng thì chỉ biết khi vào trận thấy trắng trơn;</item>
        /// <item><b>sao lưu <c>.bak</c></b> rồi mới ghi — bàn công cụ này ghi đè công sức gõ tay của
        /// người khác, phải luôn còn một đường lùi;</item>
        /// <item><c>formations.json</c> đi qua <see cref="FormationLoader.ToJson"/>, xem ghi chú dưới.</item>
        /// </list></para>
        /// </summary>
        public static bool WriteFile(string dataDir, string name, string content, out string error)
        {
            if (!SafeDataPath(dataDir, name, out var full, out error)) return false;

            if (!Directory.Exists(dataDir))
            {
                // Không tự tạo thư mục: dataDir sai thì tạo ra một thư mục dữ liệu MA ở chỗ khác, người
                // dùng lưu vào đó cả buổi rồi không hiểu vì sao game không thấy thay đổi nào.
                error = $"không thấy thư mục dữ liệu '{dataDir}'.";
                return false;
            }

            // ── Kiểm JSON trước, chưa đụng đĩa ───────────────────────────────────
            JObject goc;
            try { goc = JToken.Parse(content ?? "") as JObject; }
            catch (Exception e)
            {
                error = "JSON hỏng cú pháp, KHÔNG lưu (file cũ giữ nguyên): " + e.Message;
                return false;
            }
            if (goc == null)
            {
                // "[1,2,3]" và "123" là JSON đúng cú pháp nhưng không file config nào có dạng đó —
                // nạp lên thành danh sách RỖNG trong im lặng, đúng loại hỏng cả dự án này sinh ra để chữa.
                error = "gốc file phải là một đối tượng { … }, KHÔNG lưu (file cũ giữ nguyên).";
                return false;
            }

            string raGhi = content;
            if (Trung(name, FormationLoader.FileName))
            {
                // formations.json PHẢI đi qua FormationLoader.ToJson chứ không ghi chuỗi thô.
                // Định dạng MỘT DÒNG MỖI Ô là thứ đã phải sửa hẳn một vòng mới có (xem ghi chú ở ToJson):
                // đội hình 12 ô mà in kiểu thụt lề thường thì nở thành 170 dòng toàn null/0.0, không ai
                // đọc nổi. Trình duyệt gửi lên bản nào cũng được — chỗ này nắn lại về đúng khuôn.
                try
                {
                    var dto = Wire.Deserialize<FormationLibraryDto>(content) ?? new FormationLibraryDto();
                    raGhi = FormationLoader.ToJson(dto);
                }
                catch (Exception e)
                {
                    error = "formations.json không dựng lại được thành thư viện đội hình, KHÔNG lưu: " + e.Message;
                    return false;
                }
            }

            try
            {
                if (File.Exists(full)) File.Copy(full, full + ".bak", true);
                // UTF8 KHÔNG BOM: server game và Unity đều đọc thẳng, còn BOM thì lẻn vào đầu file và
                // làm mọi bộ đọc JSON khó tính ném lỗi ở ký tự đầu tiên.
                File.WriteAllText(full, raGhi, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                error = "không ghi được file: " + e.Message;
                return false;
            }

            error = "";
            return true;
        }

        // ══ Soát lỗi ═════════════════════════════════════════════════════════════

        /// <summary>
        /// Chạy <see cref="ConfigValidator"/> trên cả thư mục dữ liệu, trả về danh sách phát hiện:
        /// <c>[{ level, file, path, message, suggestion }]</c>. Dữ liệu sạch → mảng RỖNG.
        /// <para>KHÔNG viết lại luật nào ở đây — nạp dữ liệu đúng khuôn mà <c>Program.Validate</c> và
        /// <c>ConfigValidatorTests</c> đang dùng, rồi giao cho bộ soát lỗi. Hai đường soát khác nhau mà
        /// ra hai kết quả khác nhau thì người dùng không biết tin đường nào.</para>
        /// <para>File hỏng CÚ PHÁP không làm hàm này ném: nó thành một phát hiện mức LỖI mang tên đúng
        /// file đó. Một dấu phẩy thừa không được làm câm cả lượt soát — người dùng cần thấy HẾT chỗ sai
        /// trong một lần chạy — và càng không được làm 500 cả máy chủ.</para>
        /// </summary>
        /// <param name="artIds">Mã ngoại hình có thật. <b>null = BỎ QUA kiểm VisualId</b> chứ không phải
        /// "kho rỗng" — đúng quy ước của <see cref="ValidationInput.KnownVisualIds"/>.</param>
        public static string ValidateJson(string dataDir, IEnumerable<string> artIds)
        {
            var arr = new JArray();
            if (string.IsNullOrWhiteSpace(dataDir) || !Directory.Exists(dataDir))
                return arr.ToString(Formatting.Indented);

            // File không đọc nổi xếp TRƯỚC: chưa sửa xong cú pháp thì mọi phát hiện khác đều là đoán mò.
            var hong = new List<ConfigIssue>();
            var input = new ValidationInput
            {
                Roster = DocJson(dataDir, "roster.json", hong),
                Formations = DocJson(dataDir, "formations.json", hong),
                Stages = DocJson(dataDir, "stages.json", hong),
                KnownVisualIds = artIds == null ? null : new HashSet<string>(artIds),
                KnownStageFiles = new HashSet<string>(),
            };

            foreach (var ten in TenFileJson(dataDir))
            {
                if (Array.Exists(FileGoc, g => Trung(g, ten))) continue;
                string id = Path.GetFileNameWithoutExtension(ten);
                input.KnownStageFiles.Add(id);
                var o = DocJson(dataDir, ten, hong);
                if (o != null) input.Scenarios[id] = o;
            }

            foreach (var i in hong) arr.Add(ToJson(i));
            foreach (var i in ConfigValidator.Validate(input)) arr.Add(ToJson(i));
            return arr.ToString(Formatting.Indented);
        }

        private static JObject ToJson(ConfigIssue i) => new JObject
        {
            // level = tên enum TIẾNG ANH ("Error"/"Warning") để JavaScript rẽ nhánh; chữ hiện cho người
            // đọc do trang web tự dịch — cùng lý do tách kind/kindVi ở SchemaJson.
            ["level"]      = i.Level.ToString(),
            ["file"]       = i.File ?? "",
            ["path"]       = i.Path ?? "",
            ["message"]    = i.Message ?? "",
            ["suggestion"] = i.Suggestion ?? "",
        };

        /// <summary>Đọc một file JSON; hỏng cú pháp thì ghi vào <paramref name="hong"/> và trả null
        /// (bộ soát lỗi coi null là "không được đưa file này" → bỏ qua, không kêu oan).</summary>
        private static JObject DocJson(string dataDir, string ten, List<ConfigIssue> hong)
        {
            string p = Path.Combine(dataDir, ten);
            if (!File.Exists(p)) return null;
            try { return JObject.Parse(File.ReadAllText(p)); }
            catch (Exception e)
            {
                hong.Add(new ConfigIssue
                {
                    Level = IssueLevel.Error, File = ten, Path = "",
                    Message = "file KHÔNG đọc được (lỗi cú pháp JSON): " + e.Message
                            + " — chưa sửa xong chỗ này thì không soát được nội dung bên trong.",
                });
                return null;
            }
        }

        // ══ Kho ngoại hình + FX ══════════════════════════════════════════════════

        /// <summary>
        /// Kho art để trang web dựng ô CHỌN thay vì bắt người dùng gõ tay mã hình:
        /// <c>{ "visualIds":["2","10",…], "fx":["eff/formation/att/top/1", …] }</c>.
        /// <para>Thiếu thư mục → hai mảng RỖNG, KHÔNG ném: kho art nằm trong Assets/, mà công cụ này phải
        /// chạy được cả khi ai đó chỉ chép mỗi Server/ đi nơi khác.</para>
        /// </summary>
        public static string ArtJson(string repoRoot)
        {
            var visuals = VisualIds(repoRoot);
            return new JObject
            {
                // Ở ĐÂY null thành mảng rỗng (khác quy ước của ValidateJson): trang web chỉ cần "có gì
                // để chọn", không có tư cách phán ai hỏng, nên không cần phân biệt "trống" với "không biết".
                ["visualIds"] = visuals == null ? new JArray() : new JArray(visuals),
                ["fx"] = new JArray(FxIds(repoRoot)),
            }.ToString(Formatting.Indented);
        }

        /// <summary>Mã ngoại hình từ tên file <c>Assets/Ctxd/Sample/Visuals/unit_&lt;id&gt;.asset</c> —
        /// trả về đúng phần <c>&lt;id&gt;</c>, tức đúng chuỗi người dùng gõ vào trường VisualId.
        /// <para><b>null = KHÔNG thấy kho art</b>, chứ không phải "kho rỗng" — đây là thứ
        /// <see cref="ValidateJson"/> cần để biết có nên kiểm VisualId hay không.</para></summary>
        public static List<string> VisualIds(string repoRoot)
        {
            if (string.IsNullOrWhiteSpace(repoRoot)) return null;
            string dir = Path.Combine(repoRoot, "Assets", "Ctxd", "Sample", "Visuals");
            if (!Directory.Exists(dir)) return null;

            var ids = new List<string>();
            foreach (var f in Directory.GetFiles(dir, "unit_*.asset"))
            {
                // Lọc lại đuôi: mỗi .asset có một .asset.meta nằm cạnh, và lối khớp tên của Windows
                // (tên 8.3) thỉnh thoảng cho cả file .meta lọt qua "*.asset".
                if (!string.Equals(Path.GetExtension(f), ".asset", StringComparison.OrdinalIgnoreCase)) continue;
                ids.Add(Path.GetFileNameWithoutExtension(f).Substring("unit_".Length));
            }
            // Sắp theo Ordinal: mã hình không hứa là số ("2", "1001", nhưng cũng có thể là chữ), nên
            // sắp kiểu số là hứa hão. Cần nhất chỉ là TẤT ĐỊNH — danh sách đổi thứ tự mỗi lần tải lại
            // trang thì người dùng không bao giờ nhớ nổi mã mình vừa chọn nằm ở đâu.
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>Đường dẫn FX (tương đối trong <c>Assets/Ctxd/Generated/FX/</c>, dấu gạch xuôi, bỏ đuôi
        /// <c>.prefab</c>) — đúng chuỗi được khai trong config. Thiếu thư mục → danh sách rỗng.</summary>
        private static List<string> FxIds(string repoRoot)
        {
            var ids = new List<string>();
            if (string.IsNullOrWhiteSpace(repoRoot)) return ids;
            string dir = Path.Combine(repoRoot, "Assets", "Ctxd", "Generated", "FX");
            if (!Directory.Exists(dir)) return ids;

            string goc = Path.GetFullPath(dir);
            if (!goc.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                goc += Path.DirectorySeparatorChar;

            foreach (var f in Directory.GetFiles(dir, "*.prefab", SearchOption.AllDirectories))
            {
                if (!string.Equals(Path.GetExtension(f), ".prefab", StringComparison.OrdinalIgnoreCase)) continue;
                string that = Path.GetFullPath(f);
                if (!that.StartsWith(goc, StringComparison.OrdinalIgnoreCase)) continue;
                string tuongDoi = that.Substring(goc.Length);
                tuongDoi = tuongDoi.Substring(0, tuongDoi.Length - ".prefab".Length);
                // Gạch XUÔI kể cả trên Windows: chuỗi này đi thẳng vào file config, mà config phải giống
                // nhau trên mọi máy — gạch ngược lọt vào JSON còn phải escape thành "\\" nữa.
                ids.Add(tuongDoi.Replace(Path.DirectorySeparatorChar, '/').Replace('\\', '/'));
            }
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        private static bool Trung(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
