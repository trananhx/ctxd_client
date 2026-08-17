using System.Collections.Generic;
using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>Bộ soát lỗi — liều thuốc cho căn bệnh fallback im lặng của ScenarioLoader.</summary>
    public class ConfigValidatorTests
    {
        [Fact]
        public void Goi_Y_Bat_Duoc_Loi_Go_Sai_Gan_Giong()
        {
            var troops = new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" };
            Assert.Equal("ThuongBinh", Suggest.Closest("ThuongBin", troops));
            Assert.Equal("ThuongBinh", Suggest.Closest("thuongbinh", troops));
            Assert.Equal("CungBinh", Suggest.Closest("CungBjnh", troops));
        }

        [Fact]
        public void Goi_Y_Im_Lang_Khi_Go_Qua_Xa()
        {
            var troops = new[] { "KyBinh", "ThuongBinh" };
            Assert.Null(Suggest.Closest("con voi bay", troops));
            Assert.Null(Suggest.Closest("", troops));
            Assert.Null(Suggest.Closest("KyBinh", new string[0]));
        }

        [Fact]
        public void BoBinh_Duoc_Goi_Y_Thanh_ThuongBinh()
        {
            // Bẫy kinh điển của dự án: TroopType KHÔNG có BoBinh.
            var troops = new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" };
            Assert.Equal("ThuongBinh", Suggest.Closest("BoBinh", troops));
        }
    }
}
