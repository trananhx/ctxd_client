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
        /// <see cref="Kind"/> = Nested — để phân biệt "một đối tượng" (Skill1, Deputy) với
        /// "danh sách đối tượng" (Cells, Program, Offense), vốn trước đây trông y hệt nhau.
        /// </summary>
        public bool IsList;
        /// <summary>Thiếu trường này là dữ liệu hỏng.</summary>
        public bool Required;
    }

    /// <summary>Mô tả một LOẠI đối tượng config (tướng, đội hình, ô, chiến pháp…).</summary>
    public sealed class TypeSpec
    {
        /// <summary>Khoá tra cứu, vd "formation", "cell", "general".</summary>
        public string Id;
        /// <summary>Tên tiếng Việt hiển thị cho người dùng.</summary>
        public string Name;
        /// <summary>File JSON chứa nó, vd "roster.json / stage_*.json".</summary>
        public string Owner = "";
        public readonly List<FieldSpec> Fields = new List<FieldSpec>();

        /// <summary>null nếu không có. Không phân biệt hoa thường vì Newtonsoft cũng vậy.</summary>
        public FieldSpec Field(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var f in Fields)
                if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }
    }

    /// <summary>
    /// Sổ đăng ký mọi bảng mô tả. Tự nạp khi truy cập lần đầu — nơi gọi không phải nhớ gọi Init.
    /// </summary>
    public static class ConfigSchema
    {
        private static readonly List<TypeSpec> _all = new List<TypeSpec>();
        private static bool _loaded;

        public static IReadOnlyList<TypeSpec> All { get { EnsureLoaded(); return _all; } }

        public static TypeSpec Get(string id)
        {
            EnsureLoaded();
            foreach (var t in _all)
                if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        /// <summary>Các file Schema*.cs gọi hàm này lúc nạp. Trùng Id thì ghi đè.</summary>
        public static void Register(TypeSpec spec)
        {
            if (spec == null || string.IsNullOrEmpty(spec.Id)) return;
            for (int i = 0; i < _all.Count; i++)
                if (string.Equals(_all[i].Id, spec.Id, StringComparison.OrdinalIgnoreCase)) { _all[i] = spec; return; }
            _all.Add(spec);
        }

        /// <summary>Nạp mọi bảng. Gọi tường minh từng file thay vì quét reflection — thứ tự tất định,
        /// và thiếu bảng nào thì lỗi biên dịch chứ không im lặng thiếu lúc chạy.</summary>
        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;   // đặt TRƯỚC để các Register bên dưới không đệ quy vô hạn
            SchemaFormation.Register();
            SchemaGeneral.Register();
            SchemaTactic.Register();
            SchemaStage.Register();
        }
    }
}
