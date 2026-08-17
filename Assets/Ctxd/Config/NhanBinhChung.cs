// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Bảng chữ viết tắt phải nằm ở
// đây (chứ không nằm trong tab Editor) vì lý do DUY NHẤT: để `dotnet test` đối chiếu được nó với
// bảng mô tả. Bảng khai tay mà không ai canh thì thêm binh chủng thứ 6 là ô hiện "?" như gõ sai —
// đúng loại trôi đã cắn dự án một lần ở `TacticEffectKind.Fire`.
using System;

namespace Ctxd.Config
{
    /// <summary>
    /// Chữ VIẾT TẮT hai ký tự của từng binh chủng, để vẽ đè lên ô quân trên sân xếp đội hình.
    /// <para>Vì sao khai tay chứ không cắt từ tên: bản thiết kế chốt đúng năm chữ
    /// <c>Ky</c>/<c>Th</c>/<c>Cu</c>/<c>Xa</c>/<c>Mu</c>, mà cắt máy móc thì <c>ThuongBinh</c> và
    /// <c>ChienXa</c> ra sai. Bù lại có test đối chiếu với
    /// <c>ConfigSchema.Get("cell").Field("Troop").Allowed</c>: thêm binh chủng vào bảng mô tả mà quên
    /// một dòng ở đây thì bộ test ĐỎ, chứ không phải người dùng phát hiện qua một ô màu đỏ khó hiểu.</para>
    /// </summary>
    public static class NhanBinhChung
    {
        /// <summary>Ô không khai binh chủng = dùng binh chủng của tướng.</summary>
        public const string ChuaKhai = "·";

        /// <summary>Tên binh chủng không có trong bảng — gõ sai, hoặc bảng vừa mọc thêm mà quên khai
        /// ở đây. Cả hai đều phải ĐẬP VÀO MẮT chứ không được giả vờ hợp lệ.</summary>
        public const string La = "?";

        /// <summary>Cặp (tên đúng như khoá JSON, chữ viết tắt). Thứ tự CHÍNH LÀ thứ tự tra bảng màu
        /// của tab — đổi thứ tự ở đây là đổi màu trên sân.</summary>
        static readonly string[][] Bang =
        {
            new[] { "KyBinh",     "Ky" },
            new[] { "ThuongBinh", "Th" },   // bộ binh là ThuongBinh — KHÔNG có "BoBinh" (bẫy kinh điển)
            new[] { "CungBinh",   "Cu" },
            new[] { "ChienXa",    "Xa" },
            new[] { "MuuSi",      "Mu" },
        };

        /// <summary>Số binh chủng CÓ nhãn. Test đối chiếu con số này với bảng mô tả, và tab đối chiếu
        /// nó với bảng màu của mình — thiếu một bên là lộ ra ngay chứ không âm thầm vẽ sai.</summary>
        public static int SoBinhChungCoNhan => Bang.Length;

        /// <summary>Chữ viết tắt để vẽ lên ô. Bỏ trống → <see cref="ChuaKhai"/>; tên lạ → <see cref="La"/>.</summary>
        public static string VietTat(string troop)
        {
            if (string.IsNullOrEmpty(troop)) return ChuaKhai;
            int i = ChiSo(troop);
            return i < 0 ? La : Bang[i][1];
        }

        /// <summary>Vị trí trong bảng (0…<see cref="SoBinhChungCoNhan"/>-1), hay -1 khi không có.
        /// Tab dùng nó để tra màu, nên tên lạ và tên thiếu nhãn đi chung một đường xử lý.</summary>
        public static int ChiSo(string troop)
        {
            if (string.IsNullOrEmpty(troop)) return -1;
            for (int i = 0; i < Bang.Length; i++)
                if (string.Equals(Bang[i][0], troop, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        /// <summary>Tên binh chủng ở vị trí <paramref name="i"/> — để test đối chiếu với bảng mô tả
        /// mà không phải mở bảng ra cho ai sửa.</summary>
        public static string TenTai(int i) => i < 0 || i >= Bang.Length ? null : Bang[i][0];
    }
}
