// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Phần "mã hình này đang được
// dùng ở đâu" nằm ở đây (chứ không trong `OnGUI`) vì đúng một lý do: người dùng sắp dựa vào con số
// đó để bấm gán đè lên dữ liệu thật. Đếm sót một chỗ thì họ tưởng mã cũ không còn ai dùng.
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Tra cứu và GÁN mã ngoại hình (<see cref="FieldKind.ArtId"/>) — phần logic của tab FX.
    /// <para><b>Không khai lại tên trường nào.</b> "VisualId", "LowHpVisualId",
    /// "LastRowMiddleVisualId" không được gõ vào file này: chúng lấy từ bảng mô tả (mọi trường có
    /// <see cref="FieldKind.ArtId"/>). Khai thêm một ô mã hình thứ tư vào bảng là cả tab FX tự biết —
    /// vừa tra được, vừa gán được, không phải sửa một dòng nào ở đây.</para>
    /// <para>Cùng lối với <see cref="FormationLibraryEdit.TimNoiDungDoiHinh"/>: quét JSON THÔ chứ
    /// không qua DTO, vì mỗi <c>stage_*.json</c> cũng khai tướng và những file đó không có lớp DTO
    /// nào ở phía Editor. Quét thô còn bắt được cả chỗ lồng sâu (<c>Deputy</c> của một tướng, ô của
    /// một đội hình) mà không phải kể tên từng đường.</para>
    /// </summary>
    public static class FxEditModel
    {
        /// <summary>Chặn độ sâu khi đi khắp cây JSON: file cấu hình của dự án sâu nhất khoảng 4 tầng,
        /// nên 12 là rộng rãi — nhưng một file gõ tay lồng vào nhau vài nghìn tầng thì không được phép
        /// làm sập cửa sổ Editor. Cùng ngưỡng với <see cref="ArtCatalog"/>.</summary>
        const int SauToiDa = 12;

        /// <summary>Chỗ đứng của một cái gì đó nằm ngay ở GỐC file.</summary>
        const string ODayLaGoc = "(gốc)";

        // ── Trường nào là "mã hình" ──────────────────────────────────────────────

        /// <summary>Mọi trường kiểu mã hình trong bảng mô tả, KHÔNG trùng tên, đã sắp thứ tự. Đây là
        /// bộ khoá mà <see cref="TimNoiDung"/> đi tìm.</summary>
        public static List<string> TenTruongMaHinh()
        {
            var ra = new List<string>();
            var da = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var spec in ConfigSchema.All)
            {
                if (spec == null) continue;
                for (int i = 0; i < spec.Fields.Count; i++)
                {
                    var f = spec.Fields[i];
                    if (f == null || f.Kind != FieldKind.ArtId || string.IsNullOrEmpty(f.Name)) continue;
                    if (da.Add(f.Name)) ra.Add(f.Name);
                }
            }
            ra.Sort(StringComparer.OrdinalIgnoreCase);
            return ra;
        }

        /// <summary>Các ô mã hình của MỘT loại ("general", "cell"), theo đúng thứ tự khai trong bảng —
        /// thứ tự ấy là thứ tự người viết bảng sắp cho dễ đọc, không phải ngẫu nhiên. Danh sách RỖNG
        /// khi loại đó không có ô mã hình nào.</summary>
        public static List<FieldSpec> TruongMaHinhCua(string loai)
        {
            var ra = new List<FieldSpec>();
            var spec = ConfigSchema.Get(loai);
            if (spec == null) return ra;
            for (int i = 0; i < spec.Fields.Count; i++)
                if (spec.Fields[i] != null && spec.Fields[i].Kind == FieldKind.ArtId) ra.Add(spec.Fields[i]);
            return ra;
        }

        // ── Mã này đang được dùng ở đâu ──────────────────────────────────────────

        /// <summary>
        /// Mọi chỗ đang dùng mã hình <paramref name="ma"/>, dạng <c>"file:đường dẫn"</c> — vd
        /// <c>roster.json:Generals[0](guanyu).VisualId</c>.
        /// <para>Thứ tự ỔN ĐỊNH: file sắp theo tên, trong một file thì theo thứ tự khai. Danh sách này
        /// đi thẳng lên màn hình, nhảy lung tung giữa hai lần bấm là mất tin cậy.</para>
        /// </summary>
        public static List<string> TimNoiDung(Dictionary<string, JObject> cacFile, string ma)
        {
            var ra = new List<string>();
            if (cacFile == null || string.IsNullOrEmpty(ma)) return ra;

            var khoa = TenTruongMaHinh();
            var ten = new List<string>(cacFile.Keys);
            ten.Sort(StringComparer.Ordinal);
            foreach (var f in ten)
            {
                JObject goc;
                if (!cacFile.TryGetValue(f, out goc) || goc == null) continue;
                Quet(goc, "", khoa, ma, f, ra, 0);
            }
            return ra;
        }

        /// <summary>Đếm số chỗ dùng của MỖI mã trong một lần quét — danh sách bên trái của tab FX cần
        /// con số ấy cho cả kho, mà gọi <see cref="TimNoiDung"/> từng mã là quét lại cả thư mục từng
        /// lần.</summary>
        public static Dictionary<string, int> DemNoiDung(Dictionary<string, JObject> cacFile)
        {
            var ra = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (cacFile == null) return ra;

            var khoa = TenTruongMaHinh();
            foreach (var cap in cacFile)
            {
                if (cap.Value == null) continue;
                Dem(cap.Value, khoa, ra, 0);
            }
            return ra;
        }

        /// <summary>Mã ĐANG ĐƯỢC DÙNG trong dữ liệu mà KHÔNG có trong kho art, đã sắp thứ tự.
        /// <para>Bộ soát lỗi cũng kêu từng chỗ một; ở đây gom lại thành danh sách MÃ để tab FX chào
        /// thẳng chúng bên cạnh kho — nếu không thì một mã gõ sai không hiện ra ở đâu trong tab này,
        /// và người dùng đinh ninh mọi mã trong file đều có hình thật.</para>
        /// <para><paramref name="kho"/> = null nghĩa là CHƯA GOM ĐƯỢC kho art (đúng quy ước
        /// <see cref="ValidationInput.KnownVisualIds"/>) → trả về danh sách rỗng, không vu cho ai.</para></summary>
        public static List<string> MaLaDangDung(Dictionary<string, JObject> cacFile, HashSet<string> kho)
        {
            var ra = new List<string>();
            if (kho == null) return ra;
            foreach (var cap in DemNoiDung(cacFile))
                if (!kho.Contains(cap.Key)) ra.Add(cap.Key);
            ra.Sort(StringComparer.OrdinalIgnoreCase);
            return ra;
        }

        // ── Gán ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// Gán một mã hình vào một ô mã hình của một đối tượng. <paramref name="ma"/> rỗng = XOÁ khoá
        /// (đúng quy ước "bỏ trống = dùng mặc định" của cả bộ config, xem <see cref="FieldEditModel"/>).
        /// <para>Trả về <c>true</c> khi ĐÃ đổi giá trị. <c>false</c> kèm <paramref name="loi"/> khác ""
        /// là TỪ CHỐI; <c>false</c> kèm <paramref name="loi"/> rỗng nghĩa là giá trị vốn đã đúng như
        /// vậy — nơi gọi đừng bật cờ "chưa lưu" cho một lần bấm không đổi gì, vì cái chấm "● chưa lưu"
        /// mà sáng vô cớ thì người dùng quen mắt và bỏ qua cả lần báo thật.</para>
        /// </summary>
        public static bool Gan(JObject obj, FieldSpec f, string ma, out string loi)
        {
            if (obj == null)
            {
                loi = "chưa chọn chỗ nào để gán mã hình.";
                return false;
            }
            if (f == null || f.Kind != FieldKind.ArtId)
            {
                loi = $"'{(f == null ? "(không rõ)" : f.Name)}' không phải một ô mã hình — bảng mô tả mới "
                    + "là chỗ nói trường nào nhận mã hình, và ở đây chỉ hỏi lại nó.";
                return false;
            }
            loi = "";
            return FieldEditModel.DatChu(obj, f, ma);
        }

        // ── Quét cây JSON ────────────────────────────────────────────────────────

        static void Quet(JToken t, string duong, List<string> khoa, string ma, string file,
                         List<string> ra, int sau)
        {
            if (t == null || sau > SauToiDa) return;

            var o = t as JObject;
            if (o != null)
            {
                foreach (var p in o.Properties())
                {
                    if (LaKhoaMaHinh(khoa, p.Name))
                    {
                        var v = p.Value as JValue;
                        // So không phân biệt hoa thường ở CẢ HAI vế: bộ soát lỗi tra kho art kiểu đó,
                        // nên ô nhập và bộ đếm phải hiểu giống hệt nó.
                        if (v != null && v.Value != null && Trung(v.ToString(), ma))
                            ra.Add(file + ":" + Noi(duong, p.Name));
                        continue;                       // giá trị là chuỗi, không có gì để đi tiếp
                    }
                    Quet(p.Value, KemId(Noi(duong, p.Name), p.Value), khoa, ma, file, ra, sau + 1);
                }
                return;
            }

            var arr = t as JArray;
            if (arr == null) return;                    // số / chuỗi / true-false: hết đường
            for (int i = 0; i < arr.Count; i++)
                Quet(arr[i], KemId(duong + "[" + i + "]", arr[i]), khoa, ma, file, ra, sau + 1);
        }

        static void Dem(JToken t, List<string> khoa, Dictionary<string, int> ra, int sau)
        {
            if (t == null || sau > SauToiDa) return;

            var o = t as JObject;
            if (o != null)
            {
                foreach (var p in o.Properties())
                {
                    if (LaKhoaMaHinh(khoa, p.Name))
                    {
                        var v = p.Value as JValue;
                        if (v != null && v.Value != null)
                        {
                            string s = v.ToString();
                            if (!string.IsNullOrWhiteSpace(s))
                            {
                                int n;
                                ra[s] = ra.TryGetValue(s, out n) ? n + 1 : 1;
                            }
                        }
                        continue;
                    }
                    Dem(p.Value, khoa, ra, sau + 1);
                }
                return;
            }

            var arr = t as JArray;
            if (arr == null) return;
            for (int i = 0; i < arr.Count; i++) Dem(arr[i], khoa, ra, sau + 1);
        }

        static bool LaKhoaMaHinh(List<string> khoa, string ten)
        {
            for (int i = 0; i < khoa.Count; i++)
                if (Trung(khoa[i], ten)) return true;
            return false;
        }

        /// <summary>Ghép Id của đối tượng vào đường dẫn — <c>Generals[0]</c> thành
        /// <c>Generals[0](guanyu)</c>. Người đọc nhận ra tướng của mình nhanh hơn hẳn so với việc đếm
        /// xem "phần tử thứ 7" là ai; cùng lối với đường dẫn của bộ soát lỗi.</summary>
        static string KemId(string duong, JToken t)
        {
            var o = t as JObject;
            if (o == null) return duong;
            foreach (var p in o.Properties())
                if (Trung(p.Name, "Id") && p.Value is JValue)
                {
                    string id = p.Value.ToString();
                    return string.IsNullOrEmpty(id) ? duong : duong + "(" + id + ")";
                }
            return duong;
        }

        static string Noi(string duong, string ten)
            => string.IsNullOrEmpty(duong) ? (string.IsNullOrEmpty(ten) ? ODayLaGoc : ten) : duong + "." + ten;

        static bool Trung(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
