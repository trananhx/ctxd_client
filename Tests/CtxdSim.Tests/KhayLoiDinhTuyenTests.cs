using System.Linq;
using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>
    /// Bấm một dòng trong khay soát lỗi phải tới ĐÚNG tab và ĐÚNG ô nhập.
    ///
    /// <para>Đây là mắt xích cuối của cả bộ soát lỗi: bắt được lỗi mà chỉ sai chỗ thì người dùng vẫn
    /// phải tự mò, và cái họ mò ra rất có thể là một chỗ khác trông giông giống.</para>
    /// </summary>
    public class KhayLoiDinhTuyenTests
    {
        static ConfigIssue Loi(string file, string path)
            => new ConfigIssue { Level = IssueLevel.Error, File = file, Path = path, Message = "…" };

        // ---------- 1. đường dẫn đi TRƯỚC tên file ----------

        /// <summary>Lỗi mã hình nằm trong roster.json — nhà của tab Tướng — nhưng chỗ TRA ĐƯỢC mã nào
        /// có thật lại ở tab FX. Đây chính là ca mà lối định tuyến "theo mỗi tên file" làm sai.</summary>
        [Theory]
        [InlineData("roster.json", "Generals[0].VisualId")]
        [InlineData("roster.json", "Generals[3].LowHpVisualId")]
        [InlineData("stage_chibich.json", "Offense[1].LastRowMiddleVisualId")]
        public void Loi_Ma_Hinh_Nhay_Sang_Tab_FX_Du_Nam_O_File_Nao(string file, string path)
            => Assert.Equal(TabBanCongCu.Fx, KhayLoiDinhTuyen.Tab(Loi(file, path)));

        [Theory]
        [InlineData("formations.json", "Formations[2](muiten).Cells[3].Troop", TabBanCongCu.DoiHinh)]
        [InlineData("roster.json", "Generals[0].Troop", TabBanCongCu.Tuong)]
        [InlineData("stages.json", "Stages[1](chibich).Terrain", TabBanCongCu.ManChoi)]
        [InlineData("stage_chibich.json", "Offense[0].Troop", TabBanCongCu.ManChoi)]
        [InlineData("scenario.json", "Terrain", TabBanCongCu.ManChoi)]
        public void Con_Lai_Van_Dinh_Tuyen_Theo_File(string file, string path, TabBanCongCu mong)
            => Assert.Equal(mong, KhayLoiDinhTuyen.Tab(Loi(file, path)));

        [Theory]
        [InlineData(null, "")]
        [InlineData("", "Generals[0].Troop")]
        [InlineData("ghi_chu.txt", "gì đó")]
        public void Khong_Doan_Ra_Thi_DUNG_YEN(string file, string path)
            => Assert.Equal(TabBanCongCu.Khong, KhayLoiDinhTuyen.Tab(Loi(file, path)));

        [Fact]
        public void Phat_Hien_Rong_Khong_Lam_No()
            => Assert.Equal(TabBanCongCu.Khong, KhayLoiDinhTuyen.Tab(null));

        /// <summary>Thứ tự bốn tab trong cửa sổ PHẢI khớp với enum này — cửa sổ dùng thẳng số ở đây
        /// làm chỉ số mảng tab.</summary>
        [Fact]
        public void Bon_Tab_Danh_So_0_Den_3()
        {
            Assert.Equal(0, (int)TabBanCongCu.DoiHinh);
            Assert.Equal(1, (int)TabBanCongCu.Tuong);
            Assert.Equal(2, (int)TabBanCongCu.ManChoi);
            Assert.Equal(3, (int)TabBanCongCu.Fx);
            Assert.Equal(-1, (int)TabBanCongCu.Khong);
        }

        // ---------- 2. "trường này là mã hình" đọc từ BẢNG MÔ TẢ ----------

        /// <summary>Không gõ tay một tên trường nào: khai thêm một ô mã hình vào bảng mô tả là chỗ
        /// định tuyến tự biết. Test này ĐỎ ngay nếu ai đó chép danh sách tên ra đây.</summary>
        [Fact]
        public void Truong_Ma_Hinh_Lay_Dung_Bang_Mo_Ta()
        {
            var trongBang = ConfigSchema.All
                .SelectMany(s => s.Fields)
                .Where(f => f.Kind == FieldKind.ArtId)
                .Select(f => f.Name)
                .Distinct(System.StringComparer.OrdinalIgnoreCase)
                .ToArray();

            Assert.NotEmpty(trongBang);
            foreach (var ten in trongBang) Assert.True(KhayLoiDinhTuyen.LaTruongMaHinh(ten), ten);
        }

        [Theory]
        [InlineData("Troop")]
        [InlineData("Id")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("KhongCoTruongNayDau")]
        public void Truong_KHAC_Khong_Bi_Nham_La_Ma_Hinh(string ten)
            => Assert.False(KhayLoiDinhTuyen.LaTruongMaHinh(ten));

        [Theory]
        [InlineData("Generals[0].VisualId", "VisualId")]
        [InlineData("Stages[2](chibich)", "Stages")]
        [InlineData("Terrain", "Terrain")]
        [InlineData("MainTactic.Program[0].Scope", "Scope")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void Ten_Truong_Cuoi_Cat_Dung_Phan_Chi_So(string duong, string mong)
            => Assert.Equal(mong, KhayLoiDinhTuyen.TenTruongCuoi(duong));

        // ---------- 3. tô sáng ĐÚNG một ô nhập ----------
        //
        //  Form đặt tên ô theo GỐC của tab ("tuong.…"), bộ soát lỗi đặt tên theo BẢN GHI trong file
        //  ("Generals[3].…"). Hai lối khác nhau ở đầu, giống hệt nhau ở đuôi.

        [Theory]
        [InlineData("tuong.Troop", "Generals[3].Troop")]
        [InlineData("tuong.MainTactic.Program[0].Scope", "Generals[3].MainTactic.Program[0].Scope")]
        [InlineData("the.Locked", "Stages[2](chibich).Locked")]
        [InlineData("kichban.Terrain", "Terrain")]
        [InlineData("kichban.Offense[0].Troop", "Offense[0].Troop")]
        public void To_Sang_Dung_O_Nhap_Ma_Khay_Loi_Tro_Toi(string trongForm, string duongLoi)
            => Assert.True(KhayLoiDinhTuyen.TruongToSang(trongForm, duongLoi));

        [Theory]
        // Cùng tên trường nhưng KHÁC phe — tô nhầm là chỉ người ta sửa nhầm quân.
        [InlineData("kichban.Defense[0].Troop", "Offense[0].Troop")]
        // Trùng đuôi nhưng lệch một tầng.
        [InlineData("tuong.TacticVariants[0].Power", "Generals[0].MainTactic.Power")]
        [InlineData("tuong.Troop", "Generals[3].TroopCapacity")]
        // Mới là cái gốc, chưa trỏ tới ô nào.
        [InlineData("tuong", "Generals[3].Troop")]
        [InlineData("", "Generals[3].Troop")]
        [InlineData("tuong.Troop", "")]
        [InlineData("tuong.Troop", null)]
        [InlineData(null, "Generals[3].Troop")]
        public void KHONG_To_Sang_Cho_Khac(string trongForm, string duongLoi)
            => Assert.False(KhayLoiDinhTuyen.TruongToSang(trongForm, duongLoi));

        /// <summary>Đuôi phải cắt đúng ở dấu chấm: "Troop" không được khớp với "…MaxTroop".</summary>
        [Fact]
        public void Duoi_Phai_Cat_Dung_O_Dau_Cham()
        {
            Assert.False(KhayLoiDinhTuyen.TruongToSang("tuong.Troop", "Generals[0].MaxTroop"));
            Assert.True(KhayLoiDinhTuyen.TruongToSang("tuong.Troop", "Generals[0].Troop"));
        }
    }
}
