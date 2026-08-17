using System;
using System.Collections.Generic;
using System.Text;

namespace Ctxd.Config
{
    /// <summary>
    /// Sinh tài liệu tra cứu <c>docs/config-reference.md</c> từ <see cref="ConfigSchema"/>.
    /// <para>Đây là bước CUỐI của chuỗi "một bảng mô tả, ba việc dùng": <see cref="ConfigSchema"/> đã
    /// dùng để vẽ ô nhập (kế hoạch sau) và soát lỗi (<see cref="ConfigValidator"/>); lớp này dùng CHÍNH
    /// bảng đó để in ra tài liệu cho NGƯỜI KHÔNG BIẾT LẬP TRÌNH đọc. Không có bảng dữ liệu song song
    /// nào khác — sửa mô tả một trường ở <c>SchemaFormation.cs</c>/<c>SchemaGeneral.cs</c>/… là tài
    /// liệu tự cập nhật theo, khỏi phải nhớ sửa hai chỗ.</para>
    /// <para>THUẦN C# — không <c>using UnityEngine</c>, không <c>#if</c> — để cả Server lẫn bộ test đều
    /// biên dịch được lớp này (xem quy ước ở đầu <see cref="ConfigSchema"/>).</para>
    /// </summary>
    public static class ConfigDocGen
    {
        /// <summary>Lệnh sinh lại tài liệu — in nguyên văn ở đầu file .md, để không ai lỡ tay sửa tay.</summary>
        public const string LenhSinhLai = "dotnet run --project Server/CtxdServer.csproj -c Release -- gendocs";

        /// <summary>
        /// Dịch <see cref="FieldKind"/> ra một cụm từ TIẾNG VIỆT ngắn, cho người không biết lập trình đọc
        /// hiểu ngay — thay vì thấy "Enum" hay "ArtId" rồi phải hỏi lại người viết code.
        /// <para><c>internal</c> chứ không <c>private</c> vì có một test duyệt MỌI giá trị của
        /// <see cref="FieldKind"/> gọi thẳng vào đây: nhánh <c>default</c> bên dưới trả về tên enum
        /// TIẾNG ANH, nên thêm kiểu thứ 11 mà quên dịch là chữ Anh trôi vào tài liệu bàn giao trong
        /// im lặng. Không có cách nào bắt được qua <see cref="ToMarkdown"/>: kiểu mới chưa trường nào
        /// dùng thì không hiện ra trong tài liệu để mà soi.</para>
        /// </summary>
        internal static string TenKieu(FieldKind k)
        {
            switch (k)
            {
                case FieldKind.Text:   return "chữ";
                case FieldKind.Int:    return "số nguyên";
                case FieldKind.Number: return "số";
                case FieldKind.Bool:   return "đúng/sai";
                case FieldKind.Enum:   return "chọn";
                case FieldKind.Ref:    return "trỏ tới";
                case FieldKind.ArtId:  return "mã hình";
                case FieldKind.List:   return "danh sách";
                case FieldKind.Map:    return "bảng cặp";
                case FieldKind.Nested: return "lồng";
                // Lưới an toàn để tài liệu không bao giờ vỡ vì một kiểu mới — nhưng nó trả về chữ TIẾNG
                // ANH, nên test Moi_FieldKind_Deu_Duoc_Dich_Sang_Tieng_Viet đỏ ngay khi rơi vào đây.
                default:                return k.ToString();
            }
        }

        /// <summary>
        /// Sinh toàn bộ nội dung tài liệu — một chuỗi Markdown duy nhất, sẵn sàng ghi thẳng ra file.
        /// Duyệt <see cref="ConfigSchema.All"/> theo đúng thứ tự đăng ký (tất định, xem
        /// <see cref="ConfigSchema"/>), mỗi bảng một mục <c>##</c> với một bảng Markdown 5 cột.
        /// </summary>
        public static string ToMarkdown()
        {
            var sb = new StringBuilder();

            sb.AppendLine("# Tra cứu trường config CTXD");
            sb.AppendLine();
            sb.AppendLine("> **Tài liệu này SINH TỰ ĐỘNG từ mã nguồn — ĐỪNG SỬA TAY, sửa sẽ mất khi sinh lại.**");
            sb.AppendLine("> Muốn sửa mô tả một trường thì sửa ở `Assets/Ctxd/Config/Schema*.cs`, rồi chạy lại lệnh:");
            sb.AppendLine(">");
            sb.AppendLine($"> ```\n> {LenhSinhLai}\n> ```");
            sb.AppendLine();
            sb.AppendLine("Tài liệu này là **bảng tra cứu từng trường** — đầy đủ nhưng khô. Muốn học cách xếp một");
            sb.AppendLine("đội hình từ đầu, có ví dụ chạy được và danh sách bẫy, xem");
            sb.AppendLine("**[hướng dẫn xếp đội hình](formations-guide.md)** trước — quay lại đây để tra một trường cụ thể.");
            sb.AppendLine();
            sb.AppendLine("> **Không muốn gõ JSON?** Mở dự án bằng Unity rồi vào menu **`CTXD` ▸ `Bàn Công Cụ`** —");
            sb.AppendLine("> một cửa sổ 4 tab sửa được mọi thứ dưới đây bằng chuột, kèm nút soát lỗi bấm là nhảy");
            sb.AppendLine("> tới đúng chỗ sai. Hướng dẫn cho người không biết lập trình:");
            sb.AppendLine("> **[Mở bàn công cụ](formations-guide.md#mở-bàn-công-cụ--cách-dễ-nhất-không-phải-gõ-json)**.");
            sb.AppendLine("> Ba lệnh dòng lệnh dùng được mà **không cần Unity**: `validate` (soát lỗi toàn bộ dữ liệu,");
            sb.AppendLine("> thoát mã 1 nếu có lỗi) · `gendocs` (sinh lại chính file này) · `genformations` (sinh lại");
            sb.AppendLine("> 4 đội hình dựng sẵn).");
            sb.AppendLine();
            sb.AppendLine("## Mục lục");
            sb.AppendLine();
            foreach (var t in ConfigSchema.All)
                sb.AppendLine($"- [{t.Name}](#{Neo(t.Name)}) — `{t.Owner}`");
            sb.AppendLine();

            foreach (var t in ConfigSchema.All)
                VietBang(sb, t);

            return sb.ToString();
        }

        /// <summary>In MỘT bảng loại đối tượng (formation, general, tactic, …) thành một mục `##`.</summary>
        private static void VietBang(StringBuilder sb, TypeSpec t)
        {
            sb.AppendLine($"## {t.Name}");
            sb.AppendLine();
            sb.AppendLine($"**File:** `{t.Owner}`");
            sb.AppendLine();
            sb.AppendLine("| Trường | Kiểu | Mặc định | Giá trị hợp lệ | Ý nghĩa |");
            sb.AppendLine("|---|---|---|---|---|");

            foreach (var f in t.Fields)
            {
                string ten = "`" + f.Name + "`";
                string kieu = TenKieu(f.Kind);
                string macDinh = string.IsNullOrEmpty(f.Default) ? "" : ThoatOTable(f.Default);
                string hopLe = GiaTriHopLe(f);
                string ynghia = ThoatOTable(f.Desc);

                if (f.Required) ten += " **(bắt buộc)**";
                if (f.IsList) ynghia = "**Danh sách** các đối tượng. " + ynghia;

                sb.AppendLine($"| {ten} | {kieu} | {macDinh} | {hopLe} | {ynghia} |");
            }
            sb.AppendLine();
        }

        /// <summary>
        /// Cột "Giá trị hợp lệ": liệt kê <see cref="FieldSpec.Allowed"/> cho Enum/List/Map, ghi
        /// "Id của …" cho Ref, còn lại để trống — đúng quy ước nêu trong brief bàn giao.
        /// </summary>
        private static string GiaTriHopLe(FieldSpec f)
        {
            if (f.Kind == FieldKind.Ref)
                return string.IsNullOrEmpty(f.RefTarget) ? "" : $"Id của {TenBang(f.RefTarget)}";

            if ((f.Kind == FieldKind.Enum || f.Kind == FieldKind.List || f.Kind == FieldKind.Map)
                && f.Allowed != null && f.Allowed.Length > 0)
            {
                var parts = new List<string>();
                foreach (var a in f.Allowed) parts.Add("`" + a + "`");
                return string.Join(" · ", parts);
            }

            if (f.Kind == FieldKind.Nested && !string.IsNullOrEmpty(f.RefTarget))
                return $"xem bảng {TenBang(f.RefTarget)}";

            return "";
        }

        /// <summary>Tên tiếng Việt của một bảng theo Id, để chèn vào câu "Id của …" / "xem bảng …".
        /// Không tra được (bảng lồng chưa đăng ký) thì trả nguyên Id — vẫn đọc hiểu được, chỉ kém đẹp.</summary>
        private static string TenBang(string id)
        {
            var t = ConfigSchema.Get(id);
            return t != null ? t.Name : id;
        }

        /// <summary>Thoát ký tự phá bảng Markdown: `|` xuống dòng làm vỡ hàng, xuống dòng cũng vậy.
        /// Mô tả trong Schema*.cs hiện chưa trường nào chứa `|`, nhưng tài liệu này còn sống lâu hơn
        /// bảng dữ liệu hiện tại — thoát sẵn để người viết mô tả sau này không vô tình làm vỡ bảng.</summary>
        private static string ThoatOTable(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("|", "\\|").Replace("\r\n", " ").Replace("\n", " ");
        }

        /// <summary>Neo tiêu đề kiểu GitHub Markdown: chữ thường, khoảng trắng → gạch ngang, bỏ ký tự
        /// không phải chữ/số. Dùng cho mục lục trỏ đúng xuống từng mục `##`.</summary>
        private static string Neo(string tieuDe)
        {
            var sb = new StringBuilder();
            foreach (var c in tieuDe.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (c == ' ') sb.Append('-');
                // dấu câu khác: bỏ qua hẳn, không thêm gạch ngang thừa.
            }
            return sb.ToString();
        }
    }
}
