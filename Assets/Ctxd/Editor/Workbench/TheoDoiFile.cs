using UnityEditor;
using UnityEngine;
using Ctxd.Config;

namespace Ctxd.EditorTools
{
    /// <summary>
    /// Canh chừng MỘT file bị sửa từ bên ngoài cửa sổ.
    ///
    /// <para><b>Vì sao cần:</b> mỗi tab chỉ đọc file đúng một lần rồi giữ bản trong RAM. Ai đó chạy
    /// <c>genformations</c>, <c>git checkout</c>, hay chỉ là sửa bằng Notepad — tab vẫn bày ra bản
    /// cũ như không có gì xảy ra, và lần bấm Lưu tiếp theo sẽ đè lên. Chốt chặn lúc GHI đã có (xem
    /// <see cref="ConfigDocStore.FileDaDoiTuLucNap"/>) nhưng nó chỉ chặn được sau khi người ta đã
    /// sửa xong xuôi trên một bản lỗi thời — biết sớm hơn thì đỡ mất công hơn nhiều.</para>
    ///
    /// <para><b>Hai điều phải giữ:</b> (a) chỉ hỏi đĩa ở sự kiện <c>Layout</c> và cách quãng, chứ
    /// không phải mỗi lần vẽ — nạp lại giữa Layout và Repaint của cùng một frame là số ô vẽ ra đổi
    /// ngay giữa chừng; (b) mỗi lần file đổi chỉ báo ĐÚNG MỘT LẦN, không thì lời cảnh báo bật lại
    /// mỗi giây và người dùng không tắt nổi.</para>
    /// </summary>
    sealed class TheoDoiFile
    {
        /// <summary>Cách quãng giữa hai lần hỏi đĩa (giây). Đủ nhanh để người dùng thấy gần như tức
        /// thì, đủ thưa để không phải một cú <c>stat</c> mỗi khung hình.</summary>
        const double NhipHoi = 1.0;

        double _lanHoi = -1000.0;

        /// <summary>Dấu file mà ta ĐÃ báo rồi. Giữ để một lần sửa không bị kêu đi kêu lại.</summary>
        string _dauDaBao = "";

        /// <summary>Quên mọi lời đã báo. Gọi mỗi khi tab vừa đọc hoặc ghi file — kể từ đó bản trong
        /// RAM lại khớp với đĩa, nên lần đổi kế tiếp là một lần đổi MỚI và đáng báo lại.</summary>
        public void DatLai() => _dauDaBao = "";

        /// <summary>
        /// Dấu MỚI của file nếu nó vừa bị sửa từ bên ngoài kể từ <paramref name="dauLucNap"/> và ta
        /// chưa báo về chính lần sửa ấy; <c>null</c> trong mọi trường hợp còn lại (kể cả khi chưa tới
        /// nhịp hỏi đĩa).
        /// <para>Gọi xong coi như ĐÃ BÁO: lần gọi sau với cùng một dấu sẽ trả <c>null</c>.</para>
        /// </summary>
        public string DaDoi(string dir, string file, string dauLucNap)
        {
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file)) return null;
            if (Event.current == null || Event.current.type != EventType.Layout) return null;
            if (EditorApplication.timeSinceStartup - _lanHoi < NhipHoi) return null;
            _lanHoi = EditorApplication.timeSinceStartup;

            string dau = ConfigDocStore.DauFile(dir, file);
            if (string.Equals(dau, dauLucNap ?? "", System.StringComparison.Ordinal)) return null;
            if (string.Equals(dau, _dauDaBao, System.StringComparison.Ordinal)) return null;

            _dauDaBao = dau;
            return dau;
        }

        /// <summary>Câu báo dùng chung cho mọi tab, khi file đổi mà người dùng ĐANG có sửa đổi chưa
        /// lưu — lúc đó tuyệt đối không được tự nạp lại đè lên việc của họ.</summary>
        public static string CauCanhBao(string file)
            => $"File \"{file}\" trên đĩa VỪA BỊ SỬA TỪ BÊN NGOÀI (lệnh dòng lệnh, git, Notepad, hay một "
             + "tab khác của chính cửa sổ này).\n\n"
             + "Bản đang hiện trên màn hình là bản CŨ cộng với thay đổi chưa lưu của bạn. Bấm Lưu bây "
             + "giờ sẽ bị từ chối để khỏi xoá mất việc của bên kia.\n\n"
             + "Xong việc đang làm thì bấm \"Nạp lại từ đĩa\" để lấy bản mới.";
    }
}
