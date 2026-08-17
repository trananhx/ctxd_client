// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Đây là NỬA LOGIC của bộ vẽ ô
// nhập: đọc/ghi giá trị vào cây JSON, dựng danh sách chọn, quyết định trường nào đang thiếu. Nửa
// còn lại (`FieldDrawer`) chỉ gọi hàm ở đây rồi vẽ, vì mã `OnGUI` gần như không kiểm thử tự động
// được — mà mọi lỗi ở tầng này đều là lỗi GHI SAI DỮ LIỆU của chủ dự án.
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Đọc/ghi một trường config trên cây JSON THÔ (<see cref="JObject"/>), theo đúng bảng mô tả.
    /// <para><b>Vì sao làm việc trên JObject chứ không trên DTO:</b> giống hệt lý do của
    /// <see cref="ConfigValidator"/> — DTO nuốt khoá lạ trong im lặng. Mở một tướng có
    /// <c>"Trooop"</c> bằng DTO rồi lưu lại là XOÁ MẤT dòng người ta vừa gõ, không một lời nào. Trên
    /// JObject thì khoá lạ vẫn còn đó và bộ soát lỗi kêu được.</para>
    /// <para><b>Quy ước ghi:</b> giá trị RỖNG thì XOÁ hẳn khoá chứ không ghi <c>""</c> / <c>null</c>.
    /// "Bỏ trống = dùng mặc định" là quy ước của cả bộ config (xem ghi chú đầu
    /// <see cref="ConfigValidator"/>), nên để lại một khoá rỗng là ghi vào file một điều vô nghĩa mà
    /// người đọc sau lại tưởng là cố ý.</para>
    /// </summary>
    public static class FieldEditModel
    {
        // ── Tra khoá ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Tên khoá ĐANG NẰM TRONG FILE, hay <c>null</c> nếu chưa có. Khác
        /// <see cref="FieldSpec.Name"/> ở chỗ nó giữ nguyên cách người ta gõ.
        /// <para>Phải có hàm này vì <see cref="JObject"/> tra khoá CÓ phân biệt hoa thường, còn
        /// Newtonsoft nạp vào DTO thì KHÔNG. File gõ <c>"troop"</c> vẫn chạy được trong game; nếu ta
        /// cứ thế ghi thêm <c>"Troop"</c> thì file có HAI khoá cùng nghĩa, và lúc nạp cái nào thắng
        /// là chuyện không ai đoán được.</para>
        /// </summary>
        public static string TenKhoaThat(JObject o, string ten)
        {
            if (o == null || string.IsNullOrEmpty(ten)) return null;
            foreach (var p in o.Properties())
                if (string.Equals(p.Name, ten, StringComparison.OrdinalIgnoreCase)) return p.Name;
            return null;
        }

        /// <summary>Giá trị của một trường; <c>null</c> khi vắng mặt HOẶC khai <c>null</c> — hai ca
        /// này ý nghĩa như nhau với cả game lẫn bộ soát lỗi.</summary>
        public static JToken Lay(JObject o, FieldSpec f)
        {
            if (o == null || f == null) return null;
            string khoa = TenKhoaThat(o, f.Name);
            if (khoa == null) return null;
            var v = o[khoa];
            return v == null || v.Type == JTokenType.Null ? null : v;
        }

        public static bool Co(JObject o, FieldSpec f) => Lay(o, f) != null;

        // ── Đọc theo kiểu ────────────────────────────────────────────────────────

        /// <summary>Chuỗi của một trường, <c>""</c> khi chưa khai. Số và true/false cũng đọc ra chuỗi
        /// được — Newtonsoft cũng nuốt như vậy, nên ô nhập không được kêu oan.</summary>
        public static string LayChu(JObject o, FieldSpec f)
        {
            var v = Lay(o, f) as JValue;
            return v == null || v.Value == null ? "" : v.ToString();
        }

        public static double LaySo(JObject o, FieldSpec f, double macDinh = 0d)
        {
            var v = Lay(o, f);
            if (v == null) return macDinh;
            if (v.Type == JTokenType.Integer || v.Type == JTokenType.Float) return (double)v;
            double d;
            if (v.Type == JTokenType.String
                && double.TryParse(v.ToString(), System.Globalization.NumberStyles.Float,
                                   System.Globalization.CultureInfo.InvariantCulture, out d)) return d;
            return macDinh;   // mảng/đối tượng: bộ soát lỗi đã kêu rồi, ô nhập chỉ cần đừng ném
        }

        public static long LayNguyen(JObject o, FieldSpec f, long macDinh = 0L)
        {
            var v = Lay(o, f);
            if (v == null) return macDinh;
            if (v.Type == JTokenType.Integer) return (long)v;
            if (v.Type == JTokenType.Float) return (long)(double)v;
            long n;
            if (v.Type == JTokenType.String
                && long.TryParse(v.ToString(), System.Globalization.NumberStyles.Integer,
                                 System.Globalization.CultureInfo.InvariantCulture, out n)) return n;
            return macDinh;
        }

        public static bool LayDungSai(JObject o, FieldSpec f, bool macDinh = false)
        {
            var v = Lay(o, f);
            if (v == null) return macDinh;
            if (v.Type == JTokenType.Boolean) return (bool)v;
            if (v.Type == JTokenType.Integer) return (long)v != 0L;
            bool b;
            if (v.Type == JTokenType.String && bool.TryParse(v.ToString(), out b)) return b;
            return macDinh;
        }

        /// <summary>Mảng của một trường; <c>null</c> khi chưa khai HOẶC khai sai hình dạng.</summary>
        public static JArray LayMang(JObject o, FieldSpec f) => Lay(o, f) as JArray;

        /// <summary>Đối tượng con của một trường; <c>null</c> khi chưa khai HOẶC khai sai hình dạng.</summary>
        public static JObject LayDoiTuong(JObject o, FieldSpec f) => Lay(o, f) as JObject;

        // ── Ghi ──────────────────────────────────────────────────────────────────
        //
        //  Mọi hàm ghi trả về "CÓ THẬT SỰ ĐỔI KHÔNG". Nơi gọi dùng đúng giá trị đó để bật cờ "chưa
        //  lưu": ô nhập số của IMGUI round-trip qua chuỗi MỖI FRAME, nên gán vô điều kiện là có ngày
        //  cửa sổ tự báo bẩn dù chưa ai chạm vào gì — rồi người dùng quen mắt và bỏ qua cả lần báo thật.

        /// <summary>Ghi thẳng một token. <paramref name="v"/> = <c>null</c> nghĩa là XOÁ khoá.
        /// Giữ nguyên cách gõ khoá đang có trong file (xem <see cref="TenKhoaThat"/>).</summary>
        public static bool DatToken(JObject o, FieldSpec f, JToken v)
        {
            if (o == null || f == null) return false;
            string khoa = TenKhoaThat(o, f.Name);

            if (v == null || v.Type == JTokenType.Null)
            {
                if (khoa == null) return false;
                o.Remove(khoa);
                return true;
            }

            if (khoa == null)
            {
                o[f.Name] = v;      // khoá mới thì dùng đúng tên chuẩn của bảng mô tả
                return true;
            }
            if (JToken.DeepEquals(o[khoa], v)) return false;
            o[khoa] = v;
            return true;
        }

        /// <summary>Ghi một chuỗi; rỗng/toàn khoảng trắng = XOÁ khoá (xem quy ước ở đầu lớp).</summary>
        public static bool DatChu(JObject o, FieldSpec f, string v)
            => DatToken(o, f, string.IsNullOrWhiteSpace(v) ? null : new JValue(v));

        /// <summary>
        /// Ghi một con số. Giá trị TRÒN được ghi thành số nguyên (<c>640</c> chứ không <c>640.0</c>).
        /// <para>Không phải chuyện thẩm mỹ: file cấu hình này người ta đọc và sửa bằng tay, và git so
        /// từng dòng. Ô nhập số của IMGUI trả về <c>double</c>, nên nếu ghi thẳng thì lần Lưu đầu
        /// tiên biến MỌI chỉ số nguyên trong roster thành <c>640.0</c> — một diff dài dằng dặc mà
        /// chẳng đổi một chút nghĩa nào. Newtonsoft nạp cả hai dạng vào <c>double</c> như nhau.</para>
        /// </summary>
        public static bool DatSo(JObject o, FieldSpec f, double v)
            => DatToken(o, f, TronThiNguyen(v));

        /// <summary>Giới hạn còn giữ trọn vẹn được khi đổi <c>double</c> → <c>long</c>. Ngoài khoảng
        /// này thì giữ nguyên dạng thực, thà xấu còn hơn sai số.</summary>
        const double TronToiDa = 9.0e15;

        static JValue TronThiNguyen(double v)
            => Math.Abs(v) < TronToiDa && Math.Abs(v - Math.Floor(v)) < double.Epsilon
             ? new JValue((long)v)
             : new JValue(v);

        public static bool DatNguyen(JObject o, FieldSpec f, long v) => DatToken(o, f, new JValue(v));

        public static bool DatDungSai(JObject o, FieldSpec f, bool v) => DatToken(o, f, new JValue(v));

        public static bool Xoa(JObject o, FieldSpec f) => DatToken(o, f, null);

        // ── Danh sách chọn ───────────────────────────────────────────────────────

        /// <summary>Một danh sách chọn đã dựng sẵn cho ô nhập: nhãn để vẽ, giá trị để ghi, và mục
        /// đang chọn. <see cref="GiaTri"/>[i] = <c>null</c> nghĩa là chọn mục đó thì XOÁ khoá.</summary>
        public sealed class DanhSachChon
        {
            public string[] Nhan = new string[0];
            public string[] GiaTri = new string[0];
            public int ChiSo;

            /// <summary>Mục đang chọn là một giá trị KHÔNG nằm trong danh sách hợp lệ (ai đó gõ tay
            /// sai trong file). Nơi gọi nên tô cảnh báo — nhưng vẫn phải giữ nguyên giá trị đó.</summary>
            public bool DangChonGiaTriLa;
        }

        /// <summary>Nhãn của mục "chưa khai", ghép kèm giá trị mặc định của trường để người dùng biết
        /// bỏ trống thì game dùng cái gì.</summary>
        public static string NhanBoTrong(FieldSpec f)
            => f == null || string.IsNullOrEmpty(f.Default)
             ? "(chưa khai)"
             : "(chưa khai → " + f.Default + ")";

        /// <summary>Nhãn của một giá trị LẠ — có trong file mà không có trong danh sách hợp lệ.</summary>
        public static string NhanGiaTriLa(string giaTri) => "⚠ " + giaTri + " (không có trong danh sách)";

        /// <summary>
        /// Dựng danh sách chọn cho một trường: mục đầu là "chưa khai", rồi tới các ứng viên.
        /// <para><b>Giá trị đang có mà không nằm trong danh sách thì được GHÉP THÊM vào cuối kèm dấu
        /// cảnh báo, KHÔNG bị lặng lẽ nắn về mặc định.</b> Nắn im lặng là đúng căn bệnh mà cả bộ công
        /// cụ này sinh ra để chữa: người dùng mở tướng lên xem, chưa sửa gì, bấm Lưu — và một dòng
        /// họ gõ tay biến mất.</para>
        /// </summary>
        public static DanhSachChon DungDanhSachChon(FieldSpec f, string dangCo, IReadOnlyList<string> ungVien)
        {
            var nhan = new List<string> { NhanBoTrong(f) };
            var gia = new List<string> { null };

            if (ungVien != null)
                for (int i = 0; i < ungVien.Count; i++)
                {
                    if (string.IsNullOrEmpty(ungVien[i])) continue;
                    nhan.Add(ungVien[i]);
                    gia.Add(ungVien[i]);
                }

            var ra = new DanhSachChon { Nhan = nhan.ToArray(), GiaTri = gia.ToArray(), ChiSo = 0 };
            if (string.IsNullOrEmpty(dangCo)) return ra;

            for (int i = 1; i < gia.Count; i++)
                if (string.Equals(gia[i], dangCo, StringComparison.OrdinalIgnoreCase))
                {
                    ra.ChiSo = i;
                    return ra;
                }

            nhan.Add(NhanGiaTriLa(dangCo));
            gia.Add(dangCo);
            ra.Nhan = nhan.ToArray();
            ra.GiaTri = gia.ToArray();
            ra.ChiSo = gia.Count - 1;
            ra.DangChonGiaTriLa = true;
            return ra;
        }

        /// <summary>Giá trị ứng với một mục, hay <c>null</c> (= xoá khoá) khi chỉ số ra ngoài khoảng.
        /// Chỉ số ngoài khoảng KHÔNG được ném: danh sách chọn của IMGUI đổi số mục giữa hai frame.</summary>
        public static string GiaTriTai(DanhSachChon m, int i)
            => m == null || m.GiaTri == null || i < 0 || i >= m.GiaTri.Length ? null : m.GiaTri[i];

        // ── Kiểm ─────────────────────────────────────────────────────────────────

        /// <summary>Trường <see cref="FieldSpec.Required"/> mà đang bỏ trống — nơi gọi tô nền đỏ nhạt.
        /// Cùng một luật với <c>ConfigValidator.SoatTruongBatBuoc</c>: vắng mặt, khai null, hay khai
        /// chuỗi toàn khoảng trắng đều tính là thiếu.</summary>
        public static bool ThieuBatBuoc(JObject o, FieldSpec f)
        {
            if (f == null || !f.Required) return false;
            var v = Lay(o, f);
            if (v == null) return true;
            return v is JValue && string.IsNullOrWhiteSpace(v.ToString());
        }

        /// <summary>
        /// Khoá CÓ TRONG FILE mà KHÔNG có trong bảng mô tả, theo đúng thứ tự trong file.
        /// <para>Đây là loại lỗi vô hình nhất của cả bộ config: Newtonsoft vứt khoá lạ đi không một
        /// lời nào, nên <c>"Trooop": "KyBinh"</c> làm tướng im lặng giữ nguyên binh chủng mặc định.
        /// Form dựng theo bảng mô tả thì càng nguy: khoá lạ KHÔNG hiện ra ô nhập nào, người dùng
        /// không có cách nào thấy nó tồn tại.</para>
        /// </summary>
        public static List<string> KhoaLa(JObject o, TypeSpec spec)
        {
            var ra = new List<string>();
            if (o == null || spec == null) return ra;
            foreach (var p in o.Properties())
                if (spec.Field(p.Name) == null) ra.Add(p.Name);
            return ra;
        }

        // ── Chữ trên giao diện ───────────────────────────────────────────────────

        /// <summary>Nhãn của ô nhập = TÊN KHOÁ JSON. Cố ý không dịch sang tiếng Việt: người dùng còn
        /// sửa file bằng tay và đọc câu lỗi của bộ soát lỗi, cả hai chỗ đều gọi trường bằng tên khoá.
        /// Hai cái tên cho một thứ là bắt người ta dịch qua lại trong đầu.</summary>
        public static string Nhan(FieldSpec f) => f == null ? "" : f.Name;

        /// <summary>Chú giải bung ra khi rê chuột: nguyên văn mô tả tiếng Việt trong bảng, kèm giá
        /// trị mặc định. Đây là chỗ 106 dòng mô tả của bảng phát huy tác dụng — chép chữ sang mã
        /// giao diện là tạo bản thứ hai, và bản lệch bao giờ cũng là bản người dùng tin nhầm.</summary>
        public static string ChuGiai(FieldSpec f)
        {
            if (f == null) return "(trường này không có trong bảng mô tả)";
            string s = f.Desc ?? "";
            if (f.Required) s += "\n\nBẮT BUỘC phải khai.";
            if (!string.IsNullOrEmpty(f.Default)) s += "\n\nMặc định: " + f.Default;
            return s;
        }
    }
}
