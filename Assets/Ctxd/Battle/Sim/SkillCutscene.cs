using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Ctxd.Battle.Sim
{
    /// <summary>
    /// Quyết định dữ liệu cho cutscene chiến pháp — bám game gốc `stategyEffect.lua:532-607`:
    /// chiêu đủ tầm thì dựng DẢI BANNER ngang giữa màn (nền theo loại chiến pháp) rồi vẽ chữ tên
    /// chiêu vào vùng đen; chiêu thường chỉ hiện chữ trôi qua.
    ///
    /// Thuần C# (không UnityEngine) để chạy được dưới `dotnet test`. Phần vẽ nằm ở Ctxd.UI.
    /// </summary>
    public static class SkillCutscene
    {
        /// <summary>6 nền có thật trên đĩa: `Assets/Resources/sprite/eff/Recruit/{n}.png`.</summary>
        public static readonly int[] BannerIndexes = { 1, 3, 5, 7, 9, 11 };

        /// <summary>
        /// Chọn nền dải banner theo loại chiến pháp (đã xem mắt từng ảnh):
        /// 1 = kỵ tướng cánh dang + sét (giác tỉnh) · 3 = tướng vung đao xoáy gió (đánh đơn)
        /// 5 = kỵ binh ngựa trắng xung trận (diện rộng/đẩy lùi) · 7 = bóng người dang tay giữa mưa tên (chở che/mê hoặc)
        /// 9 = đại quân công thành (đòn kết liễu/luật riêng) · 11 = biển lửa thuyền chiến (hoả công).
        /// </summary>
        public static int BannerIndex(TacticEffectKind kind, bool awakened)
        {
            if (awakened) return 1;                       // giác tỉnh luôn lấy nền hoành tráng nhất
            switch (kind)
            {
                case TacticEffectKind.Fire: return 11;
                case TacticEffectKind.AoeDamage:
                case TacticEffectKind.Pushback: return 5;
                case TacticEffectKind.Buff:
                case TacticEffectKind.Heal:
                case TacticEffectKind.Confusion: return 7;
                case TacticEffectKind.InstantTo1Hp:
                case TacticEffectKind.Rule: return 9;
                default: return 3;                        // Damage và mọi loại thêm sau
            }
        }

        /// <summary>Bỏ dấu + hạ chữ thường + bỏ mọi khoảng trắng/dấu câu — để so tên bất kể cách gõ.</summary>
        public static string NormalizeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            var decomposed = name.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (var ch in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                if (ch == 'đ' || ch == 'Đ') { sb.Append('d'); continue; }   // đ không tách dấu được bằng FormD
                if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
            }
            return sb.ToString();
        }

        /// <summary>
        /// Tên chiến pháp → khoá ảnh thư pháp trong kho (`warSkillName/&lt;id&gt;`), null nếu kho không có.
        /// Tra theo TÊN chứ không theo id: thứ tự id ảnh không khớp bảng tactic gốc (đã xác minh).
        /// </summary>
        public static string SkillNameArtKey(string tacticName)
        {
            var norm = NormalizeName(tacticName);
            return norm.Length > 0 && NameToArtId.TryGetValue(norm, out var id) ? "warSkillName/" + id : null;
        }

        /// <summary>Mọi tên chiến pháp đã có ảnh thư pháp (dạng đã chuẩn hoá) — để soát trùng.</summary>
        public static IEnumerable<string> KnownSkillNames => NameToArtId.Keys;

        /// <summary>
        /// Tên chiến pháp (đã chuẩn hoá) → id ảnh thư pháp `warSkillName/&lt;id&gt;`. Đọc bằng MẮT từ 145 ảnh
        /// trong kho; chỉ nạp mục đọc chắc. Đọc sai thì vô hại: không khớp tên → trả null → client dùng chữ.
        /// Ảnh trùng nội dung (10 và 22 cùng "Thương Lâm Tiễn Vũ") chỉ giữ một.
        /// </summary>
        static readonly Dictionary<string, string> NameToArtId = new Dictionary<string, string>
        {
            // — khớp thẳng roster chiến pháp đang dùng —
            ["vothanphuthe"] = "32",
            ["hoathieuliendoanh"] = "34",

            // — kho chiêu còn lại, dùng được ngay khi roster mở rộng —
            ["congkich"] = "3",
            ["phivu"] = "5",
            ["manhcong"] = "6",
            ["dotkich"] = "7",
            ["cuongbao"] = "8",
            ["thuonglamtienvu"] = "10",          // ảnh 22 trùng nội dung — chỉ giữ 10
            ["thietkyvosong"] = "12",            // ảnh 14 là biến thể chính tả "Kị" — chỉ giữ 12
            ["huyetchiendencung"] = "18",
            ["ngancan"] = "20",
            ["chongdo"] = "21",
            ["dinhquanhon"] = "29",
            ["thuathangxonglen"] = "31",
            ["domuuphatran"] = "33",
            ["thienthoidialoi"] = "36",
            ["vungnhuthanhdong"] = "41",
            ["cunghiphattai"] = "43",
            ["xichdiemkiemtran"] = "44",         // KHÁC "Xích Diệm Mê Trận" của Chu Du (lang gốc) — hai chiêu riêng
            ["khuynhquockhuynhthanh"] = "45",
            ["bayvaobayra"] = "47",
            ["haokietthienha"] = "49",
            ["dongquyvutan"] = "55",
            ["chientuongcongkich"] = "56",
            ["chienthanvosong"] = "58",
            ["quyennguthienha"] = "61",          // 权御天下 — Tôn Quyền
            ["tuyetdiaphankich"] = "63",
            ["nhanducthienha"] = "65",
            ["vantienxuyentim"] = "67",
            ["baybuocthantho"] = "70",
            ["vothanlaiden"] = "80",
            ["xatien"] = "1001",
            ["hoathieu"] = "1003",
            ["phongthanh"] = "1004",
            ["xichbichhoathan"] = "1006",        // lang gốc xác nhận: 【Xích Bích Hỏa Thần】
            ["dattroirungchuyen"] = "1007",
            ["hoake"] = "1008",                  // lang gốc xác nhận (key 490126)
            ["longuy"] = "1013",
            ["longdang"] = "1014",
            ["xongtran"] = "1019",
            ["lucchienbatngo"] = "1020",
            ["thanhtuongtuthu"] = "1021",
            ["chungcoloanminh"] = "1030",        // KHÁC "Chiến Cổ Lôi Minh" trong roster
            ["duchoatrungsinh"] = "1036",        // lang gốc xác nhận
            ["chenguthienha"] = "1040",
            ["bachdieutrieuphong"] = "104",
            ["thantaigiadao"] = "80002",
        };
    }
}
