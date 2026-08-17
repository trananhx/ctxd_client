using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Chốt canh cho phần Editor — nơi <c>dotnet test</c> không với tới được vì mã <c>OnGUI</c> cần
    /// cả Unity mới chạy. Hai loại canh ở đây đều là canh GIÁN TIẾP: hoặc kiểm bảng thuần C# mà tab
    /// buộc phải dùng, hoặc quét thẳng mã nguồn của tab.
    /// </summary>
    public class WorkbenchGuardTests
    {
        /// <summary>Gốc repo, suy từ thư mục dữ liệu thật (&lt;gốc&gt;/Server/data) — cùng cách các
        /// test khác trong bộ này đã dựa vào bố cục repo.</summary>
        static string GocRepo()
        {
            var d = new DirectoryInfo(ScenarioLoader.ResolveDataDir());
            Assert.True(d.Exists, "không tìm thấy thư mục dữ liệu để suy ra gốc repo: " + d.FullName);
            return d.Parent.Parent.FullName;
        }

        // ---------- 1. bảng chữ viết tắt binh chủng ----------

        /// <summary>
        /// Bảng viết tắt khai TAY (bản thiết kế chốt đúng năm chữ Ky/Th/Cu/Xa/Mu, cắt máy móc từ tên
        /// thì "ThuongBinh" và "ChienXa" ra sai), nên nó cần một canary.
        /// <para>Thiếu canary thì thêm binh chủng thứ sáu vào <c>TroopType</c> → ô nhập vẫn cho chọn
        /// (danh sách lấy từ bảng mô tả) nhưng ô trên sân hiện ĐỎ kèm "?" y như binh chủng gõ sai.
        /// Đúng loại trôi đã cắn dự án một lần ở <c>TacticEffectKind.Fire</c>.</para>
        /// </summary>
        [Fact]
        public void Bang_Chu_Viet_Tat_Binh_Chung_PHU_DU_Bang_Mo_Ta()
        {
            var f = ConfigSchema.Get("cell").Field("Troop");
            Assert.NotNull(f);
            Assert.NotNull(f.Allowed);

            Assert.True(f.Allowed.Length == NhanBinhChung.SoBinhChungCoNhan,
                $"bảng mô tả có {f.Allowed.Length} binh chủng nhưng bảng viết tắt có "
                + $"{NhanBinhChung.SoBinhChungCoNhan} — binh chủng thiếu nhãn sẽ hiện ĐỎ kèm '?' trên sân "
                + "y như gõ sai. Bổ sung một dòng vào NhanBinhChung (và một màu vào TabFormation).");

            foreach (var t in f.Allowed)
            {
                Assert.True(NhanBinhChung.ChiSo(t) >= 0, $"binh chủng '{t}' chưa có chữ viết tắt");
                string tat = NhanBinhChung.VietTat(t);
                Assert.NotEqual(NhanBinhChung.La, tat);
                Assert.NotEqual(NhanBinhChung.ChuaKhai, tat);
                Assert.Equal(2, tat.Length);          // ô trên sân chỉ vừa đúng hai ký tự
            }

            // Hai binh chủng trùng chữ tắt thì nhìn sân không phân biệt được — cũng là một loại lệch.
            Assert.Equal(f.Allowed.Length, f.Allowed.Select(NhanBinhChung.VietTat).Distinct().Count());

            // Và đúng năm chữ bản thiết kế chốt, theo đúng thứ tự bảng mô tả.
            Assert.Equal(new[] { "Ky", "Th", "Cu", "Xa", "Mu" },
                         f.Allowed.Select(NhanBinhChung.VietTat).ToArray());
        }

        [Fact]
        public void Binh_Chung_Bo_Trong_Va_Go_Sai_Di_Hai_Duong_Khac_Nhau()
        {
            Assert.Equal(NhanBinhChung.ChuaKhai, NhanBinhChung.VietTat(null));   // = theo binh chủng tướng
            Assert.Equal(NhanBinhChung.ChuaKhai, NhanBinhChung.VietTat(""));
            Assert.Equal(NhanBinhChung.La, NhanBinhChung.VietTat("BoBinh"));     // bẫy kinh điển: KHÔNG có BoBinh
            Assert.Equal("Th", NhanBinhChung.VietTat("thuongbinh"));             // không phân biệt hoa thường
            Assert.Equal(-1, NhanBinhChung.ChiSo("BoBinh"));
            Assert.Null(NhanBinhChung.TenTai(NhanBinhChung.SoBinhChungCoNhan));
        }

        // ---------- 2. tab KHÔNG được sửa thẳng vào Cells ----------

        /// <summary>
        /// <c>FormationEditModel.Cells</c> đã siết về <see cref="System.Collections.Generic.IReadOnlyList{T}"/>
        /// nên <c>Add</c>/<c>Clear</c>/<c>Insert</c>/<c>Cells[i] = …</c> không biên dịch nổi. Nhưng
        /// PHẦN TỬ vẫn là đối tượng sống, nên <c>Cells[0].X = 5</c> thì trình biên dịch chịu — mà đó
        /// đúng là lối qua mặt cả <c>Dirty</c> lẫn <c>Undo</c>: ô đổi thật, nút Lưu vẫn xám, đóng cửa
        /// sổ là mất trắng trong im lặng.
        /// <para>C# không có "chỉ đọc sâu", nên khe này bịt bằng cách quét mã nguồn. Quét cả THƯ MỤC
        /// để tab Tướng và tab Màn chơi sắp viết cũng nằm trong tầm.</para>
        /// </summary>
        [Fact]
        public void Tab_Editor_KHONG_Duoc_Sua_Thang_Vao_Cells()
        {
            string thuMuc = Path.Combine(GocRepo(), "Assets", "Ctxd", "Editor", "Workbench");
            Assert.True(Directory.Exists(thuMuc), "không thấy thư mục tab Editor: " + thuMuc);

            var files = Directory.GetFiles(thuMuc, "*.cs");
            Assert.NotEmpty(files);

            // `Cells[…] =` hoặc `Cells[…].Truong =` — nhưng KHÔNG bắt `==`.
            var cam = new Regex(@"Cells\s*\[[^\]]*\]\s*(\.\s*[A-Za-z_]\w*\s*)?=(?!=)");

            foreach (string f in files)
            {
                var dong = File.ReadAllLines(f);
                for (int i = 0; i < dong.Length; i++)
                {
                    string s = BoChuThich(dong[i]);
                    Assert.False(cam.IsMatch(s),
                        $"{Path.GetFileName(f)}:{i + 1} sửa THẲNG vào một ô: {dong[i].Trim()}\n"
                        + "Lối đó qua mặt cờ 'chưa lưu' và ngăn xếp hoàn tác — dùng "
                        + "SetCellNumber/SetCellInt/SetCellBool/SetCellText/MoveSelected của FormationEditModel.");
                }
            }
        }

        // ---------- 3. tab KHÔNG được tự sửa danh sách đội hình ----------

        /// <summary>
        /// Cùng loại canh với test trên, cho một khe khác: <c>_lib.Formations</c> là
        /// <see cref="System.Collections.Generic.List{T}"/> sống, nên <c>_lib.Formations.Add(…)</c>
        /// hay <c>_lib.Formations[i].Id = …</c> biên dịch ngon lành — và đi vòng qua HẾT chùm luật
        /// của <see cref="FormationLibraryEdit"/>: không sinh Id, không kiểm trùng, không chép sâu,
        /// không đếm xem còn ai đang trỏ tới.
        /// <para>Hai lỗi nó bịt đều là loại chỉ lộ ra sau khi đã lưu đè: hai đội hình trùng Id (thư
        /// viện chỉ giữ một bản, bản kia mất hút lúc nạp) và xoá mất đội hình mà mấy tướng vẫn trỏ tới.</para>
        /// </summary>
        [Fact]
        public void Tab_Editor_KHONG_Duoc_Tu_Sua_Danh_Sach_Doi_Hinh()
        {
            string thuMuc = Path.Combine(GocRepo(), "Assets", "Ctxd", "Editor", "Workbench");
            var files = Directory.GetFiles(thuMuc, "*.cs");
            Assert.NotEmpty(files);

            // Chỉ soi THƯ VIỆN ĐANG MỞ (`_lib.Formations`): bản chép tạm dựng trong lúc lưu thì
            // được phép — nó chưa phải dữ liệu của ai cả.
            var cam = new Regex(
                @"_lib\s*\.\s*Formations\s*(" +
                @"\[[^\]]*\]\s*(\.\s*[A-Za-z_]\w*\s*)?=(?!=)" +               // _lib.Formations[i](.X) =
                @"|\.\s*(Add|AddRange|Insert|InsertRange|Remove|RemoveAt|RemoveAll|RemoveRange|Clear|Sort|Reverse)\s*\(" +
                @")");

            foreach (string f in files)
            {
                var dong = File.ReadAllLines(f);
                for (int i = 0; i < dong.Length; i++)
                {
                    string s = BoChuThich(dong[i]);
                    Assert.False(cam.IsMatch(s),
                        $"{Path.GetFileName(f)}:{i + 1} tự sửa danh sách đội hình: {dong[i].Trim()}\n"
                        + "Lối đó đi vòng qua luật sinh Id / kiểm trùng / chép sâu / đếm chỗ tham chiếu — "
                        + "dùng FormationLibraryEdit.ThemMoi/NhanBan/Xoa/XoaTaiChiSo/DoiId.");
                }
            }
        }

        /// <summary>Chính cái regex trên cũng phải bắt đúng, nếu không nó là một chốt canh đứng đó
        /// cho vui — và ta chỉ phát hiện ra vào ngày nó đáng lẽ phải kêu.</summary>
        [Fact]
        public void Chot_Canh_Danh_Sach_Doi_Hinh_BAT_THAT()
        {
            var cam = new Regex(
                @"_lib\s*\.\s*Formations\s*(" +
                @"\[[^\]]*\]\s*(\.\s*[A-Za-z_]\w*\s*)?=(?!=)" +
                @"|\.\s*(Add|AddRange|Insert|InsertRange|Remove|RemoveAt|RemoveAll|RemoveRange|Clear|Sort|Reverse)\s*\()");

            Assert.Matches(cam, "_lib.Formations.Add(f);");
            Assert.Matches(cam, "_lib.Formations.RemoveAt(i);");
            Assert.Matches(cam, "_lib.Formations[i].Id = \"x\";");
            Assert.Matches(cam, "_lib.Formations[0] = dto;");

            Assert.DoesNotMatch(cam, "tam.Formations.AddRange(_lib.Formations);");   // bản chép tạm
            Assert.DoesNotMatch(cam, "if (_lib.Formations[i].Id == \"x\") { }");     // chỉ ĐỌC
            Assert.DoesNotMatch(cam, "_lib.Formations.IndexOf(moi)");
            Assert.DoesNotMatch(cam, "_lib.Formations.Count");
        }

        /// <summary>Bỏ phần chú thích cuối dòng để một ví dụ viết trong doc-comment không bị kêu oan.</summary>
        static string BoChuThich(string dong)
        {
            int i = dong.IndexOf("//", StringComparison.Ordinal);
            return i < 0 ? dong : dong.Substring(0, i);
        }

        /// <summary>Chính bộ lọc chú thích cũng phải đúng, nếu không thì test trên hoặc kêu oan, hoặc
        /// (tệ hơn) bỏ lọt vì lỡ cắt mất mã thật.</summary>
        [Fact]
        public void Bo_Chu_Thich_Chi_Cat_Phan_Sau_Hai_Gach_Cheo()
        {
            Assert.Equal("var x = 1; ", BoChuThich("var x = 1; // Cells[0].X = 5"));
            Assert.Equal("var x = 1;", BoChuThich("var x = 1;"));
            Assert.Equal("", BoChuThich("/// <summary>Cells[0].X = 5</summary>"));
        }
    }
}
