using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Ctxd.Config;
using Newtonsoft.Json.Linq;

namespace Ctxd.EditorTools
{
    /// <summary>
    /// Bộ vẽ Ô NHẬP DÙNG CHUNG: đưa vào một <see cref="FieldSpec"/> và cây JSON, nó vẽ đúng loại ô
    /// nhập và ghi thẳng vào cây. Tab Tướng, tab Màn chơi, tab FX đều dùng lại — nhờ vậy sửa cách
    /// hiển thị một kiểu trường là sửa MỘT chỗ.
    /// <para><b>Ràng buộc số một: ở đây KHÔNG khai lại một chữ nào của bảng mô tả.</b> Nhãn, chú
    /// giải, giá trị hợp lệ, mặc định — tất cả hỏi <see cref="FieldSpec"/>. Ứng viên cho ô "trỏ tới"
    /// hỏi <see cref="ArtCatalog"/>. Nếu thấy mình đang gõ <c>"KyBinh"</c> hay <c>"Sức đánh thường"</c>
    /// vào file này thì đó là dấu hiệu đang dựng nguồn sự thật THỨ HAI.</para>
    /// <para><b>Ràng buộc số hai: mọi phép đọc/ghi đi qua <see cref="FieldEditModel"/></b> (thuần C#,
    /// có test). Ở đây chỉ còn việc vẽ và bắt chuột, vì mã <c>OnGUI</c> gần như không kiểm thử tự
    /// động được — mà ghi sai một trường là hỏng dữ liệu thật của chủ dự án.</para>
    /// </summary>
    static class FieldDrawer
    {
        // ── Bề rộng các nút nhỏ (px) ─────────────────────────────────────────────
        const float NutXoa = 24f;
        const float NutDoiCho = 22f;
        const float OSoTrongBang = 70f;

        /// <summary>Số tầng lồng tối đa còn vẽ ra ô nhập. File cấu hình của dự án sâu nhất khoảng 4
        /// tầng (tướng → MainTactic → Program → bước), nên 8 là rộng rãi — nhưng một file lồng vào nhau
        /// vô hạn thì KHÔNG được phép làm treo cửa sổ Editor.</summary>
        const int SauToiDa = 8;

        // ── Trạng thái gập/mở ────────────────────────────────────────────────────
        //
        //  IMGUI đo bố cục ở sự kiện Layout rồi VẼ LẠI y hệt ở các sự kiện sau trong CÙNG một frame.
        //  Bấm mở một khối gập giữa chừng là số ô vẽ ra đổi ngay tại đó → "Getting control N's
        //  position in a group with only N controls" và IMGUI bỏ dở cả lần vẽ. Vì vậy: trạng thái
        //  THẬT (`_mo`) đổi ngay khi bấm, nhưng phần vẽ bám theo bản CHỐT (`_moKhiVe`) — chốt lại
        //  đúng một lần ở sự kiện Layout. Người dùng thấy khối mở ra ở frame kế tiếp, tức tức thì.

        static readonly HashSet<string> _mo = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _moKhiVe = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Những việc ĐỔI CẤU TRÚC (thêm/xoá/đổi thứ tự phần tử) người dùng vừa xin. Cũng
        /// phải để dành tới sự kiện Layout kế tiếp, và cùng một lý do với trạng thái gập/mở: xoá một
        /// phần tử giữa frame là số ô vẽ ra đổi ngay tại đó.
        /// <para>Mỗi việc trả về "có thật sự đổi gì không" — việc nào hỏi lại bằng hộp thoại mà người
        /// dùng bấm "Thôi" thì trả false, để cửa sổ không báo "chưa lưu" cho một thao tác đã huỷ.</para></summary>
        static readonly List<Func<bool>> _viecChoLam = new List<Func<bool>>();

        /// <summary>
        /// Gọi MỘT LẦN ở đầu mỗi lần tab vẽ, TRƯỚC mọi ô nhập.
        /// <para>Trả về <c>true</c> khi vừa thực hiện một thay đổi cấu trúc đã xin từ frame trước —
        /// nơi gọi PHẢI bật cờ "chưa lưu" theo, không thì người dùng thêm một bước rule rồi đóng cửa
        /// sổ mà không ai hỏi gì.</para>
        /// </summary>
        public static bool BatDauFrame()
        {
            if (Event.current == null || Event.current.type != EventType.Layout) return false;

            bool doi = false;
            // Chép ra danh sách riêng rồi mới chạy: một việc có thể xin thêm việc khác, mà sửa danh
            // sách đang duyệt là "Collection was modified" — đúng con bọ đã cắn dự án này một lần.
            if (_viecChoLam.Count > 0)
            {
                var lam = new List<Func<bool>>(_viecChoLam);
                _viecChoLam.Clear();
                foreach (var v in lam)
                {
                    // Một việc ném lỗi KHÔNG được kéo theo những việc còn lại — người dùng vừa xin
                    // ba thao tác thì cả ba phải được thử.
                    try { doi |= v(); } catch (Exception e) { Debug.LogException(e); }
                }
            }

            _moKhiVe.Clear();
            foreach (var s in _mo) _moKhiVe.Add(s);
            return doi;
        }

        /// <summary>Vứt những việc còn treo. Gọi khi tab VỨT tài liệu đang sửa (đổi file nguồn, nạp
        /// lại, khôi phục phiên): việc treo lại đang cầm một nhánh của cây JSON CŨ, chạy nó thì vừa
        /// không có tác dụng gì vừa làm cửa sổ báo "chưa lưu" cho tài liệu MỚI toanh.</summary>
        public static void QuenViecChoLam() => _viecChoLam.Clear();

        static void Xin(Func<bool> viec) { if (viec != null) _viecChoLam.Add(viec); }

        /// <summary>Việc nào chắc chắn đổi dữ liệu thì gói cho gọn.</summary>
        static void Xin(Action viec)
        {
            if (viec == null) return;
            _viecChoLam.Add(() => { viec(); return true; });
        }

        // ── Tô sáng ô nhập mà khay soát lỗi trỏ tới ──────────────────────────────

        /// <summary><see cref="ConfigIssue.Path"/> của chỗ sai đang được trỏ tới, hoặc "" khi không
        /// có. Tab đặt lại mỗi lần vẽ.</summary>
        static string _duongToSang = "";

        /// <summary>Ô nhập nào đang là chỗ sai mà khay soát lỗi trỏ tới. Gọi ở ĐẦU mỗi lần tab vẽ.
        /// <para>Nhảy tới đúng bản ghi vẫn chưa đủ: một tướng có hơn ba chục ô nhập, và cái sai
        /// thường là ô nằm khuất trong một khối gập. Không tô ra thì người dùng vẫn phải tự dò —
        /// tức là khay soát lỗi mới làm xong một nửa việc.</para></summary>
        public static void DatToSang(string duongLoi) => _duongToSang = duongLoi ?? "";

        /// <summary>Khung vàng quanh ô nhập vừa vẽ. Chỉ vẽ ở sự kiện Repaint và KHÔNG sinh thêm một
        /// control nào (<see cref="EditorGUI.DrawRect"/> chỉ tô màu), nên nó không thể làm lệch bố
        /// cục giữa Layout và Repaint — thứ bẫy đã cắn file này nhiều lần.</summary>
        static void VeVienToSang(string duong)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            if (!KhayLoiDinhTuyen.TruongToSang(duong, _duongToSang)) return;

            var r = GUILayoutUtility.GetLastRect();
            if (r.width <= 1f || r.height <= 1f) return;
            r = new Rect(r.x - 2f, r.y - 1f, r.width + 4f, r.height + 2f);

            var mau = new Color(1f, 0.78f, 0.25f);
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 2f), mau);                 // trên
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 2f, r.width, 2f), mau);         // dưới
            EditorGUI.DrawRect(new Rect(r.x, r.y, 2f, r.height), mau);                // trái
            EditorGUI.DrawRect(new Rect(r.xMax - 2f, r.y, 2f, r.height), mau);        // phải
        }

        static bool DangMo(string duong) => _moKhiVe.Contains(duong);

        static void DatMo(string duong, bool mo)
        {
            if (mo) _mo.Add(duong); else _mo.Remove(duong);
        }

        // ── Cửa chính ────────────────────────────────────────────────────────────

        /// <summary>Vẽ ô nhập của MỘT trường. Trả về <c>true</c> nếu người dùng vừa đổi giá trị —
        /// nơi gọi dùng đúng giá trị đó để bật cờ "chưa lưu".</summary>
        public static bool Draw(FieldSpec f, JObject obj, ArtCatalog art)
            => Draw(f, obj, art, f == null ? "" : f.Name, 0);

        /// <summary><paramref name="duong"/> là khoá nhận dạng ô này trong cây (vd
        /// <c>"MainTactic.Program[0].Scope"</c>) — dùng để nhớ khối nào đang mở. Phải DUY NHẤT, nếu
        /// không thì mở một khối là mấy khối khác cùng mở theo.</summary>
        public static bool Draw(FieldSpec f, JObject obj, ArtCatalog art, string duong, int sau)
        {
            if (f == null || obj == null) return false;
            if (art == null) art = ArtCatalog.Rong;
            if (sau > SauToiDa)
            {
                EditorGUILayout.LabelField(FieldEditModel.Nhan(f), "(lồng quá sâu — sửa trực tiếp trong file)");
                return false;
            }

            bool doi;
            switch (f.Kind)
            {
                case FieldKind.Bool:   doi = VeDungSai(f, obj); break;
                case FieldKind.Int:    doi = VeNguyen(f, obj); break;
                case FieldKind.Number: doi = VeSo(f, obj); break;
                case FieldKind.Enum:
                case FieldKind.Ref:
                case FieldKind.ArtId:  doi = VeChon(f, obj, art); break;
                case FieldKind.List:   doi = VeDanhSach(f, obj, art, duong); break;
                case FieldKind.Map:    doi = VeBangCap(f, obj, art, duong); break;
                case FieldKind.Nested: doi = VeLong(f, obj, art, duong, sau); break;
                default:               doi = VeChu(f, obj); break;
            }
            VeVienToSang(duong);
            return doi;
        }

        /// <summary>Vẽ CẢ MỘT đối tượng theo bảng mô tả của nó, theo đúng thứ tự trường đã khai —
        /// thứ tự ấy là thứ tự người viết bảng sắp cho dễ đọc, không phải ngẫu nhiên.
        /// <para>Vẽ luôn phần KHOÁ LẠ ở cuối: khoá không có trong bảng thì không sinh ra ô nhập nào,
        /// nên nếu không kể ra thì người dùng KHÔNG CÓ CÁCH NÀO thấy nó tồn tại — mà nó đang nằm
        /// trong file và đang bị game vứt đi trong im lặng.</para></summary>
        public static bool VeCaBang(TypeSpec spec, JObject obj, ArtCatalog art, string duong, int sau)
        {
            if (spec == null || obj == null) return false;
            bool doi = false;

            for (int i = 0; i < spec.Fields.Count; i++)
            {
                var f = spec.Fields[i];
                if (f == null) continue;
                doi |= Draw(f, obj, art, Noi(duong, f.Name), sau);
            }

            VeKhoaLa(spec, obj);
            return doi;
        }

        // ── Bốn kiểu vô hướng ────────────────────────────────────────────────────

        static bool VeChu(FieldSpec f, JObject obj)
        {
            using (new ToDoNeuThieu(f, obj))
            {
                EditorGUI.BeginChangeCheck();
                string v = EditorGUILayout.TextField(Nhan(f), FieldEditModel.LayChu(obj, f));
                return EditorGUI.EndChangeCheck() && FieldEditModel.DatChu(obj, f, v);
            }
        }

        static bool VeNguyen(FieldSpec f, JObject obj)
        {
            using (new ToDoNeuThieu(f, obj))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                long v = EditorGUILayout.LongField(Nhan(f), FieldEditModel.LayNguyen(obj, f));
                bool doi = EditorGUI.EndChangeCheck() && FieldEditModel.DatNguyen(obj, f, v);
                VeDauChuaKhai(f, obj);
                EditorGUILayout.EndHorizontal();
                return doi;
            }
        }

        static bool VeSo(FieldSpec f, JObject obj)
        {
            using (new ToDoNeuThieu(f, obj))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                double v = EditorGUILayout.DoubleField(Nhan(f), FieldEditModel.LaySo(obj, f));
                bool doi = EditorGUI.EndChangeCheck() && FieldEditModel.DatSo(obj, f, v);
                VeDauChuaKhai(f, obj);
                EditorGUILayout.EndHorizontal();
                return doi;
            }
        }

        static bool VeDungSai(FieldSpec f, JObject obj)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            bool v = EditorGUILayout.Toggle(Nhan(f), FieldEditModel.LayDungSai(obj, f));
            bool doi = EditorGUI.EndChangeCheck() && FieldEditModel.DatDungSai(obj, f, v);
            VeDauChuaKhai(f, obj);
            EditorGUILayout.EndHorizontal();
            return doi;
        }

        /// <summary>
        /// Dấu "chưa khai" bên phải ô nhập số / đúng-sai. Cần thiết vì với ba kiểu đó, ô nhập KHÔNG
        /// phân biệt được "khai 0" với "chưa khai" — mà hai cái khác hẳn nhau: <c>GroupsPerRow</c>
        /// bỏ trống là 3 chứ không phải 0, <c>Rows</c> bỏ trống là 4.
        /// <para>Nhãn LUÔN được vẽ, chỉ đổi chữ. Vẽ có điều kiện thì số ô vẽ ra đổi ngay giữa frame
        /// (người dùng vừa gõ một con số là khoá xuất hiện) — đúng công thức của lỗi "Getting control
        /// N's position in a group with only N controls".</para>
        /// </summary>
        static void VeDauChuaKhai(FieldSpec f, JObject obj)
        {
            bool co = FieldEditModel.Co(obj, f);
            GUILayout.Label(new GUIContent(co ? "" : "chưa khai",
                co ? "" : "Khoá này chưa có trong file — game dùng mặc định: "
                        + (string.IsNullOrEmpty(f.Default) ? "(bảng mô tả không ghi)" : f.Default)),
                KieuNhat, GUILayout.Width(64f));
        }

        // ── Chọn từ danh sách (Enum / Ref / ArtId) ───────────────────────────────

        /// <summary>
        /// Ô "chọn từ danh sách". Ứng viên lấy từ bảng mô tả (Enum) hoặc từ kho
        /// (<see cref="ArtCatalog"/>) với Ref/ArtId.
        /// <para><b>Kho rỗng thì rơi về Ô GÕ TAY, không khoá người dùng lại.</b> Kho rỗng nghĩa là
        /// "chưa gom được" (thư mục dữ liệu chưa dò ra, kho art dời chỗ) chứ không phải "không có
        /// giá trị nào hợp lệ" — bắt người ta chọn trong một danh sách trống là công cụ tự khoá cửa
        /// rồi bảo họ đi sửa file bằng tay.</para>
        /// </summary>
        static bool VeChon(FieldSpec f, JObject obj, ArtCatalog art)
        {
            var ungVien = art.UngVien(f);
            string dangCo = FieldEditModel.LayChu(obj, f);

            if (ungVien == null || ungVien.Count == 0)
            {
                using (new ToDoNeuThieu(f, obj))
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUI.BeginChangeCheck();
                    string g = EditorGUILayout.TextField(Nhan(f), dangCo);
                    bool doi = EditorGUI.EndChangeCheck() && FieldEditModel.DatChu(obj, f, g);
                    GUILayout.Label(new GUIContent("gõ tay",
                        "Chưa gom được danh sách chọn cho trường này (chưa dò ra thư mục dữ liệu, "
                        + "hoặc kho ngoại hình không còn ở chỗ cũ). Giá trị vẫn gõ tay được."),
                        KieuNhat, GUILayout.Width(46f));
                    EditorGUILayout.EndHorizontal();
                    return doi;
                }
            }

            var ds = FieldEditModel.DungDanhSachChon(f, dangCo, ungVien);
            using (new ToDoNeuThieu(f, obj, ds.DangChonGiaTriLa))
            {
                EditorGUI.BeginChangeCheck();
                int chon = EditorGUILayout.Popup(Nhan(f), ds.ChiSo, ds.Nhan);
                if (!EditorGUI.EndChangeCheck() || chon == ds.ChiSo) return false;
                return FieldEditModel.DatChu(obj, f, FieldEditModel.GiaTriTai(ds, chon));
            }
        }

        // ── Danh sách giá trị đơn ────────────────────────────────────────────────

        /// <summary>
        /// Danh sách giá trị đơn (<c>TroopFilter</c>, <c>FavouredTroops</c>…). Có
        /// <see cref="FieldSpec.Allowed"/> thì mỗi dòng là một ô chọn.
        /// <para>Đỡ luôn ca LỒNG HAI TẦNG: <c>general.Formation</c> là bảng hàng × nhóm, khai trong
        /// bảng mô tả vẫn là một <c>List</c>. Bộ soát lỗi cũng mở thêm một lớp mảng đúng như vậy —
        /// hai bên phải hiểu dữ liệu giống nhau, không thì tool sửa được thứ mà bộ soát lỗi kêu.</para>
        /// </summary>
        static bool VeDanhSach(FieldSpec f, JObject obj, ArtCatalog art, string duong)
        {
            var arr = FieldEditModel.LayMang(obj, f);
            var co = FieldEditModel.Lay(obj, f);

            if (co != null && arr == null)
                return VeSaiHinhDang(f, obj, "một danh sách [...]");

            int n = arr == null ? 0 : arr.Count;
            if (!VeDauKhoi(duong, Nhan(f), n == 0 ? "chưa khai" : n + " mục")) return false;

            bool doi = false;
            EditorGUI.indentLevel++;

            for (int i = 0; i < n; i++)
            {
                var hang = arr[i] as JArray;
                if (hang != null) doi |= VeHangCon(f, art, arr, hang, i, duong);
                else doi |= VeMotDongDonGian(f, art, arr, i);
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUI.indentLevel * 15f);
            if (GUILayout.Button("+ Thêm mục", GUILayout.Width(100f)))
            {
                var mang = arr;
                var o = obj; var fs = f;
                Xin(() =>
                {
                    var m = mang ?? new JArray();
                    m.Add(new JValue(GiaTriDauTien(fs, art)));
                    if (mang == null) FieldEditModel.DatToken(o, fs, m);
                });
                doi = true;
            }
            if (n > 0 && GUILayout.Button(new GUIContent("Xoá cả danh sách",
                    "Bỏ hẳn khoá này khỏi file — quay về giá trị mặc định."), GUILayout.Width(130f)))
            {
                var o = obj; var fs = f;
                Xin(() => FieldEditModel.Xoa(o, fs));
                doi = true;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
            return doi;
        }

        static bool VeMotDongDonGian(FieldSpec f, ArtCatalog art, JArray arr, int i)
        {
            bool doi = false;
            EditorGUILayout.BeginHorizontal();

            string dangCo = arr[i] is JValue ? arr[i].ToString() : "";
            var ungVien = art.UngVien(f);

            if (ungVien != null && ungVien.Count > 0)
            {
                var ds = FieldEditModel.DungDanhSachChon(f, dangCo, ungVien);
                EditorGUI.BeginChangeCheck();
                int chon = EditorGUILayout.Popup("[" + i + "]", ds.ChiSo, ds.Nhan);
                if (EditorGUI.EndChangeCheck() && chon != ds.ChiSo)
                {
                    // Trong một DANH SÁCH thì "chưa khai" vô nghĩa — không có phần tử rỗng, chỉ có
                    // phần tử bị xoá. Chọn mục đó = xoá dòng.
                    string v = FieldEditModel.GiaTriTai(ds, chon);
                    int k = i;
                    if (v == null) Xin(() => { if (k < arr.Count) arr.RemoveAt(k); });
                    else arr[i] = new JValue(v);
                    doi = true;
                }
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                string v = EditorGUILayout.TextField("[" + i + "]", dangCo);
                if (EditorGUI.EndChangeCheck()) { arr[i] = new JValue(v); doi = true; }
            }

            if (GUILayout.Button(new GUIContent("✕", "Xoá dòng này"), GUILayout.Width(NutXoa)))
            {
                int k = i;
                Xin(() => { if (k < arr.Count) arr.RemoveAt(k); });
                doi = true;
            }
            EditorGUILayout.EndHorizontal();
            return doi;
        }

        /// <summary>Một HÀNG của danh sách lồng hai tầng (vd một hàng quân trong
        /// <c>general.Formation</c>).</summary>
        static bool VeHangCon(FieldSpec f, ArtCatalog art, JArray cha, JArray hang, int i, string duong)
        {
            string d = duong + "[" + i + "]";
            if (!VeDauKhoi(d, "hàng " + i, hang.Count + " nhóm", () =>
                {
                    if (!GUILayout.Button(new GUIContent("✕", "Xoá cả hàng này"), GUILayout.Width(NutXoa)))
                        return false;
                    int k = i;
                    Xin(() => { if (k < cha.Count) cha.RemoveAt(k); });
                    return true;
                }, out bool doiONgoai)) return doiONgoai;

            bool doi = doiONgoai;
            EditorGUI.indentLevel++;
            for (int j = 0; j < hang.Count; j++) doi |= VeMotDongDonGian(f, art, hang, j);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUI.indentLevel * 15f);
            if (GUILayout.Button("+ Thêm nhóm", GUILayout.Width(110f)))
            {
                Xin(() => hang.Add(new JValue(GiaTriDauTien(f, art))));
                doi = true;
            }
            EditorGUILayout.EndHorizontal();
            EditorGUI.indentLevel--;
            return doi;
        }

        // ── Bảng cặp KHOÁ → SỐ ───────────────────────────────────────────────────

        /// <summary>Bảng cặp <c>{ "Khoá": số }</c> (<c>TerrainBonus</c>, <c>CounterVsTroop</c>).
        /// Khoá gõ sai bị server bỏ qua trong im lặng, nên có <see cref="FieldSpec.Allowed"/> thì
        /// khoá phải là ô CHỌN chứ không cho gõ tự do.</summary>
        static bool VeBangCap(FieldSpec f, JObject obj, ArtCatalog art, string duong)
        {
            var bang = FieldEditModel.LayDoiTuong(obj, f);
            var co = FieldEditModel.Lay(obj, f);

            if (co != null && bang == null)
                return VeSaiHinhDang(f, obj, "một bảng { \"Khoá\": số }");

            var khoa = new List<string>();
            if (bang != null) foreach (var p in bang.Properties()) khoa.Add(p.Name);

            if (!VeDauKhoi(duong, Nhan(f), khoa.Count == 0 ? "chưa khai" : khoa.Count + " cặp")) return false;

            bool doi = false;
            EditorGUI.indentLevel++;

            var ungVien = art.UngVien(f);
            for (int i = 0; i < khoa.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                string k = khoa[i];

                if (ungVien != null && ungVien.Count > 0)
                {
                    var ds = FieldEditModel.DungDanhSachChon(f, k, ungVien);
                    EditorGUI.BeginChangeCheck();
                    int chon = EditorGUILayout.Popup(ds.ChiSo, ds.Nhan);
                    if (EditorGUI.EndChangeCheck() && chon != ds.ChiSo)
                    {
                        string moi = FieldEditModel.GiaTriTai(ds, chon);
                        var b = bang; string cu = k;
                        // Đổi tên khoá = xoá rồi thêm, nên phải để dành tới cuối frame.
                        Xin(() => DoiTenKhoa(b, cu, moi));
                        doi = true;
                    }
                }
                else
                {
                    EditorGUI.BeginChangeCheck();
                    string moi = EditorGUILayout.TextField(k);
                    if (EditorGUI.EndChangeCheck() && moi != k)
                    {
                        var b = bang; string cu = k;
                        Xin(() => DoiTenKhoa(b, cu, moi));
                        doi = true;
                    }
                }

                EditorGUI.BeginChangeCheck();
                double v = EditorGUILayout.DoubleField(SoCua(bang, k), GUILayout.Width(OSoTrongBang));
                if (EditorGUI.EndChangeCheck()) { bang[k] = new JValue(v); doi = true; }

                if (GUILayout.Button(new GUIContent("✕", "Xoá cặp này"), GUILayout.Width(NutXoa)))
                {
                    var b = bang; string cu = k;
                    Xin(() => b.Remove(cu));
                    doi = true;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUI.indentLevel * 15f);
            if (GUILayout.Button("+ Thêm cặp", GUILayout.Width(100f)))
            {
                var o = obj; var fs = f; var b = bang;
                string kMoi = KhoaChuaDung(bang, ungVien);
                Xin(() =>
                {
                    var t = b ?? new JObject();
                    t[kMoi] = new JValue(0d);
                    if (b == null) FieldEditModel.DatToken(o, fs, t);
                });
                doi = true;
            }
            if (khoa.Count > 0 && GUILayout.Button(new GUIContent("Xoá cả bảng",
                    "Bỏ hẳn khoá này khỏi file — quay về giá trị mặc định."), GUILayout.Width(110f)))
            {
                var o = obj; var fs = f;
                Xin(() => FieldEditModel.Xoa(o, fs));
                doi = true;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
            return doi;
        }

        static void DoiTenKhoa(JObject bang, string cu, string moi)
        {
            if (bang == null || string.IsNullOrEmpty(cu)) return;
            var v = bang[cu];
            bang.Remove(cu);
            if (!string.IsNullOrEmpty(moi)) bang[moi] = v ?? new JValue(0d);
        }

        static double SoCua(JObject bang, string khoa)
        {
            var v = bang == null ? null : bang[khoa] as JValue;
            if (v == null || v.Value == null) return 0d;
            if (v.Type == JTokenType.Integer || v.Type == JTokenType.Float) return (double)v;
            double d;
            return double.TryParse(v.ToString(), System.Globalization.NumberStyles.Float,
                                   System.Globalization.CultureInfo.InvariantCulture, out d) ? d : 0d;
        }

        static string KhoaChuaDung(JObject bang, IReadOnlyList<string> ungVien)
        {
            if (ungVien != null)
                for (int i = 0; i < ungVien.Count; i++)
                    if (bang == null || bang[ungVien[i]] == null) return ungVien[i];
            return "khoaMoi";
        }

        // ── Đối tượng lồng ───────────────────────────────────────────────────────

        static bool VeLong(FieldSpec f, JObject obj, ArtCatalog art, string duong, int sau)
        {
            var con = ConfigSchema.Get(f.RefTarget);
            if (con == null)
            {
                EditorGUILayout.LabelField(Nhan(f),
                    new GUIContent("(bảng mô tả không có loại \"" + f.RefTarget + "\")"));
                return false;
            }
            return f.IsList ? VeDanhSachLong(f, con, obj, art, duong, sau)
                            : VeMotDoiTuongLong(f, con, obj, art, duong, sau);
        }

        static bool VeMotDoiTuongLong(FieldSpec f, TypeSpec con, JObject obj, ArtCatalog art,
                                      string duong, int sau)
        {
            var cua = FieldEditModel.LayDoiTuong(obj, f);
            var co = FieldEditModel.Lay(obj, f);

            if (co != null && cua == null)
                return VeSaiHinhDang(f, obj, "một đối tượng {...}");

            if (cua == null)
            {
                var nhanF = Nhan(f);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(nhanF, GUILayout.Width(RongNhan(nhanF)));
                GUILayout.Label("chưa khai", KieuNhat, GUILayout.Width(70f));
                if (GUILayout.Button(new GUIContent("+ Khai " + con.Name,
                        "Tạo một " + con.Name + " rỗng ở đây rồi điền vào."), GUILayout.Width(160f)))
                {
                    var o = obj; var fs = f;
                    Xin(() => FieldEditModel.DatToken(o, fs, new JObject()));
                    DatMo(duong, true);
                    EditorGUILayout.EndHorizontal();
                    return true;
                }
                EditorGUILayout.EndHorizontal();
                return false;
            }

            bool doiNut;
            if (!VeDauKhoi(duong, Nhan(f), TomTat.Dong(con, cua), () =>
                {
                    if (!GUILayout.Button(new GUIContent("✕", "Bỏ hẳn " + con.Name + " này khỏi file"),
                                          GUILayout.Width(NutXoa))) return false;
                    var o = obj; var fs = f;
                    Xin(() => FieldEditModel.Xoa(o, fs));
                    return true;
                }, out doiNut)) return doiNut;

            EditorGUI.indentLevel++;
            bool doi = VeCaBang(con, cua, art, duong, sau + 1) || doiNut;
            EditorGUI.indentLevel--;
            return doi;
        }

        static bool VeDanhSachLong(FieldSpec f, TypeSpec con, JObject obj, ArtCatalog art,
                                   string duong, int sau)
        {
            var arr = FieldEditModel.LayMang(obj, f);
            var co = FieldEditModel.Lay(obj, f);

            if (co != null && arr == null)
                return VeSaiHinhDang(f, obj, "một danh sách [...]");

            int n = arr == null ? 0 : arr.Count;
            if (!VeDauKhoi(duong, Nhan(f), n == 0 ? "chưa khai" : n + " " + con.Name.ToLowerInvariant()))
                return false;

            bool doi = false;
            EditorGUI.indentLevel++;

            for (int i = 0; i < n; i++)
            {
                var muc = arr[i] as JObject;
                if (muc == null)
                {
                    EditorGUILayout.LabelField("[" + i + "]", "(không phải một đối tượng — sửa trong file)");
                    continue;
                }
                doi |= VeMotMucTrongDanhSach(con, art, arr, muc, i, duong, sau);
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUI.indentLevel * 15f);
            if (GUILayout.Button("+ Thêm " + con.Name.ToLowerInvariant(), GUILayout.Width(160f)))
            {
                var o = obj; var fs = f; var mang = arr;
                Xin(() =>
                {
                    var m = mang ?? new JArray();
                    m.Add(new JObject());
                    if (mang == null) FieldEditModel.DatToken(o, fs, m);
                });
                DatMo(duong, true);
                doi = true;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
            return doi;
        }

        static bool VeMotMucTrongDanhSach(TypeSpec con, ArtCatalog art, JArray arr, JObject muc,
                                          int i, string duong, int sau)
        {
            string d = duong + "[" + i + "]";
            bool doiNut;
            bool mo = VeDauKhoi(d, "[" + i + "]", TomTat.Dong(con, muc), () =>
            {
                bool r = false;
                using (new EditorGUI.DisabledScope(i == 0))
                    if (GUILayout.Button(new GUIContent("▲", "Đưa lên trước"), GUILayout.Width(NutDoiCho)))
                    { int k = i; Xin(() => DoiCho(arr, k, k - 1)); r = true; }
                using (new EditorGUI.DisabledScope(i >= arr.Count - 1))
                    if (GUILayout.Button(new GUIContent("▼", "Đưa xuống sau"), GUILayout.Width(NutDoiCho)))
                    { int k = i; Xin(() => DoiCho(arr, k, k + 1)); r = true; }
                if (GUILayout.Button(new GUIContent("✕", "Xoá mục này"), GUILayout.Width(NutXoa)))
                { int k = i; Xin(() => { if (k < arr.Count) arr.RemoveAt(k); }); r = true; }
                return r;
            }, out doiNut);

            if (!mo) return doiNut;

            EditorGUI.indentLevel++;
            bool doi = VeCaBang(con, muc, art, d, sau + 1) || doiNut;
            EditorGUI.indentLevel--;
            return doi;
        }

        static void DoiCho(JArray arr, int a, int b)
        {
            if (arr == null || a < 0 || b < 0 || a >= arr.Count || b >= arr.Count || a == b) return;
            var ta = arr[a]; var tb = arr[b];
            arr[a] = tb.DeepClone();
            arr[b] = ta.DeepClone();
        }

        // ── Khoá lạ ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Khoá có trong file mà KHÔNG có trong bảng mô tả. Nếu không kể ra thì nó vô hình: form dựng
        /// theo bảng nên không có ô nhập nào cho nó, mà game thì vứt nó đi không một lời — người
        /// config đinh ninh mình vừa khai xong một thứ chưa hề tới được trận đánh.
        /// </summary>
        static void VeKhoaLa(TypeSpec spec, JObject obj)
        {
            var la = FieldEditModel.KhoaLa(obj, spec);
            if (la.Count == 0) return;

            EditorGUILayout.Space(2f);
            EditorGUILayout.HelpBox(
                la.Count + " khoá KHÔNG phải trường của " + spec.Name + " — game vứt chúng đi trong im "
                + "lặng, nên thứ khai ở đó không hề tới được trận đánh. Thường là gõ sai tên khoá.",
                MessageType.Warning);

            foreach (var k in la)
            {
                EditorGUILayout.BeginHorizontal();
                var v = obj[k];
                string tom = v == null ? "" : MotDong(v.ToString(Newtonsoft.Json.Formatting.None));
                EditorGUILayout.LabelField(new GUIContent("\"" + k + "\"", "khoá lạ"),
                                           new GUIContent(tom, tom));
                if (GUILayout.Button(new GUIContent("Xoá khoá", "Bỏ hẳn khoá lạ này khỏi file."),
                                     GUILayout.Width(80f)))
                {
                    // Hộp thoại cũng để dành tới cuối: bật một cửa sổ modal khi các nhóm layout của
                    // IMGUI đang mở dở là cách chắc chắn nhất làm hỏng cả lần vẽ.
                    var o = obj; string khoa = k; string ten = spec.Name;
                    Xin(() => EditorUtility.DisplayDialog("Xoá khoá lạ",
                                  "Xoá khoá \"" + khoa + "\" khỏi " + ten + "?\n\n"
                                  + "Nội dung của nó mất hẳn. Việc xoá chỉ ra tới đĩa khi bạn bấm Lưu.",
                                  "Xoá", "Thôi")
                              && o.Remove(khoa));
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        // ── Mấy hàm vẽ dùng chung ────────────────────────────────────────────────

        /// <summary>Đầu một khối gập. Trả về "khối đang mở" — nơi gọi vẽ ruột khi true.</summary>
        static bool VeDauKhoi(string duong, GUIContent nhan, string tomTat)
        {
            bool bo;
            return VeDauKhoi(duong, nhan, tomTat, null, out bo);
        }

        static bool VeDauKhoi(string duong, string nhan, string tomTat, Func<bool> nutThem, out bool doi)
            => VeDauKhoi(duong, new GUIContent(nhan), tomTat, nutThem, out doi);

        /// <summary><paramref name="nutThem"/> vẽ mấy cái nút bên phải tiêu đề (xoá, đổi chỗ) và trả
        /// về true nếu vừa xin đổi gì đó.</summary>
        static bool VeDauKhoi(string duong, GUIContent nhan, string tomTat, Func<bool> nutThem, out bool doi)
        {
            EditorGUILayout.BeginHorizontal();
            bool mo = DangMo(duong);

            // Ô GẬP PHẢI TỰ ĐO LẤY CHỖ CHO CHỮ CỦA NÓ.
            //
            //  `EditorGUILayout.Foldout` không nhận bề rộng, mà cùng hàng này có `FlexibleSpace` —
            //  hệ số co giãn 10000 so với 1 của ô gập, nên phần dư bị nuốt sạch và ô gập chỉ được
            //  cấp đúng phần TỐI THIỂU: `EditorGUIUtility.fieldWidth`, 50px. Bình thường thiếu chỗ
            //  thì chữ bị cắt cụt — thấy ngay mà sửa. Nhưng `EditorStyles.foldout` vẽ TRÀN
            //  (clipping = Overflow): nhãn dài hơn 50px lặng lẽ bò ra ngoài ô của mình và ĐÈ LÊN
            //  chữ tóm tắt vẽ ngay sau đó. Đo thật: "MainTactic" 44px nên không sao, còn "TerrainBonus"
            //  88px, "CounterVsTroop" 105px thì nhoè thành một đống. Lỗi này sống lâu vì trông
            //  giống hỏng phông chữ hơn là hỏng bố cục.
            //
            //  `GUILayout.Toggle` với ĐÚNG cái style ấy vẽ y hệt (mũi tên ▶/▼, bấm cả vào chữ cũng
            //  gập) mà NHẬN được bề rộng. Đổi lại phải tự thụt lề và tự giữ chiều cao dòng, vì đó
            //  là hai việc `Foldout` vốn làm hộ.
            GUILayout.Space(EditorGUI.indentLevel * 15f);
            bool moMoi = GUILayout.Toggle(mo, nhan, EditorStyles.foldout,
                                          GUILayout.Width(EditorStyles.foldout.CalcSize(nhan).x + 2f),
                                          GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (moMoi != mo) DatMo(duong, moMoi);      // chỉ đổi trạng thái THẬT; phần vẽ theo bản chốt

            if (!string.IsNullOrEmpty(tomTat))
                GUILayout.Label(new GUIContent(tomTat, tomTat), KieuNhat, GUILayout.MinWidth(40f));

            GUILayout.FlexibleSpace();
            doi = nutThem != null && nutThem();
            EditorGUILayout.EndHorizontal();
            return mo;                                  // BẢN CHỐT, không phải moMoi
        }

        /// <summary>Trường đang khai SAI HÌNH DẠNG (khai một con số vào chỗ cần danh sách chẳng hạn).
        /// Không dựng ô nhập đè lên nó — sửa mù thì mất luôn thứ người ta gõ; chỉ nói ra và cho một
        /// nút xoá có hỏi lại.</summary>
        static bool VeSaiHinhDang(FieldSpec f, JObject obj, string canLa)
        {
            var v = FieldEditModel.Lay(obj, f);
            string tom = v == null ? "" : MotDong(v.ToString(Newtonsoft.Json.Formatting.None));

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(Nhan(f), new GUIContent("⚠ đang khai: " + tom,
                "Trường này phải là " + canLa + ". Công cụ KHÔNG dựng ô nhập đè lên, vì đè là mất "
                + "thứ bạn đã gõ. Sửa trong file, hoặc bấm Xoá rồi khai lại."));
            if (GUILayout.Button(new GUIContent("Xoá", "Bỏ hẳn khoá này để khai lại từ đầu."),
                                 GUILayout.Width(50f)))
            {
                var o = obj; var fs = f; string ten = f.Name; string dangKhai = tom;
                Xin(() => EditorUtility.DisplayDialog("Xoá trường khai sai",
                              "Xoá \"" + ten + "\"?\n\nĐang khai: " + dangKhai
                              + "\n\nViệc xoá chỉ ra tới đĩa khi bạn bấm Lưu.", "Xoá", "Thôi")
                          && FieldEditModel.Xoa(o, fs));
            }
            EditorGUILayout.EndHorizontal();
            // KHÔNG báo "đã đổi" ngay: hộp thoại còn chưa hiện, người dùng có thể bấm "Thôi".
            // Lần đổi thật (nếu có) do BatDauFrame báo ở frame sau.
            return false;
        }

        /// <summary>Nhãn + chú giải, lấy NGUYÊN từ bảng mô tả.</summary>
        static GUIContent Nhan(FieldSpec f)
            => new GUIContent(FieldEditModel.Nhan(f), FieldEditModel.ChuGiai(f));

        /// <summary>Bề rộng dành cho một nhãn đứng CẠNH thứ khác trong cùng hàng ngang: bằng cột nhãn
        /// quen thuộc, nhưng không bao giờ hẹp hơn chính chữ của nó.
        /// <para>Khác ô gập (style của nó vẽ TRÀN nên đè lên hàng xóm), <c>EditorStyles.label</c> vẽ
        /// CẮT — nhãn hẹp hơn chữ thì mất đuôi trong im lặng, kiểu "Hoàng Nguyệt Anh · huang". Tên
        /// trường dài nhất hiện nay ("LastRowMiddleVisualId") đo được 133px, vừa lọt cột 150px —
        /// tức chỗ này đang đúng NHỜ MAY, thêm một trường tên dài hơn là cụt. Đo rồi mới cấp thì
        /// không còn phụ thuộc vào may nữa.</para></summary>
        static float RongNhan(GUIContent nhan)
            => Mathf.Max(EditorGUIUtility.labelWidth, EditorStyles.label.CalcSize(nhan).x + 4f);

        static string GiaTriDauTien(FieldSpec f, ArtCatalog art)
        {
            var u = art.UngVien(f);
            return u != null && u.Count > 0 ? u[0] : "";
        }

        static string Noi(string duong, string ten)
            => string.IsNullOrEmpty(duong) ? ten : duong + "." + ten;

        static string MotDong(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length <= 110 ? s : s.Substring(0, 107) + "…";
        }

        /// <summary>Tô nền cảnh báo cho ô nhập của một trường ĐANG THIẾU (bắt buộc mà bỏ trống) hoặc
        /// đang giữ một giá trị lạ. Đặt lại màu trong <c>Dispose</c> để một lần <c>return</c> giữa
        /// chừng không làm cả cửa sổ đổi màu.</summary>
        struct ToDoNeuThieu : IDisposable
        {
            readonly Color _cu;
            readonly bool _doi;

            public ToDoNeuThieu(FieldSpec f, JObject obj) : this(f, obj, false) { }

            public ToDoNeuThieu(FieldSpec f, JObject obj, bool giaTriLa)
            {
                bool thieu = FieldEditModel.ThieuBatBuoc(obj, f);
                _doi = thieu || giaTriLa;
                _cu = GUI.backgroundColor;
                if (_doi)
                    GUI.backgroundColor = thieu ? new Color(1f, 0.55f, 0.55f)   // thiếu bắt buộc: đỏ nhạt
                                                : new Color(1f, 0.85f, 0.45f);  // giá trị lạ: vàng
            }

            public void Dispose() { if (_doi) GUI.backgroundColor = _cu; }
        }

        static GUIStyle _nhat;

        static GUIStyle KieuNhat
        {
            get
            {
                if (_nhat == null)
                {
                    _nhat = new GUIStyle(EditorStyles.miniLabel) { wordWrap = false };
                    _nhat.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
                }
                return _nhat;
            }
        }
    }
}
