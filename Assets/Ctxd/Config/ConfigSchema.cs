using System;
using System.Collections.Generic;

namespace Ctxd.Config
{
    /// <summary>Kiểu dữ liệu của một trường config — quyết định vẽ ô nhập nào và kiểm thế nào.</summary>
    public enum FieldKind
    {
        Text,       // chuỗi tự do
        Int,        // số nguyên
        Number,     // số thực
        Bool,       // đúng/sai
        Enum,       // chọn từ danh sách cố định (xem Allowed)
        Ref,        // trỏ tới Id của thứ khác (xem RefTarget)
        ArtId,      // trỏ tới một ngoại hình / sprite trong kho art
        List,       // danh sách giá trị đơn
        Nested,     // đối tượng lồng (mô tả bởi một TypeSpec khác, xem RefTarget)
        Map,        // bảng cặp KHOÁ→SỐ, vd {"City": 0.25}. Khoá hợp lệ xem Allowed/EnumType.
    }

    /// <summary>
    /// Mô tả MỘT trường config. Đây là nguồn sự thật duy nhất, dùng cho ba việc:
    /// sinh ô nhập trong tool, kiểm tra dữ liệu, và xuất tài liệu bàn giao.
    /// Thêm trường mới vào DTO mà quên khai ở đây thì test đối chiếu sẽ ĐỎ.
    /// </summary>
    public sealed class FieldSpec
    {
        /// <summary>Tên khoá trong JSON — phải khớp CHÍNH XÁC tên field của DTO.</summary>
        public string Name;
        public FieldKind Kind;
        /// <summary>Mặc định hiển thị cho người đọc, vd "0 → 3", "null = theo binh chủng".</summary>
        public string Default = "";
        /// <summary>Mô tả TIẾNG VIỆT. Bắt buộc — bảng này chính là tài liệu bàn giao.</summary>
        public string Desc = "";
        /// <summary>Giá trị hợp lệ. Dùng khi <see cref="Kind"/> = Enum, và cả khi List/Map chứa tên enum.</summary>
        public string[] Allowed;
        /// <summary>
        /// Kiểu enum C# mà <see cref="Allowed"/> chép ra. BẮT BUỘC khai cùng lúc với Allowed:
        /// có nó thì test tự đối chiếu Allowed với Enum.GetNames() và bắt được người APPEND giá trị
        /// mới vào enum mà quên cập nhật bảng (đã xảy ra một lần với TacticEffectKind.Fire).
        /// </summary>
        public Type EnumType;
        /// <summary>Trỏ tới cái gì: "formation" | "general" | "stage" | "tactic" | id của TypeSpec lồng.</summary>
        public string RefTarget;
        /// <summary>
        /// Giá trị trong JSON là MỘT DÃY chứ không phải một đối tượng đơn. Chỉ có nghĩa với
        /// <see cref="Kind"/> = Nested — để phân biệt "một đối tượng" (MainTactic, Deputy) với
        /// "danh sách đối tượng" (Cells, Program, Offense), vốn trước đây trông y hệt nhau.
        /// </summary>
        public bool IsList;
        /// <summary>Thiếu trường này là dữ liệu hỏng.</summary>
        public bool Required;
    }

    /// <summary>
    /// Mô tả một LOẠI đối tượng config (tướng, đội hình, ô, chiến pháp…).
    /// <para><b>BẤT BIẾN sau khi <see cref="ConfigSchema.Register"/>:</b> khai đủ trường TRƯỚC khi đăng ký,
    /// rồi không đụng vào nữa. Danh sách trường vì thế không lộ ra ngoài dưới dạng <c>List</c> sống —
    /// <see cref="Fields"/> chỉ ĐỌC, thêm trường phải gọi <see cref="Add"/>, và <see cref="Add"/> chỉ được
    /// gọi lúc dựng bảng trong các file <c>Schema*.cs</c>.
    /// Lý do không phải cho đẹp: <see cref="Field"/> và bộ soát lỗi duyệt danh sách này KHÔNG khoá, nên
    /// một lần thêm trường từ luồng khác (tab Editor thêm trường tuỳ biến chẳng hạn) là "Collection was
    /// modified" quay lại — đúng con bọ vừa mất một vòng sửa để diệt ở <see cref="ConfigSchema"/>, chỉ dịch
    /// xuống một tầng. Duyệt bằng CHỈ SỐ chứ không bằng <c>foreach</c> cũng vì thế.</para>
    /// </summary>
    public sealed class TypeSpec
    {
        /// <summary>Khoá tra cứu, vd "formation", "cell", "general".</summary>
        public string Id;
        /// <summary>Tên tiếng Việt hiển thị cho người dùng.</summary>
        public string Name;
        /// <summary>File JSON chứa nó, vd "roster.json / stage_*.json".</summary>
        public string Owner = "";

        private readonly List<FieldSpec> _fields = new List<FieldSpec>();

        /// <summary>Các trường của loại này, theo đúng thứ tự khai. CHỈ ĐỌC — xem ghi chú bất biến ở đầu lớp.</summary>
        public IReadOnlyList<FieldSpec> Fields => _fields;

        /// <summary>Khai thêm một trường. CHỈ gọi lúc dựng bảng, trước <see cref="ConfigSchema.Register"/>.
        /// Trả về chính nó để nối chuỗi được nếu muốn.</summary>
        public TypeSpec Add(FieldSpec f)
        {
            if (f != null) _fields.Add(f);
            return this;
        }

        /// <summary>null nếu không có. Không phân biệt hoa thường vì Newtonsoft cũng vậy.</summary>
        public FieldSpec Field(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < _fields.Count; i++)
                if (string.Equals(_fields[i].Name, name, StringComparison.OrdinalIgnoreCase)) return _fields[i];
            return null;
        }
    }

    /// <summary>
    /// Sổ đăng ký mọi bảng mô tả. Tự nạp khi truy cập lần đầu — nơi gọi không phải nhớ gọi Init.
    /// </summary>
    public static class ConfigSchema
    {
        private static readonly List<TypeSpec> _all = new List<TypeSpec>();
        private static readonly object _khoa = new object();
        /// <summary>Đã nạp XONG. <c>volatile</c> vì nó được đọc ngoài khoá: nếu không, luồng khác có
        /// thể thấy cờ bật lên TRƯỚC khi thấy nội dung <see cref="_all"/> vừa được ghi.</summary>
        private static volatile bool _loaded;
        /// <summary>ĐANG nạp dở. Chỉ để chặn đệ quy trên CÙNG một luồng — tách hẳn khỏi
        /// <see cref="_loaded"/>, xem ghi chú ở <see cref="EnsureLoaded"/>.</summary>
        private static bool _dangNap;

        /// <summary>Bản SAO chứ không phải danh sách sống: <see cref="Register"/> là public, nên trao
        /// ra danh sách gốc là mời "Collection was modified" quay lại ngay khi có ai đăng ký thêm từ
        /// luồng nền (tab Editor sẽ làm đúng thế). Bảng chỉ có bảy mục — chép là rẻ.</summary>
        public static IReadOnlyList<TypeSpec> All
        {
            get
            {
                EnsureLoaded();
                lock (_khoa) return new List<TypeSpec>(_all);
            }
        }

        public static TypeSpec Get(string id)
        {
            EnsureLoaded();
            lock (_khoa)
            {
                foreach (var t in _all)
                    if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
                return null;
            }
        }

        /// <summary>Các file Schema*.cs gọi hàm này lúc nạp. Trùng Id thì ghi đè.</summary>
        public static void Register(TypeSpec spec)
        {
            if (spec == null || string.IsNullOrEmpty(spec.Id)) return;
            lock (_khoa)
            {
                for (int i = 0; i < _all.Count; i++)
                    if (string.Equals(_all[i].Id, spec.Id, StringComparison.OrdinalIgnoreCase)) { _all[i] = spec; return; }
                _all.Add(spec);
            }
        }

        /// <summary>Nạp mọi bảng. Gọi tường minh từng file thay vì quét reflection — thứ tự tất định,
        /// và thiếu bảng nào thì lỗi biên dịch chứ không im lặng thiếu lúc chạy.
        /// <para>PHẢI khoá, và phải tách cờ "đang nạp" khỏi cờ "đã nạp xong". Bản đầu chỉ có một cờ
        /// và bật nó lên TRƯỚC khi gọi Register (để chặn đệ quy) — hệ quả là luồng thứ hai thấy cờ
        /// đã bật liền lao vào đọc <see cref="_all"/> lúc bảng mới điền được một nửa, rồi hoặc nhận
        /// null hoặc ném "Collection was modified". Nó làm suite test chập chờn khoảng 1/7 số lần
        /// chạy, kể từ khi có lớp test thứ hai cùng đụng vào sổ đăng ký (xUnit chạy các lớp test
        /// song song). Khoá là loại đệ quy nên Register gọi ngược lại vẫn vào được, thấy
        /// <see cref="_dangNap"/> rồi quay ra — không đệ quy vô hạn.</para>
        /// <para><c>finally</c> là bắt buộc chứ không phải cho đẹp: một <c>Register</c> ném giữa
        /// chừng mà cờ "đang nạp" kẹt <c>true</c> vĩnh viễn thì MỌI lần gọi sau lặng lẽ nhận bảng
        /// nửa vời — đúng loại im lặng cả dự án này đang chống. Có <c>finally</c> thì lần gọi sau
        /// nạp lại và ném tiếp, ầm ĩ và đúng chỗ.</para></summary>
        private static void EnsureLoaded()
        {
            if (_loaded) return;
            lock (_khoa)
            {
                if (_loaded || _dangNap) return;
                _dangNap = true;
                try
                {
                    SchemaFormation.Register();
                    SchemaGeneral.Register();
                    SchemaTactic.Register();
                    SchemaStage.Register();
                    _loaded = true;   // bật SAU CÙNG: bật rồi là bảo đảm đã có đủ bảng
                }
                finally { _dangNap = false; }
            }
        }
    }
}
