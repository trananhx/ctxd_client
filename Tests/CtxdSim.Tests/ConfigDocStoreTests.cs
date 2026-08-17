using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Kho đọc/ghi file cấu hình. Đây là chỗ DUY NHẤT trong công cụ được phép chạm vào đĩa, nên
    /// mọi thứ có thể làm hỏng dữ liệu của chủ dự án đều phải bị chặn ở đây và bị khoá bằng test:
    /// tên file lạ đi ra khỏi thư mục dữ liệu, JSON hỏng đè lên bản đang chạy được, và ghi đè mà
    /// không còn đường lùi.
    /// </summary>
    public class ConfigDocStoreTests
    {
        /// <summary>Thư mục tạm tự dọn — mỗi test một thư mục riêng, chạy song song không đụng nhau.</summary>
        sealed class TempDir : IDisposable
        {
            public readonly string Path;
            public TempDir()
            {
                Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                                              "ctxd_docstore_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path);
            }
            public string File(string ten) => System.IO.Path.Combine(Path, ten);
            public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
        }

        // ---------- 1. đọc ----------

        [Fact]
        public void Doc_File_Khong_Co_Thi_Tra_Ve_Null_Chu_Khong_No()
        {
            using (var t = new TempDir())
                Assert.Null(ConfigDocStore.Read(t.Path, "formations.json"));
        }

        [Fact]
        public void Doc_Lai_Dung_Thu_Vua_Ghi()
        {
            using (var t = new TempDir())
            {
                string json = "{ \"Formations\": [] }";
                Assert.True(ConfigDocStore.Write(t.Path, "formations.json", json, out var loi), loi);
                Assert.Equal(json, ConfigDocStore.Read(t.Path, "formations.json"));
            }
        }

        [Fact]
        public void Doc_Thu_Muc_Trong_Hoac_Khong_Co_Thi_Tra_Ve_Null()
        {
            Assert.Null(ConfigDocStore.Read(null, "formations.json"));
            Assert.Null(ConfigDocStore.Read("", "formations.json"));
            Assert.Null(ConfigDocStore.Read(Path.Combine(Path.GetTempPath(), "ctxd_khong_he_co_" + Guid.NewGuid().ToString("N")),
                                            "formations.json"));
        }

        // ---------- 2. từ chối tên file (bảng) ----------
        //
        //  Cửa sổ công cụ chỉ được phép ghi TRONG thư mục dữ liệu. Một tên file lọt lưới là công cụ
        //  ghi đè được bất cứ file nào trên máy chủ dự án — nên đây là bảng chặn, không phải kiểm tra
        //  cho vui. Đọc cũng chặn y hệt: đọc lén file ngoài rồi hiện lên cửa sổ cũng là rò rỉ.

        [Theory]
        [InlineData(null)]                      // không có tên
        [InlineData("")]                        // rỗng
        [InlineData("   ")]                     // toàn khoảng trắng
        [InlineData("../formations.json")]      // leo ra thư mục cha
        [InlineData("..\\formations.json")]     // leo ra, kiểu Windows
        [InlineData("..")]                      // chính thư mục cha
        [InlineData("sub/formations.json")]     // xuống thư mục con
        [InlineData("sub\\formations.json")]
        [InlineData("/etc/passwd.json")]        // đường tuyệt đối kiểu Unix
        [InlineData("C:\\Windows\\x.json")]     // đường tuyệt đối kiểu Windows
        [InlineData("C:formations.json")]       // đường tương đối THEO Ổ ĐĨA — vẫn đi khỏi thư mục
        [InlineData("formations.txt")]          // không phải .json
        [InlineData("formations")]              // không có đuôi
        [InlineData("formations.json.bak")]     // bản sao lưu: công cụ KHÔNG được ghi đè lên nó
        [InlineData("formations.jsonx")]
        public void Tu_Choi_Ten_File_Nguy_Hiem(string ten)
        {
            using (var t = new TempDir())
            {
                string loi;
                Assert.False(ConfigDocStore.Write(t.Path, ten, "{}", out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));   // từ chối thì phải NÓI RA vì sao
                Assert.Null(ConfigDocStore.Read(t.Path, ten));
                // Và tuyệt đối không được để lại vết gì trong thư mục dữ liệu.
                Assert.Empty(Directory.GetFileSystemEntries(t.Path));
            }
        }

        [Theory]
        [InlineData("formations.json")]
        [InlineData("roster.json")]
        [InlineData("stages.json")]
        [InlineData("stage_khanh-vang.json")]
        [InlineData("STAGE_A.JSON")]            // Windows không phân biệt hoa thường ở đuôi file
        public void Chap_Nhan_Ten_File_Hop_Le(string ten)
        {
            using (var t = new TempDir())
            {
                string loi;
                Assert.True(ConfigDocStore.Write(t.Path, ten, "{}", out loi), loi);
                Assert.True(string.IsNullOrEmpty(loi));
                Assert.Equal("{}", ConfigDocStore.Read(t.Path, ten));
            }
        }

        // ---------- 3. JSON hỏng không bao giờ chạm được vào đĩa ----------

        [Fact]
        public void JSON_Hong_Thi_Tu_Choi_Va_KHONG_Dung_Vao_Ban_Cu()
        {
            using (var t = new TempDir())
            {
                const string cu = "{ \"Formations\": [] }";
                Assert.True(ConfigDocStore.Write(t.Path, "formations.json", cu, out var _));

                string loi;
                Assert.False(ConfigDocStore.Write(t.Path, "formations.json", "{ \"Formations\": [", out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));

                Assert.Equal(cu, ConfigDocStore.Read(t.Path, "formations.json"));
                // Cũng không được sao lưu: .bak sinh ra ở đây là ghi đè mất bản .bak tốt trước đó.
                Assert.False(File.Exists(t.File("formations.json.bak")));
            }
        }

        [Fact]
        public void JSON_Rong_Hoac_Null_Cung_Bi_Tu_Choi()
        {
            using (var t = new TempDir())
            {
                string loi;
                Assert.False(ConfigDocStore.Write(t.Path, "formations.json", null, out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));
                Assert.False(ConfigDocStore.Write(t.Path, "formations.json", "   ", out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));
                Assert.Empty(Directory.GetFileSystemEntries(t.Path));
            }
        }

        // ---------- 4. sao lưu trước khi đè ----------

        [Fact]
        public void Ghi_De_Thi_Sao_Luu_Ban_Cu_Ra_Bak()
        {
            using (var t = new TempDir())
            {
                const string cu = "{ \"Formations\": [] }";
                const string moi = "{ \"Formations\": [ { \"Id\": \"x\", \"Cells\": [] } ] }";
                Assert.True(ConfigDocStore.Write(t.Path, "formations.json", cu, out var _));
                Assert.True(ConfigDocStore.Write(t.Path, "formations.json", moi, out var _2));

                Assert.Equal(moi, ConfigDocStore.Read(t.Path, "formations.json"));
                Assert.Equal(cu, File.ReadAllText(t.File("formations.json.bak")));
            }
        }

        [Fact]
        public void Ghi_Lan_Dau_Thi_Khong_Sinh_Bak_Rong()
        {
            using (var t = new TempDir())
            {
                Assert.True(ConfigDocStore.Write(t.Path, "formations.json", "{}", out var _));
                Assert.False(File.Exists(t.File("formations.json.bak")));
            }
        }

        [Fact]
        public void Bak_Luon_La_Ban_NGAY_TRUOC_Chu_Khong_Phai_Ban_Dau_Tien()
        {
            using (var t = new TempDir())
            {
                Assert.True(ConfigDocStore.Write(t.Path, "roster.json", "{\"Generals\":[]}", out var _));
                Assert.True(ConfigDocStore.Write(t.Path, "roster.json", "{\"Generals\":[1]}", out var _2));
                Assert.True(ConfigDocStore.Write(t.Path, "roster.json", "{\"Generals\":[2]}", out var _3));
                Assert.Equal("{\"Generals\":[1]}", File.ReadAllText(t.File("roster.json.bak")));
            }
        }

        // ---------- 5. thư mục dữ liệu phải CÓ THẬT ----------

        [Fact]
        public void Ghi_Vao_Thu_Muc_Khong_Ton_Tai_Thi_Bao_Loi_Chu_Khong_Tu_Tao()
        {
            // Tự tạo cây thư mục ở một đường dẫn dò sai nghĩa là rải file cấu hình lung tung mà
            // không ai biết, rồi cửa sổ báo "đã lưu" trong khi server vẫn đọc bản cũ.
            string di = Path.Combine(Path.GetTempPath(), "ctxd_khong_he_co_" + Guid.NewGuid().ToString("N"));
            string loi;
            Assert.False(ConfigDocStore.Write(di, "formations.json", "{}", out loi));
            Assert.False(string.IsNullOrWhiteSpace(loi));
            Assert.False(Directory.Exists(di));

            Assert.False(ConfigDocStore.Write(null, "formations.json", "{}", out loi));
            Assert.False(string.IsNullOrWhiteSpace(loi));
        }

        // ---------- 6. WriteFormations ----------

        [Fact]
        public void WriteFormations_Giu_Dinh_Dang_MOI_O_MOT_DONG_Va_Nap_Lai_Duoc()
        {
            using (var t = new TempDir())
            {
                var lib = new FormationLibraryDto();
                lib.Formations.Add(new FormationDto
                {
                    Id = "thu", Name = "Thử",
                    Cells =
                    {
                        new FormationCellDto { X = -1f, Y = 0f, Row = 0 },
                        new FormationCellDto { X = 0f, Y = 0f, Row = 0 },
                        new FormationCellDto { X = 1f, Y = 0f, Row = 0, Troop = "CungBinh" },
                    },
                });

                string loi;
                Assert.True(ConfigDocStore.WriteFormations(t.Path, lib, out loi), loi);

                // Định dạng là MỘT PHẦN CỦA TÍNH NĂNG: chủ dự án sửa file này bằng tay.
                string tren_dia = ConfigDocStore.Read(t.Path, FormationLoader.FileName);
                Assert.Equal(FormationLoader.ToJson(lib), tren_dia);
                Assert.Equal(3, tren_dia.Split('\n').Count(d => d.TrimStart().StartsWith("{ \"X\":")));

                var spec = FormationLoader.Load(t.Path).Get("thu");
                Assert.NotNull(spec);
                Assert.Equal(3, spec.Cells.Count);
            }
        }

        [Fact]
        public void WriteFormations_Thu_Vien_Null_Thi_Tu_Choi()
        {
            using (var t = new TempDir())
            {
                string loi;
                Assert.False(ConfigDocStore.WriteFormations(t.Path, null, out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));
                Assert.Empty(Directory.GetFileSystemEntries(t.Path));
            }
        }

        [Fact]
        public void WriteFormations_Cung_Sao_Luu_Ban_Cu()
        {
            using (var t = new TempDir())
            {
                var lib = new FormationLibraryDto();
                lib.Formations.Add(new FormationDto { Id = "a", Cells = { new FormationCellDto() } });
                Assert.True(ConfigDocStore.WriteFormations(t.Path, lib, out var _));
                string ban_dau = ConfigDocStore.Read(t.Path, FormationLoader.FileName);

                lib.Formations[0].Id = "b";
                Assert.True(ConfigDocStore.WriteFormations(t.Path, lib, out var _2));

                Assert.Equal(ban_dau, File.ReadAllText(t.File(FormationLoader.FileName + ".bak")));
            }
        }

        // ---------- 7. gom cả thư mục cho bộ soát lỗi ----------
        //
        //  Khay soát lỗi của cửa sổ KHÔNG được tự viết luật nào — nó chỉ gom file rồi đưa cho
        //  ConfigValidator. Phần gom nằm ở đây (thuần C#) chứ không nằm trong OnGUI, để test được.

        [Fact]
        public void LoadForValidation_Gom_Dung_Ba_File_Goc_Va_Cac_Kich_Ban()
        {
            using (var t = new TempDir())
            {
                File.WriteAllText(t.File("roster.json"), "{ \"Generals\": [] }");
                File.WriteAllText(t.File("formations.json"), "{ \"Formations\": [ { \"Id\": \"muiten\", \"Cells\": [ { \"X\": 0 } ] } ] }");
                File.WriteAllText(t.File("stages.json"), "{ \"Stages\": [] }");
                File.WriteAllText(t.File("stage_khanhvang.json"), "{ \"Offense\": [], \"Defense\": [] }");

                List<ConfigIssue> hong;
                var input = ConfigDocStore.LoadForValidation(t.Path, null, out hong);

                Assert.Empty(hong);
                Assert.NotNull(input.Roster);
                Assert.NotNull(input.Formations);
                Assert.NotNull(input.Stages);
                Assert.True(input.Scenarios.ContainsKey("stage_khanhvang"));
                Assert.False(input.Scenarios.ContainsKey("roster"));      // ba file gốc KHÔNG phải kịch bản
                Assert.Contains("stage_khanhvang", input.KnownStageFiles);
                Assert.Null(input.KnownVisualIds);                        // null = BỎ QUA kiểm, không phải kho rỗng
            }
        }

        [Fact]
        public void LoadForValidation_File_JSON_Hong_Thanh_Mot_Dong_Loi_Chu_Khong_Nem()
        {
            using (var t = new TempDir())
            {
                File.WriteAllText(t.File("roster.json"), "{ \"Generals\": [");   // hỏng
                File.WriteAllText(t.File("stage_a.json"), "khong phai json");    // hỏng

                List<ConfigIssue> hong;
                var input = ConfigDocStore.LoadForValidation(t.Path, null, out hong);

                Assert.Null(input.Roster);                                // hỏng thì không đưa vào soát
                Assert.Equal(2, hong.Count);
                Assert.All(hong, i => Assert.Equal(IssueLevel.Error, i.Level));
                Assert.Contains(hong, i => i.File == "roster.json");
                Assert.Contains(hong, i => i.File == "stage_a.json");
            }
        }

        [Fact]
        public void LoadForValidation_Thu_Muc_Khong_Co_Thi_Bao_Mot_Dong_Loi_Chu_Khong_Im_Lang()
        {
            // Dò sai thư mục dữ liệu mà khay soát lỗi báo "sạch" là lời nói dối tệ nhất công cụ này
            // có thể nói: người dùng tin là dữ liệu ổn trong khi thật ra chưa hề soát gì.
            string di = Path.Combine(Path.GetTempPath(), "ctxd_khong_he_co_" + Guid.NewGuid().ToString("N"));

            List<ConfigIssue> hong;
            var input = ConfigDocStore.LoadForValidation(di, null, out hong);

            Assert.NotNull(input);
            Assert.Null(input.Roster);
            Assert.Single(hong);
            Assert.Equal(IssueLevel.Error, hong[0].Level);
        }

        // ---------- 8. dữ liệu THẬT vẫn gom được ----------

        [Fact]
        public void LoadForValidation_Doc_Duoc_Thu_Muc_Du_Lieu_THAT()
        {
            string dir = ScenarioLoader.ResolveDataDir();
            Assert.True(Directory.Exists(dir), $"không tìm thấy thư mục dữ liệu: {dir}");

            List<ConfigIssue> hong;
            var input = ConfigDocStore.LoadForValidation(dir, null, out hong);

            Assert.Empty(hong);
            Assert.NotNull(input.Roster);
            Assert.NotNull(input.Formations);
            Assert.NotNull(input.Stages);
            Assert.True(input.Scenarios.Count > 0);
            Assert.Empty(ConfigValidator.Validate(input));
        }
    }
}
