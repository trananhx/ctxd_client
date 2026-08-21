using System;

namespace Ctxd.Config
{
    /// <summary>Bốn tab của Bàn Công Cụ, theo ĐÚNG thứ tự cửa sổ dựng chúng.
    /// <para>Khai ở đây — lớp thuần C# có test — chứ không khai trong cửa sổ Editor, vì luật "lỗi này
    /// thuộc tab nào" là thứ duy nhất trong việc định tuyến còn kiểm được tự động.</para></summary>
    public enum TabBanCongCu
    {
        /// <summary>Không tab nào nhận: cửa sổ đứng yên tại chỗ.</summary>
        Khong = -1,
        DoiHinh = 0,
        Tuong = 1,
        ManChoi = 2,
        Fx = 3,
    }

    /// <summary>
    /// Bấm một dòng trong khay soát lỗi thì nhảy đi ĐÂU — và ô nhập nào phải tô sáng khi tới nơi.
    ///
    /// <para><b>Vì sao không định tuyến theo mỗi tên file:</b> một file nuôi nhiều tab.
    /// <c>roster.json</c> vừa là nhà của tab Tướng vừa là nơi tab FX gán mã hình, nên lỗi
    /// "ngoại hình '99' không có trong kho art" mà cứ đổ về tab Tướng thì người dùng tới nơi
    /// chỉ thấy một ô chữ trống trơn — chỗ TRA ĐƯỢC mã hình nào có thật lại nằm ở tab FX.
    /// Vì vậy <see cref="Tab"/> hỏi ĐƯỜNG DẪN trước, hỏi tên file sau.</para>
    ///
    /// <para><b>Không khai lại tên trường nào:</b> "trường này có phải mã hình không" hỏi thẳng
    /// <see cref="ConfigSchema"/> qua <see cref="FieldKind.ArtId"/>. Khai thêm một ô mã hình thứ tư
    /// vào bảng mô tả là chỗ này tự định tuyến đúng, không phải sửa gì ở đây.</para>
    /// </summary>
    public static class KhayLoiDinhTuyen
    {
        /// <summary>Tab CHỦ QUẢN của một phát hiện. <see cref="TabBanCongCu.Khong"/> = không đoán ra
        /// (file lạ, phát hiện rỗng) → cửa sổ cứ đứng yên chứ đừng quăng người dùng đi lung tung.</summary>
        public static TabBanCongCu Tab(ConfigIssue issue)
        {
            if (issue == null) return TabBanCongCu.Khong;

            // Đường dẫn đi TRƯỚC tên file — xem ghi chú đầu lớp.
            if (LaTruongMaHinh(TenTruongCuoi(issue.Path))) return TabBanCongCu.Fx;

            // Tên file hỏi hằng số của chính lớp đọc file ấy, không gõ lại chuỗi ở đây.
            string file = issue.File;
            if (string.IsNullOrEmpty(file)) return TabBanCongCu.Khong;
            if (Trung(file, Ctxd.Server.FormationLoader.FileName)) return TabBanCongCu.DoiHinh;
            if (Trung(file, RosterEditModel.FileRoster)) return TabBanCongCu.Tuong;
            // stages.json và MỌI file kịch bản còn lại đều thuộc màn chơi.
            if (file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return TabBanCongCu.ManChoi;
            return TabBanCongCu.Khong;
        }

        /// <summary>Tên trường ở ĐUÔI một đường dẫn: <c>"Generals[0].MainTactic.VisualId"</c> → <c>"VisualId"</c>.
        /// Cắt cả phần chỉ số và phần chú trong ngoặc mà bộ soát lỗi hay gắn kèm cho dễ đọc
        /// (<c>"Stages[2](chibich)"</c> → <c>"Stages"</c>). "" khi không có gì để lấy.</summary>
        public static string TenTruongCuoi(string duong)
        {
            if (string.IsNullOrEmpty(duong)) return "";
            int cham = duong.LastIndexOf('.');
            string cuoi = cham >= 0 ? duong.Substring(cham + 1) : duong;
            int mo = cuoi.IndexOfAny(new[] { '[', '(' });
            if (mo >= 0) cuoi = cuoi.Substring(0, mo);
            return cuoi.Trim();
        }

        /// <summary>Tên này có phải một ô MÃ HÌNH trong bảng mô tả không (<see cref="FieldKind.ArtId"/>).
        /// <para>Quét mọi bảng chứ không riêng bảng tướng: mã hình còn khai được ở chỗ khác, và một
        /// danh sách gõ tay ở đây sẽ lệch với bảng ngay lần bổ sung trường đầu tiên.</para></summary>
        public static bool LaTruongMaHinh(string tenTruong)
        {
            if (string.IsNullOrEmpty(tenTruong)) return false;
            var bang = ConfigSchema.All;
            for (int i = 0; i < bang.Count; i++)
            {
                var f = bang[i].Field(tenTruong);
                if (f != null && f.Kind == FieldKind.ArtId) return true;
            }
            return false;
        }

        /// <summary>
        /// Ô nhập đang vẽ có ĐÚNG là chỗ sai mà khay soát lỗi trỏ tới không.
        ///
        /// <para><paramref name="duongTrongForm"/> là khoá của ô nhập trong form, luôn bắt đầu bằng
        /// một gốc do tab tự đặt (<c>"tuong.Troop"</c>, <c>"the.Locked"</c>,
        /// <c>"kichban.Offense[0].Troop"</c>). <paramref name="duongLoi"/> là
        /// <see cref="ConfigIssue.Path"/>, bắt đầu bằng BẢN GHI trong file
        /// (<c>"Generals[3].Troop"</c>, <c>"Stages[2](chibich).Locked"</c>) hoặc bằng chính trường
        /// ấy khi cả file là một bản ghi (<c>"Offense[0].Troop"</c> của file kịch bản).</para>
        ///
        /// <para>Nên phép so là: bỏ GỐC của form đi rồi hỏi đường lỗi có kết thúc bằng phần còn lại
        /// không. Hai lối đặt tên khác nhau ở đầu nhưng giống hệt nhau ở đuôi, và cái đuôi mới là
        /// thứ chỉ đúng một ô nhập.</para>
        /// </summary>
        public static bool TruongToSang(string duongTrongForm, string duongLoi)
        {
            if (string.IsNullOrEmpty(duongTrongForm) || string.IsNullOrEmpty(duongLoi)) return false;

            int cham = duongTrongForm.IndexOf('.');
            if (cham < 0) return false;                  // mới là cái gốc, chưa trỏ tới ô nào
            string duoi = duongTrongForm.Substring(cham + 1);
            if (duoi.Length == 0) return false;

            if (string.Equals(duongLoi, duoi, StringComparison.OrdinalIgnoreCase)) return true;
            return duongLoi.Length > duoi.Length
                && duongLoi[duongLoi.Length - duoi.Length - 1] == '.'
                && duongLoi.EndsWith(duoi, StringComparison.OrdinalIgnoreCase);
        }

        static bool Trung(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
