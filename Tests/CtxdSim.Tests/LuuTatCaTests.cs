using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>
    /// Luật cho nút "Lưu tất cả" ở trang chào: hai tab cùng sửa dở MỘT file thì không ghi gì hết.
    ///
    /// <para>Cái được canh ở đây là một ranh giới hẹp. Chặn quá tay thì nút "Lưu tất cả" gần như
    /// không dùng được (tab Tướng và tab FX bình thường vẫn cùng trỏ vào roster.json, chỉ là không
    /// cùng lúc dở). Chặn thiếu thì ghi được một nửa rồi mới kêu, để người dùng ở trạng thái nửa vời
    /// mà chính họ không hiểu vì sao.</para>
    /// </summary>
    public class LuuTatCaTests
    {
        static LuuTatCa.TabDangDo Tab(string ten, params string[] file)
            => new LuuTatCa.TabDangDo(ten, file);

        [Fact]
        public void Khong_Tab_Nao_Do_Hoac_Chi_Mot_Tab_Do_Thi_Cu_Luu()
        {
            Assert.Null(LuuTatCa.VaCham(null));
            Assert.Null(LuuTatCa.VaCham(new LuuTatCa.TabDangDo[0]));
            Assert.Null(LuuTatCa.VaCham(new[] { Tab("Tướng", "roster.json") }));
        }

        [Fact]
        public void Cac_Tab_Ghi_File_KHAC_Nhau_Thi_Luu_Duoc_Het()
        {
            var ket = LuuTatCa.VaCham(new[]
            {
                Tab("Xếp Đội Hình", "formations.json"),
                Tab("Tướng", "roster.json"),
                Tab("Màn Chơi", "stages.json", "stage_a.json"),
            });
            Assert.Null(ket);
        }

        [Fact]
        public void Hai_Tab_Cung_Ghi_Mot_File_Thi_CHAN_Va_Noi_Ro_Ca_Hai_Ten()
        {
            string ket = LuuTatCa.VaCham(new[]
            {
                Tab("Tướng", "roster.json"),
                Tab("FX", "roster.json"),
            });

            Assert.NotNull(ket);
            Assert.Contains("roster.json", ket);
            Assert.Contains("Tướng", ket);
            Assert.Contains("FX", ket);
            // Phải nói ĐƯỢC PHẢI LÀM GÌ, không chỉ nói "không lưu được".
            Assert.Contains("Nạp lại từ đĩa", ket);
        }

        /// <summary>
        /// Tab Màn Chơi ghi tới hai file, nên nó đụng được với tab Tướng qua file KỊCH BẢN trong khi
        /// stages.json chẳng liên quan gì. Câu báo phải chỉ đúng file đụng, không lôi file vô can vào.
        /// </summary>
        [Fact]
        public void Chi_Neu_File_THAT_SU_Dung_Do_Khong_Lôi_File_Vo_Can_Vao()
        {
            string ket = LuuTatCa.VaCham(new[]
            {
                Tab("Màn Chơi", "stages.json", "stage_khanhvang.json"),
                Tab("Tướng", "stage_khanhvang.json"),
            });

            Assert.NotNull(ket);
            Assert.Contains("stage_khanhvang.json", ket);
            Assert.DoesNotContain("stages.json ←", ket);   // file vô can không được nêu như chỗ đụng
        }

        [Fact]
        public void Ba_Tab_Cung_Mot_File_Thi_Neu_Du_Ba_Ten()
        {
            string ket = LuuTatCa.VaCham(new[]
            {
                Tab("Tướng", "roster.json"),
                Tab("FX", "roster.json"),
                Tab("Màn Chơi", "roster.json"),
            });

            Assert.NotNull(ket);
            Assert.Contains("Tướng", ket);
            Assert.Contains("FX", ket);
            Assert.Contains("Màn Chơi", ket);
        }

        [Fact]
        public void Ten_File_Khong_Phan_Biet_Hoa_Thuong()
        {
            // Windows coi Roster.json và roster.json là MỘT. Không so kiểu ấy thì đụng độ lọt lưới
            // trên đúng cái máy mà công cụ này chạy.
            Assert.NotNull(LuuTatCa.VaCham(new[]
            {
                Tab("Tướng", "roster.json"),
                Tab("FX", "ROSTER.JSON"),
            }));
        }

        [Fact]
        public void Tab_Khai_Trung_File_Cua_Chinh_No_Thi_KHONG_Phai_Dung_Do()
        {
            // Một tab tự ghi cùng file hai lần không phải va chạm — nó có duy nhất một bản dữ liệu.
            Assert.Null(LuuTatCa.VaCham(new[]
            {
                Tab("Màn Chơi", "stages.json", "stages.json"),
                Tab("Tướng", "roster.json"),
            }));
        }

        [Fact]
        public void Tab_Chua_Ghi_File_Nao_Thi_Bo_Qua()
        {
            // Tab Màn Chơi lúc chỉ sửa mỗi cái thẻ thì không đụng tới file kịch bản; lúc chưa mở được
            // gì thì không ghi file nào cả. Cả hai đều không được tính là va chạm.
            Assert.Null(LuuTatCa.VaCham(new[]
            {
                Tab("Màn Chơi"),
                Tab("Tướng", "roster.json"),
            }));
            Assert.Null(LuuTatCa.VaCham(new[]
            {
                Tab("Màn Chơi", null, ""),
                Tab("Tướng", "roster.json"),
            }));
        }
    }
}
