using System;
using System.IO;
using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>
    /// Luật cho tính năng "chọn thư mục dữ liệu" của Bàn Công Cụ.
    ///
    /// <para>Toàn bộ giá trị của mấy hàm này nằm ở chỗ <b>chuẩn hoá đường dẫn</b>. Hộp thoại chọn
    /// thư mục của Unity trả về đường dẫn dùng gạch xuôi và đôi khi có gạch cuối; hàm dò tự động lại
    /// dựng đường bằng <c>Path.Combine</c> nên dùng gạch ngược và không gạch cuối. So thẳng hai chuỗi
    /// ấy là <b>cùng một thư mục nhưng bị kết luận là khác nhau</b> — và tool sẽ dán chữ "(khác mặc
    /// định)" vĩnh viễn dù người dùng đang đứng đúng chỗ mặc định.</para>
    /// </summary>
    public class ThuMucDuLieuTests
    {
        // ── Chuẩn hoá ────────────────────────────────────────────────────────────

        [Fact]
        public void Chuan_Hoa_BO_Gach_Cuoi()
        {
            string co = ThuMucDuLieu.ChuanHoa(@"C:\du_an\Server\data\");
            string khong = ThuMucDuLieu.ChuanHoa(@"C:\du_an\Server\data");
            Assert.Equal(khong, co);
            Assert.False(co.EndsWith(Path.DirectorySeparatorChar.ToString()), "vẫn còn gạch cuối");
        }

        [Fact]
        public void Chuan_Hoa_Doi_Gach_Xuoi_Thanh_Gach_Cua_He_Dieu_Hanh()
        {
            // Hộp thoại của Unity trả gạch XUÔI, Path.Combine dựng gạch NGƯỢC.
            Assert.Equal(ThuMucDuLieu.ChuanHoa(@"C:\du_an\Server\data"),
                         ThuMucDuLieu.ChuanHoa("C:/du_an/Server/data"));
        }

        [Fact]
        public void Chuan_Hoa_GIU_Gach_Cua_Goc_O_Dia()
        {
            // "C:\" mà cắt gạch cuối thành "C:" là đổi nghĩa: "C:" là thư mục ĐANG ĐỨNG của ổ C,
            // không phải gốc ổ C.
            string goc = ThuMucDuLieu.ChuanHoa(@"C:\");
            Assert.EndsWith(Path.DirectorySeparatorChar.ToString(), goc);
        }

        [Fact]
        public void Chuan_Hoa_Giai_Quyet_Duong_Vong()
        {
            Assert.Equal(ThuMucDuLieu.ChuanHoa(@"C:\du_an\Server\data"),
                         ThuMucDuLieu.ChuanHoa(@"C:\du_an\Assets\..\Server\.\data"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Chuan_Hoa_Voi_Rong_Thi_Ra_Rong_Chu_Khong_No(string vao)
        {
            Assert.Equal("", ThuMucDuLieu.ChuanHoa(vao));
        }

        [Fact]
        public void Chuan_Hoa_Duong_Dan_HONG_Thi_Ra_Rong_Chu_Khong_No()
        {
            // Người dùng gõ tay vào ô, hoặc dán nhầm. Ném lỗi ở đây là cửa sổ Editor vỡ giữa lúc vẽ.
            Assert.Equal("", ThuMucDuLieu.ChuanHoa("C:\\du_an\\<>|\0"));
        }

        // ── So sánh ──────────────────────────────────────────────────────────────

        [Fact]
        public void Cung_Mot_Cho_Bo_Qua_Gach_Cuoi_Kieu_Gach_Va_Hoa_Thuong()
        {
            Assert.True(ThuMucDuLieu.CungMotCho(@"C:\du_an\Server\data", @"C:\du_an\Server\data\"));
            Assert.True(ThuMucDuLieu.CungMotCho(@"C:\du_an\Server\data", "C:/du_an/Server/data"));
            // Windows không phân biệt hoa thường — đây là hệ điều hành công cụ này chạy.
            Assert.True(ThuMucDuLieu.CungMotCho(@"C:\Du_An\SERVER\Data", @"C:\du_an\server\data"));
        }

        [Fact]
        public void Cung_Mot_Cho_Voi_Hai_Thu_Muc_KHAC_Nhau_Thi_False()
        {
            Assert.False(ThuMucDuLieu.CungMotCho(@"C:\du_an\Server\data", @"C:\du_an\Server\data2"));
            Assert.False(ThuMucDuLieu.CungMotCho(@"C:\du_an\Server\data", @"D:\du_an\Server\data"));
        }

        [Fact]
        public void Cung_Mot_Cho_Voi_Rong_Thi_Chi_Bang_Rong()
        {
            Assert.True(ThuMucDuLieu.CungMotCho(null, ""));
            Assert.False(ThuMucDuLieu.CungMotCho(null, @"C:\du_an"));
        }

        // ── Kiểm thư mục ─────────────────────────────────────────────────────────

        [Fact]
        public void Chua_Chon_Gi_Thi_Noi_Ro_La_Chua_Chon()
        {
            string ly_do = ThuMucDuLieu.LyDoKhongDungDuoc("");
            Assert.NotNull(ly_do);
            Assert.Contains("chưa chọn", ly_do);
        }

        [Fact]
        public void Thu_Muc_Khong_Ton_Tai_Thi_Noi_Ro_Va_NEU_Duong_Dan()
        {
            string bia = Path.Combine(Path.GetTempPath(), "ctxd_khong_co_" + Guid.NewGuid().ToString("N"));
            string ly_do = ThuMucDuLieu.LyDoKhongDungDuoc(bia);
            Assert.NotNull(ly_do);
            Assert.Contains(bia, ly_do);   // nêu đường dẫn ra, đừng bắt người dùng đoán
        }

        [Fact]
        public void Thu_Muc_Co_That_Thi_Dung_Duoc()
        {
            string d = TaoThuMucTam();
            try { Assert.Null(ThuMucDuLieu.LyDoKhongDungDuoc(d)); }
            finally { Directory.Delete(d, true); }
        }

        [Fact]
        public void Tro_Vao_Mot_FILE_Chu_Khong_Phai_Thu_Muc_Thi_Bi_Bat()
        {
            string d = TaoThuMucTam();
            try
            {
                string f = Path.Combine(d, "roster.json");
                File.WriteAllText(f, "{}");
                Assert.NotNull(ThuMucDuLieu.LyDoKhongDungDuoc(f));
            }
            finally { Directory.Delete(d, true); }
        }

        // ── Nhận diện thư mục có dữ liệu ─────────────────────────────────────────

        [Fact]
        public void Thu_Muc_TRONG_Thi_Bao_La_Chua_Co_File_Config()
        {
            string d = TaoThuMucTam();
            try { Assert.False(ThuMucDuLieu.CoFileConfig(d)); }
            finally { Directory.Delete(d, true); }
        }

        [Theory]
        [InlineData("formations.json")]
        [InlineData("roster.json")]
        [InlineData("stages.json")]
        [InlineData("scenario.json")]
        public void Chi_Can_MOT_File_Quen_Mat_La_Nhan_Ra_Thu_Muc_Du_Lieu(string ten)
        {
            string d = TaoThuMucTam();
            try
            {
                File.WriteAllText(Path.Combine(d, ten), "{}");
                Assert.True(ThuMucDuLieu.CoFileConfig(d));
            }
            finally { Directory.Delete(d, true); }
        }

        // ── Khoá ghi nhớ ─────────────────────────────────────────────────────────

        /// <summary>
        /// Khoá phải ỔN ĐỊNH giữa các lần chạy. Đây KHÔNG phải chuyện lý thuyết:
        /// <c>string.GetHashCode()</c> trong .NET Core được xáo trộn theo từng tiến trình, nên lấy nó
        /// làm khoá thì mỗi lần mở Unity là một khoá khác — người dùng chọn thư mục xong, đóng Unity,
        /// mở lại và thấy nó quay về mặc định mà không hiểu vì sao.
        /// </summary>
        [Fact]
        public void Khoa_Nho_ON_DINH_Qua_Nhieu_Lan_Goi()
        {
            string a = ThuMucDuLieu.KhoaNho(@"D:\Unity Training\ctxd_client\Assets");
            string b = ThuMucDuLieu.KhoaNho(@"D:\Unity Training\ctxd_client\Assets");
            Assert.Equal(a, b);
            Assert.NotEmpty(a);
        }

        [Fact]
        public void Khoa_Nho_Khac_Nhau_Cho_Hai_Du_An_Khac_Nhau()
        {
            Assert.NotEqual(ThuMucDuLieu.KhoaNho(@"D:\du_an_1\Assets"),
                            ThuMucDuLieu.KhoaNho(@"D:\du_an_2\Assets"));
        }

        [Fact]
        public void Khoa_Nho_Coi_Hai_Cach_Viet_Cua_CUNG_Du_An_La_Mot()
        {
            // Cùng dự án mà ra hai khoá thì lựa chọn của người dùng bốc hơi tuỳ theo Unity trả
            // đường dẫn kiểu nào.
            Assert.Equal(ThuMucDuLieu.KhoaNho(@"D:\du_an\Assets"),
                         ThuMucDuLieu.KhoaNho("D:/du_an/Assets/"));
        }

        static string TaoThuMucTam()
        {
            string d = Path.Combine(Path.GetTempPath(), "ctxd_tmdl_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }
    }
}
