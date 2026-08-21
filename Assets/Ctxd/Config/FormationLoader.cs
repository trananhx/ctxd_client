// VÌ SAO file namespace `Ctxd.Server` lại NẰM Ở `Assets/Ctxd/Config/`:
// Unity chỉ biên dịch mã trong `Assets/`, nên thư mục `Server/` là vùng mù với Editor. Mà cửa sổ
// sửa đội hình trong Editor BẮT BUỘC dùng `FormationLoader.ToJson` để ghi đúng định dạng "mỗi ô
// một dòng" mà người dùng đọc/sửa tay. Chép ra bản thứ hai là chắc chắn lệch, nên dời hẳn bản
// DUY NHẤT vào đây. Namespace giữ nguyên `Ctxd.Server` (thư mục ≠ namespace trong C#) để ~15 nơi
// gọi (Program.cs, ScenarioLoader.cs, các file test) không phải sửa một dòng nào.
// File này THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if` — nên cả ba đường
// biên dịch đều nuốt được: Server/CtxdServer.csproj và test csproj glob `Assets/Ctxd/Config/**`,
// còn Unity thì biên dịch mọi thứ dưới `Assets/`.
// Ai dùng: Server (nạp thư viện đội hình mỗi trận + lệnh `genformations`), bộ test C# thuần,
// và cửa sổ Workbench trong Editor.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ctxd.Server
{
    /// <summary>Một ô trong formations.json. Tên trường = tên khoá JSON (PascalCase), theo đúng lối các DTO khác.
    /// <para>Trường "0/false = mặc định" gắn DefaultValueHandling theo TỪNG TRƯỜNG để không ghi ra khi còn mặc định:
    /// file này người dùng ĐỌC VÀ SỬA TAY, mà `"Scale": 0.0` trông y như dữ liệu hỏng với người không biết quy ước.
    /// Theo TỪNG TRƯỜNG chứ TUYỆT ĐỐI không đụng settings toàn cục của Wire (bài học FxPhase). X/Y/Row vẫn luôn
    /// được ghi: ô đặt đúng gốc {X:0,Y:0,Row:0} là hợp lệ, giấu đi thì người đọc không còn thấy ô đâu nữa.</para></summary>
    public sealed class FormationCellDto
    {
        public float X, Y;
        public float? EX, EY;
        public int Row;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public bool Neo;
        public string Troop;
        public string VisualId;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public float Scale;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int SpriteCols, SpriteRows;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public float Weight;

        public FormationCell ToCell(string formationId, List<string> warnings)
        {
            TroopType? troop = null;
            if (!string.IsNullOrEmpty(Troop))
            {
                if (Enum.TryParse<TroopType>(Troop, true, out var t)) troop = t;
                else warnings?.Add($"đội hình '{formationId}': binh chủng '{Troop}' không hợp lệ — dùng binh chủng của tướng.");
            }
            return new FormationCell
            {
                X = X, Y = Y, Ex = EX, Ey = EY, Row = Row, Neo = Neo,
                Troop = troop, VisualId = VisualId, Scale = Scale,
                SpriteCols = SpriteCols, SpriteRows = SpriteRows, Weight = Weight,
            };
        }
    }

    public sealed class FormationDto
    {
        public string Id, Name, Desc;
        /// <summary>Mặc định 1.0 = không thưởng → không ghi ra file khi còn 1.0 (xem ghi chú ở FormationCellDto).</summary>
        [DefaultValue(1.0)] [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public double NormalAtkMult = 1, NormalDefMult = 1, TacticAtkMult = 1, TacticDefMult = 1;
        public List<string> FavouredTroops;
        public List<FormationCellDto> Cells = new List<FormationCellDto>();

        public FormationSpec ToSpec(List<string> warnings)
        {
            var spec = new FormationSpec
            {
                Id = Id, Name = string.IsNullOrEmpty(Name) ? Id : Name, Desc = Desc,
                NormalAtkMult = (float)NormalAtkMult, NormalDefMult = (float)NormalDefMult,
                TacticAtkMult = (float)TacticAtkMult, TacticDefMult = (float)TacticDefMult,
            };
            if (FavouredTroops != null)
            {
                spec.FavouredTroops = new List<TroopType>();
                foreach (var s in FavouredTroops)
                    if (Enum.TryParse<TroopType>(s, true, out var t)) spec.FavouredTroops.Add(t);
                    else warnings?.Add($"đội hình '{Id}': FavouredTroops có '{s}' không hợp lệ — bỏ qua.");
            }
            if (Cells != null)
                foreach (var c in Cells) if (c != null) spec.Cells.Add(c.ToCell(Id, warnings));
            return spec;
        }
    }

    public sealed class FormationLibraryDto
    {
        public List<FormationDto> Formations = new List<FormationDto>();
    }

    /// <summary>Đọc thư viện đội hình từ data/formations.json. KHÔNG cache — sửa file xong,
    /// trận SAU là ăn ngay, không phải khởi động lại server.</summary>
    public static class FormationLoader
    {
        public const string FileName = "formations.json";

        /// <summary>Thiếu file → thư viện rỗng (mọi tướng đi đường cũ). Không bao giờ ném lỗi.</summary>
        public static FormationLibrary Load(string dir, List<string> warnings = null)
        {
            var lib = new FormationLibrary();
            if (string.IsNullOrEmpty(dir)) return lib;
            string path = Path.Combine(dir, FileName);
            if (!File.Exists(path)) return lib;

            FormationLibraryDto dto;
            try { dto = Wire.Deserialize<FormationLibraryDto>(File.ReadAllText(path)); }
            catch (Exception e)
            {
                Console.WriteLine($"[server] '{path}' hỏng — bỏ qua thư viện đội hình: {e.Message}");
                return lib;
            }
            if (dto?.Formations == null) return lib;
            // warnings đi tiếp vào Add: thiếu Id / trùng Id cũng phải kêu, không chỉ mỗi enum gõ sai.
            foreach (var f in dto.Formations) if (f != null) lib.Add(f.ToSpec(warnings), warnings);
            Console.WriteLine($"[server] nạp {lib.Count} đội hình từ '{path}'.");
            return lib;
        }

        /// <summary>Serializer CỤC BỘ cho việc ghi file cấu hình. Không dùng Wire vì Wire là định dạng MÁY
        /// (một dòng, tối giản) — và tuyệt đối không được sửa settings toàn cục của Wire chỉ để đẹp file này.</summary>
        private static readonly JsonSerializer HumanSerializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
        });

        /// <summary>
        /// Kết xuất thư viện thành JSON CHO NGƯỜI ĐỌC VÀ SỬA TAY: mỗi ô đúng MỘT dòng, chỉ khai trường có nghĩa.
        /// <para>Chủ dự án sẽ sửa file này trực tiếp (hoặc qua tool) và bàn giao cho người khác config, nên định dạng
        /// là một phần của tính năng — đừng thay bằng SerializeObject(Formatting.Indented): nó nở mỗi ô thành 14 dòng
        /// toàn `null`/`0.0` và nghiền nát đội hình người dùng đã viết tay gọn gàng.</para>
        /// </summary>
        public static string ToJson(FormationLibraryDto dto)
        {
            // Lọc null TRƯỚC khi vào vòng lặp: bỏ qua giữa chừng sẽ để lại dấu phẩy thừa → file JSON hỏng.
            var forms = new List<FormationDto>();
            if (dto?.Formations != null)
                foreach (var f in dto.Formations) if (f != null) forms.Add(f);

            var sb = new StringBuilder();
            sb.Append("{\n  \"Formations\": [\n");
            for (int i = 0; i < forms.Count; i++)
            {
                var obj = JObject.FromObject(forms[i], HumanSerializer);
                var cells = obj["Cells"] as JArray;
                obj.Remove("Cells");                       // phần đầu xuống dòng từng trường, ô thì gom một dòng

                sb.Append("    {\n");
                foreach (var p in obj.Properties())
                    sb.Append("      \"").Append(p.Name).Append("\": ").Append(p.Value.ToString(Formatting.None)).Append(",\n");
                sb.Append("      \"Cells\": [\n");
                for (int c = 0; cells != null && c < cells.Count; c++)
                {
                    sb.Append("        ").Append(OneLine(cells[c] as JObject));
                    if (c < cells.Count - 1) sb.Append(',');
                    sb.Append('\n');
                }
                sb.Append("      ]\n    }");
                sb.Append(i < forms.Count - 1 ? "," : "").Append('\n');
            }
            sb.Append("  ]\n}\n");                          // newline cuối file
            return sb.ToString();
        }

        /// <summary>Một ô → một dòng `{ "X": -1.0, "Y": 0.0, "Row": 0 }` (JToken.ToString lo phần escape).</summary>
        private static string OneLine(JObject cell)
        {
            if (cell == null) return "{ }";
            var parts = new List<string>();
            foreach (var p in cell.Properties()) parts.Add($"\"{p.Name}\": {p.Value.ToString(Formatting.None)}");
            return "{ " + string.Join(", ", parts) + " }";
        }
    }

    /// <summary>
    /// Sinh 4 đội hình chuẩn (hàng ngang / cánh cung / cánh trái / cánh phải). Công thức gốc chép từ
    /// nhánh render enum RowShape cũ của BattleSideField (enum đã bỏ 2026-08-20 — các preset này
    /// chính là nguồn sự thật DUY NHẤT còn lại của mấy con số 0.55 / 2.4 / 0.8).
    /// </summary>
    public static class FormationPresets
    {
        public const float DefaultBowDepth = 0.55f;
        public const float DefaultWingOffset = 2.4f;

        public static List<FormationDto> All(int rows, int groupsPerRow)
            => new List<FormationDto>
            {
                Build("hangngang", rows, groupsPerRow),
                Build("canhcung",  rows, groupsPerRow),
                Build("canhtrai",  rows, groupsPerRow),
                Build("canhphai",  rows, groupsPerRow),
            };

        public static FormationDto Build(string id, int rows, int groupsPerRow,
                                         float bowDepth = DefaultBowDepth, float wingOffset = DefaultWingOffset)
        {
            rows = Math.Max(1, rows);
            groupsPerRow = Math.Max(1, groupsPerRow);
            var dto = new FormationDto { Id = id, Name = NameOf(id), Desc = DescOf(id) };
            bool wing = id == "canhtrai" || id == "canhphai";
            float side = id == "canhtrai" ? -wingOffset : wingOffset;
            int rowCount = wing ? 1 : rows;          // cánh là MỘT cột bên hông, không nhiều hàng

            for (int r = 0; r < rowCount; r++)
                for (int gi = 0; gi < groupsPerRow; gi++)
                {
                    var cell = new FormationCellDto { Row = r };
                    if (wing)
                    {
                        // BattleSideField: target = groupAxis*(sideSign*wingOffset) + rowAxis*(gi*0.8)
                        cell.Neo = true;
                        cell.X = side;
                        cell.Y = gi * 0.8f;
                    }
                    else
                    {
                        // BattleSideField: target = rowAxis*rowSlot + groupAxis*(gi - (n-1)/2)
                        cell.X = gi - (groupsPerRow - 1) * 0.5f;
                        cell.Y = 0f;
                        if (id == "canhcung" && groupsPerRow > 1 && bowDepth > 0f)
                        {
                            // chỉ hàng ĐANG giao tranh mới cong → nằm ở EX/EY
                            float mid = (groupsPerRow - 1) * 0.5f;
                            float t = (gi - mid) / Math.Max(1f, mid);
                            cell.EX = Zero(cell.X);
                            cell.EY = Zero(-(bowDepth * (1f - t * t)));
                        }
                    }
                    dto.Cells.Add(cell);
                }
            return dto;
        }

        /// <summary>Gộp preset với thư viện sẵn có: preset THẮNG theo Id (đó chính là mục đích của lệnh sinh),
        /// mọi đội hình Id khác của người dùng được GIỮ NGUYÊN và xếp sau.
        /// <para><paramref name="overwritten"/> = id bản cũ bị preset đè (dữ liệu người dùng MẤT ở đó),
        /// <paramref name="kept"/> = id của người dùng được giữ. Nơi gọi phải in cả hai ra — đè thì được,
        /// nhưng đè trong IM LẶNG thì designer chỉnh xong bị xoá mà không hay biết.</para>
        /// So Id không phân biệt hoa thường, khớp với cách FormationLibrary tra Id.</summary>
        public static List<FormationDto> MergePresets(List<FormationDto> presets, List<FormationDto> existing,
                                                      out List<string> overwritten, out List<string> kept)
        {
            var result = new List<FormationDto>();
            overwritten = new List<string>();
            kept = new List<string>();

            if (presets != null)
                foreach (var p in presets) if (p != null) result.Add(p);

            if (existing != null)
                foreach (var f in existing)
                {
                    if (f == null) continue;
                    bool clash = result.Exists(x => string.Equals(x.Id, f.Id, StringComparison.OrdinalIgnoreCase));
                    if (clash) overwritten.Add(f.Id);
                    else { result.Add(f); kept.Add(f.Id); }
                }
            return result;
        }

        /// <summary>Xoá dấu âm của số 0 (-0.0 là số 0 hợp lệ theo IEEE754 nhưng trông như dữ liệu hỏng trong file
        /// người dùng đọc). KHÔNG đụng công thức: mọi giá trị khác 0 giữ nguyên từng bit.</summary>
        static float Zero(float v) => v == 0f ? 0f : v;

        static string NameOf(string id)
        {
            switch (id)
            {
                case "hangngang": return "Hàng Ngang";
                case "canhcung":  return "Cánh Cung";
                case "canhtrai":  return "Cánh Trái";
                case "canhphai":  return "Cánh Phải";
                default:          return id;
            }
        }

        static string DescOf(string id)
        {
            switch (id)
            {
                case "hangngang": return "Dàn thẳng, trải đều quanh trục giữa.";
                case "canhcung":  return "Thế chờ dàn thẳng; giáp lá cà thì tâm hàng nhô lên thành cung.";
                case "canhtrai":  return "Cột quân neo bên hông TRÁI, luôn giao tranh.";
                case "canhphai":  return "Cột quân neo bên hông PHẢI, luôn giao tranh.";
                default:          return "";
            }
        }
    }
}
