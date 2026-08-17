// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Câu tóm tắt là LOGIC chứ không
// phải chuyện vẽ: nó đọc năm sáu trường, biết trường nào chỉ có nghĩa khi trường khác mang giá trị
// nào, và biết mặc định của từng chỗ. Viết nó trong `OnGUI` là vĩnh viễn không test được, mà một
// câu tóm tắt SAI còn tệ hơn không có câu nào — người dùng tin nó rồi khai ngược ý mình.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Tóm tắt MỘT DÒNG bằng tiếng Việt cho một đối tượng config, để hiện cạnh tiêu đề khối gập.
    /// <para><b>Vì sao phải có bảng chữ khai tay ở đây:</b> bảng mô tả giải thích từng giá trị enum
    /// bằng cả một đoạn văn (đúng việc của nó — nó là tài liệu bàn giao), nhưng khối gập chỉ có một
    /// dòng. Không có nguồn nào sẵn cho "cụm từ NGẮN của giá trị này", nên phải khai.</para>
    /// <para><b>Và vì khai tay nên phải có canary.</b> Thêm một giá trị vào <c>TargetScope</c> mà
    /// quên một dòng ở đây thì câu tóm tắt lặng lẽ in ra tên enum trần — đúng loại trôi đã cắn dự án
    /// một lần ở <c>TacticEffectKind.Fire</c>. Bộ test đối chiếu từng bảng dưới đây với
    /// <see cref="FieldSpec.Allowed"/> tương ứng, nên thiếu một dòng là ĐỎ.</para>
    /// </summary>
    public static class TomTat
    {
        // ── Mặc định của bảng mô tả, nhắc lại ở đây để câu tóm tắt nói đúng khi trường bỏ trống ──
        //
        //  Ba hằng này KHÔNG phải bản sao tự do: bộ test đối chiếu từng cái với `FieldSpec.Default`
        //  của đúng trường ấy, nên đổi mặc định trong bảng mà quên ở đây là ĐỎ.

        public const string ScopeMacDinh = "EnemyActive";
        public const string RowsMacDinh = "FrontRow";
        public const string ConditionMacDinh = "Always";
        public const string ActionMacDinh = "Damage";
        public const string DistMacDinh = "EvenByHp";

        // ── Bảng cụm từ ngắn ─────────────────────────────────────────────────────

        /// <summary>Chọn AI hứng bước này (<c>rulestep.Scope</c>).
        /// <para><c>AllySelf</c> cố ý ghi giống <c>AllyActive</c>: bảng mô tả nói rõ hai cái hiện
        /// CHẠY Y HỆT nhau, nên tóm tắt mà phân biệt chúng là hứa một điều không có thật.</para></summary>
        static readonly string[][] BangScope =
        {
            new[] { "EnemyActive", "tướng địch đang ra trận" },
            new[] { "EnemyAll",    "mọi tướng địch còn sống" },
            new[] { "AllySelf",    "tướng phe mình đang ra trận" },
            new[] { "AllyActive",  "tướng phe mình đang ra trận" },
            new[] { "AllyAll",     "mọi tướng phe mình còn sống" },
        };

        /// <summary>Chọn HÀNG nào (<c>rulestep.Rows</c>). Hai mục có chỗ <c>{0}</c> để nhét con số
        /// lấy từ <c>RowCount</c> / <c>RowIndex</c>.</summary>
        static readonly string[][] BangRows =
        {
            new[] { "FrontRow",   "hàng đầu" },
            new[] { "FrontNRows", "{0} hàng đầu" },
            new[] { "AllRows",    "tất cả các hàng" },
            new[] { "RowIndex",   "riêng hàng số {0}" },
        };

        /// <summary>Cổng chặn (<c>rulestep.Condition</c>). <c>{0}</c> là con số đi kèm.</summary>
        static readonly string[][] BangCondition =
        {
            new[] { "Always",             "luôn chạy" },
            new[] { "TargetHpBelowPct",   "chỉ khi mục tiêu còn dưới {0} quân" },
            new[] { "TargetHpAbovePct",   "chỉ khi mục tiêu còn trên {0} quân" },
            new[] { "ActorMoraleFull",    "chỉ khi mình đang đầy sĩ khí" },
            new[] { "TerrainIs",          "chỉ khi địa hình là {0}" },
            new[] { "TargetTroopPresent", "chỉ khi trong mục tiêu có {0}" },
            new[] { "Chance",             "ăn may {0} số lần" },
        };

        /// <summary>Việc bước này làm (<c>rulestep.Action</c>). <c>{0}</c> là con số đi kèm.</summary>
        static readonly string[][] BangAction =
        {
            new[] { "Damage",      "gây sát thương ×{0}" },
            new[] { "InstantKill", "xoá sổ nhóm ngay lập tức" },
            new[] { "SetToHpPct",  "ép quân còn lại về {0}" },
            new[] { "Confuse",     "gây hỗn loạn {0} hiệp" },
            new[] { "Pushback",    "thổi bay {0} quân" },
            new[] { "Heal",        "hồi quân ×{0}" },
            new[] { "Buff",        "tăng cường ×{0} (hiện chạy y hệt Heal)" },
        };

        /// <summary>Cách rải sát thương (<c>rulestep.Dist</c>).</summary>
        static readonly string[][] BangDist =
        {
            new[] { "EvenByHp",         "chia đều theo quân số" },
            new[] { "FocusFrontFirst",  "dồn hết vào nhóm đầu" },
        };

        /// <summary>Tên bảng → bảng, để bộ test duyệt hết mà không phải kê tay từng cái (kê tay là
        /// thêm bảng thứ sáu rồi quên khoá nó lại).</summary>
        public static IEnumerable<KeyValuePair<string, string[]>> CacBang()
        {
            yield return Cap("Scope", BangScope);
            yield return Cap("Rows", BangRows);
            yield return Cap("Condition", BangCondition);
            yield return Cap("Action", BangAction);
            yield return Cap("Dist", BangDist);
        }

        static KeyValuePair<string, string[]> Cap(string ten, string[][] bang)
        {
            var khoa = new string[bang.Length];
            for (int i = 0; i < bang.Length; i++) khoa[i] = bang[i][0];
            return new KeyValuePair<string, string[]>(ten, khoa);
        }

        /// <summary>Cụm từ ngắn của một giá trị enum trong một bảng. Giá trị LẠ trả về chính nó kèm
        /// dấu hỏi — không được giả vờ hiểu, vì người đọc sẽ tin.</summary>
        public static string Chu(string tenBang, string giaTri)
        {
            var bang = Bang(tenBang);
            if (bang == null || string.IsNullOrEmpty(giaTri)) return giaTri ?? "";
            for (int i = 0; i < bang.Length; i++)
                if (string.Equals(bang[i][0], giaTri, StringComparison.OrdinalIgnoreCase)) return bang[i][1];
            return giaTri + " (?)";
        }

        static string[][] Bang(string ten)
        {
            switch (ten)
            {
                case "Scope": return BangScope;
                case "Rows": return BangRows;
                case "Condition": return BangCondition;
                case "Action": return BangAction;
                case "Dist": return BangDist;
                default: return null;
            }
        }

        // ── Tóm tắt một dòng ─────────────────────────────────────────────────────

        /// <summary>
        /// Một dòng mô tả ngắn cho bất kỳ đối tượng nào, chọn theo bảng mô tả của nó:
        /// bước rule ra cả câu "chọn ai → điều kiện → làm gì", còn lại thì lấy tên hiển thị và Id.
        /// <c>""</c> khi không có gì đáng nói — nơi gọi bỏ trống chỗ đó chứ đừng vẽ dấu gạch.
        /// </summary>
        public static string Dong(TypeSpec spec, JObject o)
        {
            if (o == null) return "";
            if (spec != null && string.Equals(spec.Id, "rulestep", StringComparison.OrdinalIgnoreCase))
                return BuocRule(o);

            string ten = Chuoi(o, "DisplayName");
            if (string.IsNullOrEmpty(ten)) ten = Chuoi(o, "Name");
            string id = Chuoi(o, "Id");

            if (string.IsNullOrEmpty(ten)) return id ?? "";
            if (string.IsNullOrEmpty(id) || string.Equals(ten, id, StringComparison.Ordinal)) return ten;
            return ten + "  ·  " + id;
        }

        /// <summary>
        /// Câu tiếng Việt của MỘT BƯỚC RULE, ghép từ giá trị đang khai: <b>chọn ai → điều kiện →
        /// làm gì</b>. Đây là thứ biến một khối JSON bảy trường thành một dòng đọc được.
        /// <para>Cố ý chỉ nhắc tới trường nào THẬT SỰ có tác dụng ở nước đang chọn: <c>RowCount</c>
        /// chỉ có nghĩa khi <c>Rows = FrontNRows</c>, <c>CondTerrain</c> chỉ có nghĩa khi
        /// <c>Condition = TerrainIs</c>. In cả những trường đang bị bỏ qua là dạy người đọc tin vào
        /// một con số không ai dùng tới.</para>
        /// </summary>
        public static string BuocRule(JObject b)
        {
            if (b == null) return "";
            var s = new StringBuilder();

            // ── CHỌN AI ──
            s.Append("Nhắm ").Append(Chu("Scope", GiaTri(b, "Scope", ScopeMacDinh)));
            s.Append(" · ").Append(HangNao(b));

            var loc = DanhSachChuoi(b, "TroopFilter");
            if (loc.Count > 0) s.Append(" · chỉ ").Append(string.Join(", ", loc.ToArray()));

            long toiDa = Nguyen(b, "MaxGroups", 0);
            if (toiDa > 0) s.Append(" · tối đa ").Append(toiDa).Append(" nhóm");

            // ── ĐIỀU KIỆN ──
            s.Append(" → ").Append(DieuKien(b));

            // ── LÀM GÌ ──
            s.Append(" → ").Append(LamGi(b));
            return s.ToString();
        }

        static string HangNao(JObject b)
        {
            string che_do = GiaTri(b, "Rows", RowsMacDinh);
            string mau = Chu("Rows", che_do);
            if (mau.IndexOf("{0}", StringComparison.Ordinal) < 0) return mau;

            long n = Trung(che_do, "FrontNRows") ? Nguyen(b, "RowCount", 1) : Nguyen(b, "RowIndex", 0);
            return mau.Replace("{0}", n.ToString(CultureInfo.InvariantCulture));
        }

        static string DieuKien(JObject b)
        {
            string dk = GiaTri(b, "Condition", ConditionMacDinh);
            string mau = Chu("Condition", dk);
            if (mau.IndexOf("{0}", StringComparison.Ordinal) < 0) return mau;

            string doi;
            if (Trung(dk, "TerrainIs")) doi = GiaTri(b, "CondTerrain", "Plain");
            else if (Trung(dk, "TargetTroopPresent")) doi = GiaTri(b, "CondTroop", "CungBinh");
            else doi = PhanTram(So(b, "CondValue", 0d));
            return mau.Replace("{0}", doi);
        }

        static string LamGi(JObject b)
        {
            string hd = GiaTri(b, "Action", ActionMacDinh);
            string mau = Chu("Action", hd);
            string cau;

            if (mau.IndexOf("{0}", StringComparison.Ordinal) < 0) cau = mau;
            else
            {
                string doi;
                if (Trung(hd, "SetToHpPct")) doi = PhanTram(So(b, "HpPct", 0d));
                else if (Trung(hd, "Confuse")) doi = Nguyen(b, "ConfuseTurns", 1).ToString(CultureInfo.InvariantCulture);
                else if (Trung(hd, "Pushback")) doi = Nguyen(b, "PushbackTroops", 0).ToString(CultureInfo.InvariantCulture);
                else if (Trung(hd, "Heal") || Trung(hd, "Buff")) doi = SoGon(HeSo(b, "HealScale"));
                else doi = SoGon(HeSo(b, "PowerScale"));
                cau = mau.Replace("{0}", doi);
            }

            // Cách rải CHỈ có nghĩa khi đòn thật sự chia ra nhiều nhóm.
            if (Trung(hd, "Damage") || Trung(hd, "Pushback"))
                cau += ", " + Chu("Dist", GiaTri(b, "Dist", DistMacDinh));
            return cau;
        }

        // ── Đọc giá trị ──────────────────────────────────────────────────────────

        /// <summary><c>PowerScale</c>/<c>HealScale</c> ≤ 0 bị server coi như không khai và tự về 1.0
        /// — bảng mô tả nói rõ. Câu tóm tắt phải nói đúng thứ server LÀM, không phải thứ file GHI.</summary>
        static double HeSo(JObject b, string ten)
        {
            double v = So(b, ten, 1d);
            return v <= 0d ? 1d : v;
        }

        static string GiaTri(JObject b, string ten, string macDinh)
        {
            string s = Chuoi(b, ten);
            return string.IsNullOrEmpty(s) ? macDinh : s;
        }

        static string Chuoi(JObject o, string ten)
        {
            var v = ArtCatalog.TimKhoa(o, ten) as JValue;
            return v == null || v.Value == null ? null : v.ToString();
        }

        static double So(JObject o, string ten, double macDinh)
        {
            var v = ArtCatalog.TimKhoa(o, ten);
            if (v == null || v.Type == JTokenType.Null) return macDinh;
            if (v.Type == JTokenType.Integer || v.Type == JTokenType.Float) return (double)v;
            double d;
            return v.Type == JTokenType.String
                && double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out d)
                 ? d : macDinh;
        }

        static long Nguyen(JObject o, string ten, long macDinh)
        {
            var v = ArtCatalog.TimKhoa(o, ten);
            if (v == null || v.Type == JTokenType.Null) return macDinh;
            if (v.Type == JTokenType.Integer) return (long)v;
            if (v.Type == JTokenType.Float) return (long)(double)v;
            long n;
            return v.Type == JTokenType.String
                && long.TryParse(v.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)
                 ? n : macDinh;
        }

        static List<string> DanhSachChuoi(JObject o, string ten)
        {
            var ra = new List<string>();
            var arr = ArtCatalog.TimKhoa(o, ten) as JArray;
            if (arr == null) return ra;
            for (int i = 0; i < arr.Count; i++)
            {
                var v = arr[i] as JValue;
                if (v != null && v.Value != null && !string.IsNullOrWhiteSpace(v.ToString()))
                    ra.Add(v.ToString());
            }
            return ra;
        }

        // ── Định dạng số ─────────────────────────────────────────────────────────

        /// <summary>Tỉ lệ 0–1 → phần trăm cho người đọc: 0.3 → "30%". Đây là chỗ dễ hiểu nhầm nhất
        /// của cả bộ config (file ghi 0.3, người đọc nghĩ 0.3%), nên tóm tắt phải đổi ra hẳn.</summary>
        public static string PhanTram(double v) => SoGon(v * 100d) + "%";

        /// <summary>Số gọn cho người đọc: 1.8 → "1.8", 2.0 → "2", 30.000000004 → "30".</summary>
        public static string SoGon(double v) => Math.Round(v, 4).ToString("0.####", CultureInfo.InvariantCulture);

        static bool Trung(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
