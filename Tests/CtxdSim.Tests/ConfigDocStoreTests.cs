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

        // ---------- 0. dấu nhận dạng file ----------
        //
        //  Trả lời đúng MỘT câu: "kể từ lúc tôi đọc file này, có ai sửa nó từ bên ngoài không?".
        //  Sai ở đây thì cửa sổ khôi phục bản sửa dở rồi bấm Lưu là ĐÈ MẤT việc của người khác.

        [Fact]
        public void Dau_File_Doi_Khi_Noi_Dung_Doi()
        {
            using (var t = new TempDir())
            {
                File.WriteAllText(t.File("formations.json"), "{ \"Formations\": [] }");
                string truoc = ConfigDocStore.DauFile(t.Path, "formations.json");
                Assert.NotEqual("", truoc);
                Assert.Equal(truoc, ConfigDocStore.DauFile(t.Path, "formations.json"));   // đọc lại: y nguyên

                // Đổi ĐỘ DÀI chứ không chỉ nội dung: hai lần ghi liền nhau có thể rơi vào cùng một
                // mốc thời gian trên hệ tệp thô hạt, và dấu này cố ý gộp cả độ dài để bịt khe đó.
                File.WriteAllText(t.File("formations.json"), "{ \"Formations\": [ { \"Id\": \"a\" } ] }");
                Assert.NotEqual(truoc, ConfigDocStore.DauFile(t.Path, "formations.json"));
            }
        }

        [Fact]
        public void Dau_File_Cua_Thu_Khong_Tra_Loi_Duoc_Thi_La_Chuoi_Rong()
        {
            using (var t = new TempDir())
            {
                Assert.Equal("", ConfigDocStore.DauFile(t.Path, "formations.json"));   // chưa có file
                Assert.Equal("", ConfigDocStore.DauFile(t.Path, "../trom.json"));      // tên không hợp lệ
                Assert.Equal("", ConfigDocStore.DauFile("", "formations.json"));
                Assert.Equal("", ConfigDocStore.DauFile(null, "formations.json"));
            }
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

        /// <summary>
        /// Tên THIẾT BỊ của Windows lọt qua cả bốn chốt trên: không có '..', không có dấu ngăn
        /// đường, không có ký tự cấm, đúng đuôi .json. Nhưng <c>CON.json</c> KHÔNG phải một file —
        /// Windows đưa nó vào cái console, nên <c>Write</c> chạy trót lọt, trả về true, mà trên đĩa
        /// không có gì. Đó chính là "báo đã lưu mà chưa lưu", căn bệnh cả công cụ này sinh ra để chữa.
        /// </summary>
        [Theory]
        [InlineData("CON.json")]
        [InlineData("con.json")]                // Windows không phân biệt hoa thường
        [InlineData("NUL.json")]                // tệ nhất: nuốt sạch nội dung, không báo gì
        [InlineData("PRN.json")]
        [InlineData("AUX.json")]
        [InlineData("COM1.json")]
        [InlineData("COM9.json")]
        [InlineData("LPT1.json")]
        [InlineData("CLOCK$.json")]
        [InlineData("con.formations.json")]     // luật xét phần TRƯỚC dấu chấm ĐẦU TIÊN
        public void Tu_Choi_Ten_Trung_THIET_BI_Windows(string ten)
        {
            using (var t = new TempDir())
            {
                string loi;
                Assert.False(ConfigDocStore.Write(t.Path, ten, "{}", out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));
                Assert.Null(ConfigDocStore.Read(t.Path, ten));
                Assert.Empty(Directory.GetFileSystemEntries(t.Path));
            }
        }

        [Theory]
        [InlineData("console.json")]            // chỉ TRÙNG tiền tố, không phải tên thiết bị
        [InlineData("config.json")]
        [InlineData("com.json")]                // COM phải có số đi kèm mới là thiết bị
        [InlineData("nulls.json")]
        public void Ten_Chi_GIONG_Ten_Thiet_Bi_Thi_Van_Ghi_Duoc(string ten)
        {
            using (var t = new TempDir())
            {
                string loi;
                Assert.True(ConfigDocStore.Write(t.Path, ten, "{}", out loi), loi);
                Assert.Equal("{}", ConfigDocStore.Read(t.Path, ten));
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

        // ---------- 4b. ghi NGUYÊN TỬ: qua file tạm rồi mới hoán đổi ----------
        //
        //  `File.WriteAllText` thẳng lên bản gốc là CẮT CỤT file đích ngay khi mở, rồi mới rót nội
        //  dung mới vào. Chết giữa chừng (hết đĩa, mất điện, Unity bị kill) là bản gốc thành file
        //  cụt — mà `Read` từ chối tên `.bak`, nên chính công cụ này không mở lại được bản lùi.

        [Fact]
        public void Ghi_Di_QUA_FILE_TAM_Chu_Khong_Do_Thang_Len_Ban_Goc()
        {
            // Chặn đúng chỗ file tạm rồi bắt Write phải HỎNG: nếu Write còn ghi thẳng vào bản gốc
            // thì nó vẫn thành công và test này đỏ. Nói cách khác, đây là chốt canh CƠ CHẾ, không
            // chỉ canh kết quả.
            using (var t = new TempDir())
            {
                const string cu = "{ \"Formations\": [] }";
                Assert.True(ConfigDocStore.Write(t.Path, "formations.json", cu, out var _));
                Directory.CreateDirectory(t.File("formations.json" + ConfigDocStore.TempSuffix));

                string loi;
                Assert.False(ConfigDocStore.Write(t.Path, "formations.json", "{ \"Formations\": [1] }", out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));
                Assert.Equal(cu, ConfigDocStore.Read(t.Path, "formations.json"));   // bản gốc còn NGUYÊN
            }
        }

        [Fact]
        public void Ghi_Xong_Khong_De_Lai_File_Tam()
        {
            using (var t = new TempDir())
            {
                Assert.True(ConfigDocStore.Write(t.Path, "formations.json", "{}", out var _));
                Assert.True(ConfigDocStore.Write(t.Path, "formations.json", "{ \"a\": 1 }", out var _2));

                Assert.False(File.Exists(t.File("formations.json" + ConfigDocStore.TempSuffix)));
                // Đúng hai thứ trên đĩa: bản thật và bản lùi. Một file tạm sót lại sẽ nằm mãi trong
                // Server/data và làm người đọc thư mục hoang mang.
                Assert.Equal(2, Directory.GetFileSystemEntries(t.Path).Length);
            }
        }

        [Fact]
        public void Ghi_Hong_Thi_DON_SACH_File_Tam()
        {
            using (var t = new TempDir())
            {
                // Đích là một THƯ MỤC trùng tên: File.Exists = false nên đi nhánh đổi tên, và đổi
                // tên đè lên thư mục thì hệ tệp từ chối.
                Directory.CreateDirectory(t.File("formations.json"));

                string loi;
                Assert.False(ConfigDocStore.Write(t.Path, "formations.json", "{}", out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));
                Assert.False(File.Exists(t.File("formations.json" + ConfigDocStore.TempSuffix)));
            }
        }

        [Fact]
        public void Ten_File_Tam_Va_Ten_Ban_Lui_Deu_KHONG_Ghi_De_Duoc()
        {
            // Cả hai đều không kết thúc bằng '.json' nên bị chốt tên chặn — nếu không, công cụ tự
            // đạp lên file tạm của chính lần lưu đang chạy dở.
            using (var t = new TempDir())
            {
                string loi;
                Assert.False(ConfigDocStore.Write(t.Path, "formations.json" + ConfigDocStore.TempSuffix, "{}", out loi));
                Assert.False(ConfigDocStore.Write(t.Path, "formations.json" + ConfigDocStore.BackupSuffix, "{}", out loi));
                Assert.Empty(Directory.GetFileSystemEntries(t.Path));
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

        // ---------- 7b. mở thư viện đội hình ra DTO để sửa ----------

        [Fact]
        public void ReadFormations_Doc_Duoc_Dung_Thu_Tu_Va_Du_Truong()
        {
            using (var t = new TempDir())
            {
                var lib = new FormationLibraryDto();
                lib.Formations.Add(new FormationDto { Id = "a", Name = "A", Cells = { new FormationCellDto { X = 1f, Row = 2 } } });
                lib.Formations.Add(new FormationDto { Id = "b", NormalAtkMult = 1.3, Cells = { new FormationCellDto { Troop = "CungBinh" } } });
                Assert.True(ConfigDocStore.WriteFormations(t.Path, lib, out var _));

                string loi;
                var lai = ConfigDocStore.ReadFormations(t.Path, out loi);

                Assert.True(string.IsNullOrEmpty(loi), loi);
                Assert.Equal(new[] { "a", "b" }, lai.Formations.Select(f => f.Id).ToArray());
                Assert.Equal(1f, lai.Formations[0].Cells[0].X);
                Assert.Equal(2, lai.Formations[0].Cells[0].Row);
                Assert.Equal(1.3, lai.Formations[1].NormalAtkMult);
                Assert.Equal(1.0, lai.Formations[1].NormalDefMult);      // trường bỏ trống về mặc định
                Assert.Equal("CungBinh", lai.Formations[1].Cells[0].Troop);
            }
        }

        [Fact]
        public void ReadFormations_Thieu_File_Hoac_File_Hong_Thi_NOI_RA_Chu_Khong_Tra_Thu_Vien_Rong()
        {
            // Lặng lẽ trả thư viện rỗng nghĩa là tab mở ra trắng trơn, người dùng bấm Lưu một cái
            // là xoá sạch đội hình của cả dự án. Phải nói ra để nơi gọi CHẶN đường Lưu lại.
            using (var t = new TempDir())
            {
                string loi;
                Assert.Null(ConfigDocStore.ReadFormations(t.Path, out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));

                File.WriteAllText(t.File("formations.json"), "{ \"Formations\": [");
                Assert.Null(ConfigDocStore.ReadFormations(t.Path, out loi));
                Assert.False(string.IsNullOrWhiteSpace(loi));
            }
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

        /// <summary>
        /// Mở <c>Server/data/formations.json</c> THẬT rồi ghi lại phải ra ĐÚNG TỪNG KÝ TỰ như cũ.
        /// <para>Đây là chốt canh quan trọng nhất của cả cửa sổ công cụ: người dùng mở tab Đội hình,
        /// sửa một ô rồi bấm Lưu — nếu vòng đọc-ghi làm trôi định dạng thì lần Lưu ĐẦU TIÊN đã viết
        /// lại toàn bộ file người ta gõ tay, và diff của git là 74 dòng đổi cho một ô nhích 0.5.
        /// Chỉ cần thêm một trường KHÔNG-NULLABLE vào <c>FormationDto</c> là chuyện đó xảy ra ngay,
        /// nên phải khoá bằng test chứ không phải bằng một lần chạy tay thấy giống.</para>
        /// <para>Ghi ra thư mục TẠM chứ tuyệt đối không đụng vào <c>Server/data</c> — bộ test không
        /// được để lại vết trên dữ liệu thật của chủ dự án.</para>
        /// </summary>
        [Fact]
        public void Mo_Roi_Ghi_Lai_formations_json_THAT_Ra_Dung_Tung_Ky_Tu()
        {
            string thatDir = ScenarioLoader.ResolveDataDir();
            string that = Path.Combine(thatDir, FormationLoader.FileName);
            Assert.True(File.Exists(that), $"không tìm thấy {that}");
            string goc = File.ReadAllText(that);

            string loi;
            var lib = ConfigDocStore.ReadFormations(thatDir, out loi);
            Assert.True(lib != null, loi);
            Assert.True(lib.Formations.Count >= 4, "thư viện thật phải có ít nhất 4 đội hình preset");

            using (var t = new TempDir())
            {
                Assert.True(ConfigDocStore.WriteFormations(t.Path, lib, out loi), loi);
                Assert.Equal(goc, File.ReadAllText(t.File(FormationLoader.FileName)));
            }
        }

        /// <summary>Cùng chốt canh trên, nhưng đi qua <see cref="FormationEditModel"/> — tức đúng
        /// đường mà tab Đội hình dùng: mở một đội hình ra mô hình, không sửa gì, rồi ghi lại.</summary>
        [Fact]
        public void Mo_Qua_Mo_Hinh_Sua_Roi_Ghi_Lai_Cung_KHONG_Lam_Troi_Dinh_Dang()
        {
            string thatDir = ScenarioLoader.ResolveDataDir();
            string goc = File.ReadAllText(Path.Combine(thatDir, FormationLoader.FileName));

            string loi;
            var lib = ConfigDocStore.ReadFormations(thatDir, out loi);
            Assert.True(lib != null, loi);

            // Mở TỪNG đội hình qua mô hình rồi trả về chỗ cũ — không sửa gì thì file phải y nguyên.
            for (int i = 0; i < lib.Formations.Count; i++)
                lib.Formations[i] = FormationEditModel.Open(lib.Formations[i]).ToDto();

            using (var t = new TempDir())
            {
                Assert.True(ConfigDocStore.WriteFormations(t.Path, lib, out loi), loi);
                Assert.Equal(goc, File.ReadAllText(t.File(FormationLoader.FileName)));
            }
        }

        // ---------- "file có bị sửa từ bên ngoài không" ----------

        /// <summary>Câu hỏi phải hỏi ngay TRƯỚC MỖI LẦN GHI, không riêng lúc khôi phục phiên: bàn công
        /// cụ có tới hai tab mở được cùng một file, nên "ai đó vừa sửa file" còn có nghĩa là CHÍNH cửa
        /// sổ này ở tab bên cạnh.</summary>
        [Fact]
        public void Bao_Dung_Khi_File_Bi_Sua_Tu_Ben_Ngoai()
        {
            using (var t = new TempDir())
            {
                string loi;
                Assert.True(ConfigDocStore.Write(t.Path, "x.json", "{ \"a\": 1 }", out loi), loi);
                string dau = ConfigDocStore.DauFile(t.Path, "x.json");

                Assert.False(ConfigDocStore.FileDaDoiTuLucNap(t.Path, "x.json", dau));

                // Ai đó ghi đè (độ dài đổi → dấu đổi, không phụ thuộc độ mịn của đồng hồ hệ tệp).
                File.WriteAllText(t.File("x.json"), "{ \"a\": 1, \"b\": 22222 }");
                Assert.True(ConfigDocStore.FileDaDoiTuLucNap(t.Path, "x.json", dau));
            }
        }

        /// <summary>Lúc nạp CHƯA CÓ file (dấu = "") mà nay đã có: vẫn là "đã đổi", vì lần ghi tới sẽ
        /// đè lên một file ta chưa hề đọc.</summary>
        [Fact]
        public void File_Moi_Xuat_Hien_Cung_Tinh_La_Da_Doi()
        {
            using (var t = new TempDir())
            {
                Assert.Equal("", ConfigDocStore.DauFile(t.Path, "chua_co.json"));
                Assert.False(ConfigDocStore.FileDaDoiTuLucNap(t.Path, "chua_co.json", ""));

                string loi;
                ConfigDocStore.Write(t.Path, "chua_co.json", "{}", out loi);
                Assert.True(ConfigDocStore.FileDaDoiTuLucNap(t.Path, "chua_co.json", ""));
            }
        }

        // ---------- ba file gốc ----------

        /// <summary>Id màn chơi TRỞ THÀNH tên file, nên luật đặt Id phải biết ba cái tên này — hỏi ở
        /// đây chứ không chép chúng sang chỗ khác.</summary>
        [Fact]
        public void Ba_File_Goc_Nhan_Dien_Duoc_Va_Khong_Sua_Duoc_Tu_Ngoai()
        {
            Assert.True(ConfigDocStore.LaFileGoc("roster.json"));
            Assert.True(ConfigDocStore.LaFileGoc("STAGES.JSON"));        // không phân biệt hoa thường
            Assert.True(ConfigDocStore.LaFileGoc(FormationLoader.FileName));
            Assert.False(ConfigDocStore.LaFileGoc("stage_quando.json"));

            var a = ConfigDocStore.TenBaFileGoc();
            Assert.Equal(3, a.Length);
            a[0] = "phá";                                               // trả BẢN SAO, không phải mảng sống
            Assert.True(ConfigDocStore.LaFileGoc("roster.json"));
        }
    }
}
