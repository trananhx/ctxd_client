// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Phần gom danh sách nằm ở đây
// (chứ không trong `OnGUI`) vì đúng một lý do: `dotnet test` phải khoá được nó. Một ô "chọn từ danh
// sách" mà danh sách gom sai thì người dùng KHÔNG hề biết — họ chỉ thấy cái tên mình cần không có
// trong danh sách, rồi gõ tay ra một giá trị khác.
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Kho ỨNG VIÊN cho các ô nhập kiểu "chọn từ danh sách": mã ngoại hình (<see cref="FieldKind.ArtId"/>)
    /// và Id của thứ mà một trường đang trỏ tới (<see cref="FieldKind.Ref"/>).
    /// <para><b>Vì sao hai thứ đó chung một lớp:</b> chúng khác nhau về nguồn (một bên là file art
    /// trong <c>Assets/</c>, một bên là Id trong <c>Server/data/*.json</c>) nhưng giống hệt nhau về
    /// mục đích — trả lời câu "ô này được phép chọn những gì". Bộ vẽ ô nhập chỉ cần một chỗ để hỏi.</para>
    /// <para><b>Rỗng KHÔNG có nghĩa là "không có ứng viên nào hợp lệ".</b> Nó nghĩa là "chưa gom
    /// được" — kho art dời chỗ, thư mục dữ liệu chưa dò ra. Bộ vẽ phải rơi về Ô GÕ TAY chứ tuyệt đối
    /// không khoá người dùng lại trong một danh sách trống; đúng quy ước
    /// <see cref="ValidationInput.KnownVisualIds"/> = null của bộ soát lỗi.</para>
    /// </summary>
    public sealed class ArtCatalog
    {
        /// <summary>Kho TRỐNG — mọi ô "chọn từ danh sách" rơi về ô gõ tay. Dùng khi chưa dò ra dữ liệu.</summary>
        public static readonly ArtCatalog Rong = new ArtCatalog();

        readonly List<string> _art = new List<string>();
        readonly Dictionary<string, List<string>> _id =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Mã hình lính có thật trong kho art, đã sắp thứ tự.</summary>
        public IReadOnlyList<string> MaNgoaiHinh => _art;

        /// <summary>Id đang có của một loại ("formation", "general", "tactic", "stage"), đã sắp thứ
        /// tự. Danh sách RỖNG = chưa gom được loại đó, xem ghi chú ở đầu lớp.</summary>
        public IReadOnlyList<string> IdCua(string loai)
        {
            List<string> ra;
            if (string.IsNullOrEmpty(loai) || !_id.TryGetValue(loai, out ra)) return EmptyList;
            return ra;
        }

        static readonly List<string> EmptyList = new List<string>();

        /// <summary>
        /// Ứng viên của MỘT trường, theo <see cref="FieldSpec.Kind"/>:
        /// <c>Enum</c> lấy thẳng <see cref="FieldSpec.Allowed"/> (bảng mô tả là nguồn duy nhất),
        /// <c>ArtId</c> lấy kho art, <c>Ref</c> tra theo <see cref="FieldSpec.RefTarget"/>.
        /// Kiểu khác trả về danh sách rỗng — nơi gọi vẽ ô gõ tay.
        /// </summary>
        public IReadOnlyList<string> UngVien(FieldSpec f)
        {
            if (f == null) return EmptyList;
            switch (f.Kind)
            {
                case FieldKind.Enum:  return f.Allowed ?? (IReadOnlyList<string>)EmptyList;
                case FieldKind.ArtId: return _art;
                case FieldKind.Ref:   return IdCua(f.RefTarget);
                // List/Map chứa tên enum thì phần tử/khoá cũng chọn từ Allowed.
                case FieldKind.List:
                case FieldKind.Map:   return f.Allowed ?? (IReadOnlyList<string>)EmptyList;
                default:              return EmptyList;
            }
        }

        // ── Dựng kho ─────────────────────────────────────────────────────────────

        public ArtCatalog ThemMaNgoaiHinh(IEnumerable<string> ma)
        {
            Gop(_art, ma);
            return this;
        }

        public ArtCatalog ThemId(string loai, IEnumerable<string> ids)
        {
            if (string.IsNullOrEmpty(loai)) return this;
            List<string> ra;
            if (!_id.TryGetValue(loai, out ra)) { ra = new List<string>(); _id[loai] = ra; }
            Gop(ra, ids);
            return this;
        }

        /// <summary>Gộp vào danh sách đã có: bỏ rỗng, bỏ trùng (không phân biệt hoa thường), sắp thứ
        /// tự. Sắp xếp là bắt buộc chứ không phải cho đẹp — danh sách nhảy thứ tự giữa hai lần mở
        /// cửa sổ thì người dùng bấm nhầm mục ngay bên cạnh mục mình định bấm.</summary>
        static void Gop(List<string> dich, IEnumerable<string> them)
        {
            if (them == null) return;
            var da = new HashSet<string>(dich, StringComparer.OrdinalIgnoreCase);
            foreach (var s in them)
            {
                if (string.IsNullOrWhiteSpace(s)) continue;
                string t = s.Trim();
                if (da.Add(t)) dich.Add(t);
            }
            dich.Sort(StringComparer.OrdinalIgnoreCase);
        }

        // ── Gom từ thư mục dữ liệu ───────────────────────────────────────────────

        /// <summary>
        /// Gom mọi Id có thật trong thư mục dữ liệu. Đọc qua <see cref="ConfigDocStore.DocMoiFileJson"/>
        /// nên tab Editor không phải tự chạm đĩa, và file hỏng không làm sập việc gom.
        /// <para><paramref name="maNgoaiHinh"/> đến từ phía Unity (thư mục art nằm trong
        /// <c>Assets/</c>, lớp thuần C# này không có quyền biết nó ở đâu); <c>null</c> = không có
        /// kho art.</para>
        /// </summary>
        public static ArtCatalog Doc(string dataDir, IEnumerable<string> maNgoaiHinh)
        {
            var kho = new ArtCatalog();
            kho.ThemMaNgoaiHinh(maNgoaiHinh);

            List<string> hong;
            var cacFile = ConfigDocStore.DocMoiFileJson(dataDir, out hong);
            return kho.GomTuCacFile(cacFile);
        }

        /// <summary>
        /// Mảng GỐC của từng file và loại nó chứa. Ba khoá này là container ở mức FILE nên không
        /// thuộc <see cref="TypeSpec"/> nào — <see cref="ConfigValidator"/> cũng khai thẳng đúng ba
        /// tên ấy, nên đây không phải nguồn sự thật thứ hai mà là cùng một sự thật.
        /// </summary>
        static readonly string[][] MangGoc =
        {
            new[] { "Formations", "formation" },
            new[] { "Generals",   "general" },
            new[] { "Stages",     "stage" },
        };

        /// <summary>Nhánh gom THUẦN dữ liệu, tách khỏi phần đọc đĩa để test đưa thẳng cây JSON vào.</summary>
        public ArtCatalog GomTuCacFile(Dictionary<string, JObject> cacFile)
        {
            if (cacFile == null) return this;

            var tenO = TenOLong();
            foreach (var cap in cacFile)
            {
                var goc = cap.Value;
                if (goc == null) continue;

                for (int i = 0; i < MangGoc.Length; i++)
                    ThemId(MangGoc[i][1], IdTrongMang(goc, MangGoc[i][0]));

                // Tướng và chiến pháp còn khai LỒNG ở khắp nơi: tướng trong Offense/Defense/
                // *Reserve/Deputy của file kịch bản, chiến pháp trong MainTactic/TacticVariants
                // của từng tướng. Phải quét cả cây, và quét theo bảng mô tả chứ không khai lại tên.
                var nhat = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                Quet(goc, tenO, nhat, 0);
                foreach (var c in nhat) ThemId(c.Key, c.Value);
            }
            return this;
        }

        static IEnumerable<string> IdTrongMang(JObject goc, string khoa)
        {
            var arr = TimKhoa(goc, khoa) as JArray;
            if (arr == null) yield break;
            for (int i = 0; i < arr.Count; i++)
            {
                var o = arr[i] as JObject;
                if (o == null) continue;
                string id = ChuoiCua(o, "Id");
                if (!string.IsNullOrEmpty(id)) yield return id;
            }
        }

        /// <summary>
        /// TÊN TRƯỜNG lồng → LOẠI nó chứa, đọc thẳng từ bảng mô tả (mọi trường
        /// <c>Kind = Nested</c>). Khai thêm một ô chiến pháp thứ ba, hay một danh sách tướng dự bị
        /// thứ ba, là chỗ này tự biết — không phải sửa một dòng nào ở đây.
        /// </summary>
        static Dictionary<string, string> TenOLong()
        {
            var ra = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var spec in ConfigSchema.All)
            {
                if (spec == null) continue;
                for (int i = 0; i < spec.Fields.Count; i++)
                {
                    var f = spec.Fields[i];
                    if (f != null && f.Kind == FieldKind.Nested && !string.IsNullOrEmpty(f.RefTarget))
                        ra[f.Name] = f.RefTarget;
                }
            }
            return ra;
        }

        /// <summary>Đi khắp cây JSON nhặt Id ở những ô lồng.
        /// <para><paramref name="sau"/> chặn ở 12 tầng: file cấu hình của dự án sâu nhất khoảng 4
        /// tầng, nên 12 là rộng rãi — nhưng một file gõ tay lồng vào nhau vài nghìn tầng thì không
        /// được phép làm sập cửa sổ Editor.</para></summary>
        static void Quet(JToken t, Dictionary<string, string> tenO, Dictionary<string, List<string>> ra, int sau)
        {
            if (t == null || sau > 12) return;

            var o = t as JObject;
            if (o != null)
            {
                foreach (var p in o.Properties())
                {
                    string loai;
                    if (tenO.TryGetValue(p.Name, out loai)) NhatId(p.Value, loai, ra);
                    Quet(p.Value, tenO, ra, sau + 1);
                }
                return;
            }

            var arr = t as JArray;
            if (arr == null) return;
            for (int i = 0; i < arr.Count; i++) Quet(arr[i], tenO, ra, sau + 1);
        }

        /// <summary>Ô lồng có thể là MỘT đối tượng (MainTactic, Deputy) hoặc một DÃY (TacticVariants,
        /// Offense). Loại nào không có Id (bước rule chẳng hạn) thì tự khắc không nhặt được gì.</summary>
        static void NhatId(JToken v, string loai, Dictionary<string, List<string>> ra)
        {
            var o = v as JObject;
            if (o != null)
            {
                string id = ChuoiCua(o, "Id");
                if (string.IsNullOrEmpty(id)) return;
                List<string> ds;
                if (!ra.TryGetValue(loai, out ds)) { ds = new List<string>(); ra[loai] = ds; }
                ds.Add(id);
                return;
            }
            var arr = v as JArray;
            if (arr == null) return;
            for (int i = 0; i < arr.Count; i++) NhatId(arr[i], loai, ra);
        }

        // ── Mấy hàm vặt ──────────────────────────────────────────────────────────

        /// <summary>Tra khoá KHÔNG phân biệt hoa thường, đúng cách Newtonsoft nạp vào DTO — người ta
        /// gõ <c>"generals"</c> thường thì game vẫn nạp được, nên công cụ cũng phải thấy.</summary>
        internal static JToken TimKhoa(JObject o, string ten)
        {
            if (o == null || string.IsNullOrEmpty(ten)) return null;
            JToken v;
            if (o.TryGetValue(ten, StringComparison.OrdinalIgnoreCase, out v)) return v;
            return null;
        }

        internal static string ChuoiCua(JObject o, string ten)
        {
            var v = TimKhoa(o, ten) as JValue;
            return v == null || v.Value == null ? null : v.ToString();
        }
    }
}
