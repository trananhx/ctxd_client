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

        // ---------- 4. tab KHÔNG được tự chạm đĩa ----------

        /// <summary>
        /// <see cref="ConfigDocStore"/> là chỗ DUY NHẤT của công cụ được phép GHI xuống đĩa: mọi
        /// chốt chặn sống ở đó — tên file phải nằm gọn trong thư mục dữ liệu, JSON phải hợp lệ trước
        /// khi ghi, ghi đè phải để lại <c>.bak</c>, và lần ghi phải nguyên tử.
        /// <para>Một dòng <c>File.WriteAllText</c> trong tab đi vòng qua HẾT chùm đó. Hai hậu quả đã
        /// có tiền lệ trong chính dự án này: file cụt khi ghi hỏng giữa chừng, và "báo đã lưu mà
        /// chưa lưu". Quét mã nguồn vì C# không có cách nào cấm gọi một hàm thư viện chuẩn.</para>
        /// <para>Chỉ cấm phần GHI. Đọc thư mục thì tab vẫn cần (<c>Directory.Exists</c> để dò
        /// <c>Server/data</c>, <c>Directory.GetFiles</c> để liệt kê kho ngoại hình).</para>
        /// </summary>
        [Fact]
        public void Tab_Editor_KHONG_Duoc_Tu_Ghi_Xuong_Dia()
        {
            string thuMuc = Path.Combine(GocRepo(), "Assets", "Ctxd", "Editor", "Workbench");
            var files = Directory.GetFiles(thuMuc, "*.cs");
            Assert.NotEmpty(files);

            var cam = CamGhiDia();
            foreach (string f in files)
            {
                var dong = File.ReadAllLines(f);
                for (int i = 0; i < dong.Length; i++)
                {
                    string s = BoChuThich(dong[i]);
                    Assert.False(cam.IsMatch(s),
                        $"{Path.GetFileName(f)}:{i + 1} tự ghi xuống đĩa: {dong[i].Trim()}\n"
                        + "Lối đó đi vòng qua kiểm tên file / kiểm JSON / sao lưu .bak / ghi nguyên tử — "
                        + "dùng ConfigDocStore.Write/WriteJObject/WriteFormations.");
                }
            }
        }

        static Regex CamGhiDia()
            => new Regex(@"\b(File|Directory)\s*\.\s*(WriteAll\w+|AppendAll\w+|Delete|Move|Copy|Replace"
                       + @"|Create|CreateDirectory|CreateText|AppendText|Open(Write|Text)?)\s*\(");

        /// <summary>Chính cái regex trên cũng phải bắt đúng, nếu không nó là một chốt canh đứng đó
        /// cho vui — và ta chỉ phát hiện ra vào ngày nó đáng lẽ phải kêu.</summary>
        [Fact]
        public void Chot_Canh_Ghi_Dia_BAT_THAT()
        {
            var cam = CamGhiDia();
            Assert.Matches(cam, "File.WriteAllText(path, json);");
            Assert.Matches(cam, "System.IO.File.Delete(x);");
            Assert.Matches(cam, "Directory.CreateDirectory(d);");
            Assert.Matches(cam, "File.Replace(tam, path, bak, true);");

            Assert.DoesNotMatch(cam, "if (Directory.Exists(ung_vien)) return ung_vien;");
            Assert.DoesNotMatch(cam, "foreach (string f in Directory.GetFiles(dir, \"unit_*.asset\"))");
            Assert.DoesNotMatch(cam, "return File.Exists(path) ? x : null;");
            Assert.DoesNotMatch(cam, "ConfigDocStore.WriteJObject(_dir, _file, _mh.Doc, out error)");
        }

        // ---------- 5. tab KHÔNG được tự sửa danh sách TƯỚNG ----------

        /// <summary>
        /// Cùng loại canh với chốt của danh sách đội hình, cho file có nhiều dữ liệu hơn hẳn:
        /// <c>_mh.Doc["Generals"]</c> là một <see cref="Newtonsoft.Json.Linq.JArray"/> sống, nên
        /// <c>.Add(…)</c> / <c>.RemoveAt(…)</c> biên dịch ngon lành — và đi vòng qua HẾT luật của
        /// <see cref="RosterEditModel"/>: không sinh Id chưa ai dùng, không chép SÂU, không quét lại
        /// danh sách phẳng, không bật cờ "chưa lưu".
        /// <para>Hai lỗi nó bịt đều chỉ lộ ra sau khi đã lưu đè: hai tướng trùng Id (mọi chỗ gọi
        /// bằng Id chỉ nhận được bản đầu tiên) và bản nhân bản chép NÔNG dùng chung cây chiến pháp
        /// với bản gốc.</para>
        /// </summary>
        [Fact]
        public void Tab_Editor_KHONG_Duoc_Tu_Sua_Danh_Sach_Tuong()
        {
            string thuMuc = Path.Combine(GocRepo(), "Assets", "Ctxd", "Editor", "Workbench");
            var files = Directory.GetFiles(thuMuc, "*.cs");
            Assert.NotEmpty(files);

            var cam = CamSuaDanhSachTuong();
            foreach (string f in files)
            {
                var dong = File.ReadAllLines(f);
                for (int i = 0; i < dong.Length; i++)
                {
                    string s = BoChuThich(dong[i]);
                    Assert.False(cam.IsMatch(s),
                        $"{Path.GetFileName(f)}:{i + 1} tự sửa tài liệu tướng: {dong[i].Trim()}\n"
                        + "Lối đó đi vòng qua luật sinh Id / chép sâu / quét lại danh sách / cờ chưa lưu — "
                        + "dùng RosterEditModel.ThemMoi/NhanBan/Xoa/DoiCho.");
                }
            }
        }

        static Regex CamSuaDanhSachTuong()
            => new Regex(@"\.\s*Doc\s*(" +
                         @"\[[^\]]*\]\s*(\.\s*[A-Za-z_]\w*\s*)?=(?!=)" +          // .Doc["Generals"] =
                         @"|\.\s*(Add|AddFirst|Remove|RemoveAll|Replace|Merge)\s*\(" +
                         @")");

        [Fact]
        public void Chot_Canh_Danh_Sach_Tuong_BAT_THAT()
        {
            var cam = CamSuaDanhSachTuong();
            Assert.Matches(cam, "_mh.Doc[\"Generals\"] = arr;");
            Assert.Matches(cam, "m.Doc.Remove(\"Generals\");");
            Assert.Matches(cam, "_mh.Doc.Add(new JProperty(\"Generals\", arr));");

            Assert.DoesNotMatch(cam, "ConfigDocStore.WriteJObject(_dir, _file, _mh.Doc, out error)");
            Assert.DoesNotMatch(cam, "if (_mh.Doc[\"Generals\"] == null) { }");
            Assert.DoesNotMatch(cam, "int n = _mh.Tuong.Count;");
        }

        // ---------- 6. tab KHÔNG được chép lại bảng mô tả ----------

        /// <summary>
        /// Không một GIÁ TRỊ HỢP LỆ nào của bảng mô tả được gõ thẳng vào mã giao diện. Thấy
        /// <c>"Plain"</c> hay <c>"KyBinh"</c> trong một tab nghĩa là đang dựng nguồn sự thật THỨ HAI:
        /// thêm địa hình thứ bảy vào bảng thì ô nhập biết ngay, còn cái danh sách chép tay kia thì
        /// không — và bản lệch bao giờ cũng là bản người dùng tin nhầm.
        /// <para>Chốt canh này chỉ soi được thứ gõ THẲNG dưới dạng chuỗi, nhưng đó đúng là cách người
        /// ta chép: gõ nhanh một cái <c>Popup</c> với mảng tên tự khai cho xong.</para>
        /// </summary>
        [Fact]
        public void Tab_Editor_KHONG_Duoc_Go_Thang_Gia_Tri_Hop_Le_Cua_Bang_Mo_Ta()
        {
            var giaTri = ConfigSchema.All
                .SelectMany(s => s.Fields)
                .Where(f => f.Allowed != null)
                .SelectMany(f => f.Allowed)
                .Where(v => !string.IsNullOrEmpty(v))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            Assert.NotEmpty(giaTri);

            foreach (string f in FileTab())
            {
                var dong = File.ReadAllLines(f);
                for (int i = 0; i < dong.Length; i++)
                {
                    string s = BoChuThich(dong[i]);
                    foreach (string v in giaTri)
                        Assert.False(s.Contains("\"" + v + "\"", StringComparison.Ordinal),
                            $"{Path.GetFileName(f)}:{i + 1} gõ thẳng giá trị \"{v}\" của bảng mô tả: "
                            + dong[i].Trim()
                            + "\nDanh sách chọn phải lấy từ FieldSpec.Allowed (qua ArtCatalog.UngVien).");
                }
            }
        }

        /// <summary>
        /// Cùng loại canh, cho tab FX và tab Màn chơi: ba ô mã hình (<c>VisualId</c>,
        /// <c>LowHpVisualId</c>, <c>LastRowMiddleVisualId</c>) phải hỏi bảng mô tả qua
        /// <see cref="FxEditModel"/>. Gõ thẳng tên chúng vào tab thì khai thêm một ô mã hình thứ tư là
        /// tab lặng lẽ bỏ sót nó — vừa không tra được "mã này dùng ở đâu", vừa không gán được.
        /// <para><b>Chỉ soi hai tab ĐI TÌM CẢ NHÓM ô mã hình.</b> Tab Đội hình được miễn có lý do:
        /// nó không liệt kê nhóm nào cả, nó vẽ một form viết tay trên <c>FormationCellDto</c> và tên
        /// trường ở đó là KHOÁ ĐỂ TRA nhãn/chú giải trong bảng mô tả (<c>OChu(spec, "VisualId",
        /// c.VisualId)</c>) — trường biến mất khỏi bảng thì nó mất nhãn chứ không âm thầm sai.</para>
        /// </summary>
        [Fact]
        public void Tab_Editor_KHONG_Duoc_Go_Thang_Ten_O_Ma_Hinh()
        {
            var ten = FxEditModel.TenTruongMaHinh();
            Assert.NotEmpty(ten);

            foreach (string f in FileTab("TabFx.cs", "TabStage.cs"))
            {
                var dong = File.ReadAllLines(f);
                for (int i = 0; i < dong.Length; i++)
                {
                    string s = BoChuThich(dong[i]);
                    foreach (string v in ten)
                        Assert.False(s.Contains("\"" + v + "\"", StringComparison.Ordinal),
                            $"{Path.GetFileName(f)}:{i + 1} gõ thẳng tên ô mã hình \"{v}\": "
                            + dong[i].Trim()
                            + "\nDùng FxEditModel.TruongMaHinhCua / TenTruongMaHinh.");
                }
            }
        }

        /// <summary>Bốn tab thật đều phải có mặt — xoá nhầm một file tab thì mấy chốt canh quét thư
        /// mục ở trên vẫn xanh, vì chúng chỉ soi những file CÒN LẠI.</summary>
        [Fact]
        public void Du_Bon_Tab_Va_Bo_Ve_O_Nhap()
        {
            var ten = FileTab().Select(Path.GetFileName).ToArray();
            foreach (var can in new[] { "TabFormation.cs", "TabGeneral.cs", "TabStage.cs", "TabFx.cs",
                                        "FieldDrawer.cs", "CtxdWorkbench.cs" })
                Assert.Contains(can, ten);
        }

        /// <summary>Mã nguồn các tab. Không đưa tên nào vào thì lấy CẢ thư mục — mặc định đúng, để
        /// một tab mới ra đời là tự khắc nằm trong tầm các chốt canh.</summary>
        static string[] FileTab(params string[] chiNhungFile)
        {
            string thuMuc = Path.Combine(GocRepo(), "Assets", "Ctxd", "Editor", "Workbench");
            Assert.True(Directory.Exists(thuMuc), "không thấy thư mục tab Editor: " + thuMuc);
            var files = Directory.GetFiles(thuMuc, "*.cs");
            Assert.NotEmpty(files);

            if (chiNhungFile == null || chiNhungFile.Length == 0) return files;

            var ra = files.Where(f => chiNhungFile.Contains(Path.GetFileName(f), StringComparer.Ordinal))
                          .ToArray();
            // Đổi tên file mà quên sửa ở đây thì chốt canh lặng lẽ không soi gì nữa — đúng loại im
            // lặng cả bộ công cụ này sinh ra để chống.
            Assert.Equal(chiNhungFile.Length, ra.Length);
            return ra;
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

        // ---------- 8. tab HỨA thì tab phải GIỮ LỜI ----------

        /// <summary>
        /// Mọi tab đều hiện chung một câu cảnh báo khi file bị sửa từ bên ngoài, và câu ấy HỨA rõ ràng:
        /// <i>"Bấm Lưu bây giờ sẽ bị từ chối để khỏi xoá mất việc của bên kia."</i> Tab nào hiện câu đó
        /// mà đường <c>Save</c> không thật sự kiểm dấu file thì đang NÓI DỐI người dùng — tệ hơn hẳn
        /// việc im lặng không bảo vệ gì, vì người dùng đọc xong tưởng mình đã được che chắn rồi mới bấm.
        ///
        /// <para>Đây không phải chuyện giả định: hai trong bốn tab từng ở đúng trạng thái ấy. Tab Tướng
        /// và tab FX cùng ghi <c>roster.json</c>; tab Xếp Đội Hình ghi <c>formations.json</c> vốn chứa
        /// CẢ thư viện — bấm Lưu sau khi bên kia vừa lưu là xoá sạch việc của họ, êm ru, và bản
        /// <c>.bak</c> chỉ đỡ được đúng một lần.</para>
        ///
        /// <para>Canh bằng cách quét mã vì <c>Save</c> nằm trong lớp <c>EditorWindow</c>, chỉ Unity mới
        /// dựng nổi. Quét thô nhưng đúng thứ cần: có hứa thì phải có chốt.</para>
        /// </summary>
        [Fact]
        public void Tab_Nao_Hien_Canh_Bao_Sua_Ngoai_Thi_Duong_LUU_Phai_Thuc_Su_Chan()
        {
            string thuMuc = Path.Combine(GocRepo(), "Assets", "Ctxd", "Editor", "Workbench");
            var files = Directory.GetFiles(thuMuc, "Tab*.cs");
            Assert.NotEmpty(files);

            int soTabCoHua = 0;
            foreach (string f in files)
            {
                string ma = string.Join("\n", File.ReadAllLines(f).Select(BoChuThich));
                if (!ma.Contains("TheoDoiFile.CauCanhBao")) continue;   // tab không hứa thì không bị soi
                soTabCoHua++;

                Assert.True(ma.Contains("FileDaDoiTuLucNap"),
                    $"{Path.GetFileName(f)} hiện câu cảnh báo hứa \"bấm Lưu sẽ bị từ chối\" nhưng KHÔNG "
                    + "chỗ nào gọi ConfigDocStore.FileDaDoiTuLucNap — lời hứa ấy là nói dối, và cái giá "
                    + "là việc của tab bên cạnh bị ghi đè trong im lặng. Thêm chốt vào đầu Save() như "
                    + "TabFx.Save() đã làm.");
            }

            // Nếu một ngày ai đó đổi tên hằng cảnh báo, vòng lặp trên sẽ lặng lẽ không soi tab nào và
            // test vẫn xanh. Chốt lại số lượng để chính chốt canh này không mục ruỗng trong im lặng.
            Assert.True(soTabCoHua >= 4,
                $"chỉ thấy {soTabCoHua} tab hiện câu cảnh báo, đáng lẽ cả 4 — có phải TheoDoiFile."
                + "CauCanhBao vừa bị đổi tên không? Chốt canh này đang soi hụt.");
        }
    }
}
