using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Ctxd.Config;

namespace Ctxd.EditorTools
{
    /// <summary>
    /// Tab TƯỚNG &amp; CHIẾN PHÁP — sửa <c>roster.json</c> và các file kịch bản mà không phải gõ JSON.
    /// <para><b>Ràng buộc số một: tab này KHÔNG TỰ TÍNH và KHÔNG KHAI LẠI một chữ nào.</b> Toàn bộ
    /// form sinh ra từ bảng mô tả qua <see cref="FieldDrawer"/>; luật thêm/nhân bản/xoá/đổi thứ tự
    /// nằm ở <see cref="RosterEditModel"/> (thuần C#, có test); đọc/ghi đĩa qua
    /// <see cref="ConfigDocStore"/>. Nếu thấy mình đang gõ tên một trường vào file này thì đó là dấu
    /// hiệu logic đang lọt ra khỏi chỗ có test.</para>
    /// <para><b>Ràng buộc số hai: ba chốt chặn chống mất dữ liệu, y như tab Đội hình.</b>
    /// (a) gói việc đang làm dở vào phiên để sống qua lần Unity biên dịch lại;
    /// (b) nhớ DẤU FILE lúc nạp, phục hồi mà file đã đổi từ bên ngoài thì kêu to và cho chọn;
    /// (c) hỏi trước khi rời bản sửa dở. <c>roster.json</c> còn nhiều dữ liệu hơn
    /// <c>formations.json</c>, nên bỏ sót một chốt ở đây đắt hơn hẳn.</para>
    /// </summary>
    sealed class TabGeneral : IWorkbenchTab
    {
        const float CotTrai = 320f;
        const float CaoDanhSach = 260f;

        // ── Trạng thái ───────────────────────────────────────────────────────────
        string _dir;                       // thư mục dữ liệu (lấy từ cửa sổ, KHÔNG tự dò)
        bool _daThuNap;                    // nạp hỏng thì đừng thử lại mỗi frame
        string _file = RosterEditModel.FileRoster;
        readonly List<string> _cacFile = new List<string>();

        RosterEditModel _mh;
        ArtCatalog _kho = ArtCatalog.Rong;
        string _loiNap = "", _loiLuu = "";

        /// <summary>"Dấu" của file đang mở ở lần ta ĐỌC (hoặc GHI) gần nhất — xem
        /// <see cref="ConfigDocStore.DauFile"/>. Là thứ duy nhất cho biết có ai sửa file từ bên
        /// ngoài trong lúc Unity biên dịch lại hay không.</summary>
        string _dauFileLucNap = "";

        /// <summary>Ảnh chụp phiên KHÔNG áp được vì file đã bị sửa từ bên ngoài — đang chờ người dùng
        /// chọn một trong hai đường. Khác null nghĩa là khung xung đột đang hiện.</summary>
        RosterEditSession _phienXungDot;

        string _phienCho;
        string _canhBaoPhien;

        string _loc = "";

        /// <summary>Ô lọc ĐANG DÙNG ĐỂ VẼ, chốt lại ở sự kiện Layout.
        /// <para>Không được vẽ thẳng theo <see cref="_loc"/>: ô nhập trả về giá trị MỚI ngay trong sự
        /// kiện phím gõ, sau khi IMGUI đã đo xong bố cục ở sự kiện Layout — gõ một chữ là số dòng
        /// trong danh sách đổi ngay giữa frame, đúng công thức của lỗi "Getting control N's position
        /// in a group with only N controls" vừa gặp ở vòng trước. Bù lại danh sách lọc hiện ra chậm
        /// đúng một frame, tức là mắt người không thấy.</para></summary>
        string _locVe = "";

        int _mangThem;
        Vector2 _cuonDS, _cuonForm;

        ConfigIssue _choXem;

        /// <summary>Canh chừng file đang mở bị sửa từ bên ngoài cửa sổ.</summary>
        readonly TheoDoiFile _theoDoi = new TheoDoiFile();

        /// <summary>Lời báo "file vừa bị sửa từ bên ngoài mà bạn đang có việc dở" — hiện tới khi tự tắt.</summary>
        string _canhBaoNgoai;

        /// <summary>Việc người dùng vừa bấm, XỬ LÝ Ở CUỐI <see cref="Draw"/>: hộp thoại "còn thay đổi
        /// chưa lưu" là modal, mà bật nó lên giữa chừng thì các nhóm layout của IMGUI đang mở dở —
        /// và mấy việc này còn đổi số phần tử của danh sách đang vẽ.</summary>
        enum Lenh { Khong, Them, NhanBan, Xoa, LenTren, XuongDuoi, DoiFile, NapLai, GiuBanDia, DungBanSuaDo }

        Lenh _xinLenh;
        string _xinFile;
        int _xinChon = -1;

        // ── Giao kèo với cửa sổ ──────────────────────────────────────────────────

        public string Title => "Tướng & Chiến pháp";

        public string MoTa => "Sửa chỉ số tướng và SOẠN CHIẾN PHÁP bằng form: mỗi bước là "
                            + "chọn ai → điều kiện → làm gì. Ghi vào roster.json hoặc một file màn chơi.";

        public bool Dirty => _mh != null && _mh.Dirty;

        /// <summary>File tướng ĐANG mở — tab này chuyển được giữa roster.json và các file kịch bản,
        /// nên danh sách đổi theo lựa chọn hiện tại.</summary>
        public string[] FileSeGhi => new[] { _file };

        /// <summary>Tab này CHƯA có ngăn xếp hoàn tác — nói thẳng ra kèm đường lùi thật sự dùng được.
        /// <para>Sửa một trường ở đây là ghi thẳng vào cây JSON qua <see cref="FieldDrawer"/>, không
        /// đi qua một chỗ hẹp nào để mà chụp ảnh trước-sau. Dựng ngăn xếp cho nó là việc riêng chứ
        /// không phải một dòng, nên thà nói thật còn hơn nuốt phím Ctrl+Z trong im lặng.</para></summary>
        public string HoanTac()
            => "Tab này chưa có hoàn tác. Muốn bỏ hết thay đổi chưa lưu thì bấm \"Nạp lại từ đĩa\".";

        public bool Save(out string error)
        {
            if (_mh == null)
            {
                error = "chưa mở được file tướng nào nên không có gì để lưu.";
                return false;
            }

            // Tab này hiện CÙNG một câu cảnh báo với mọi tab khác, và câu đó HỨA rằng bấm Lưu sẽ bị
            // từ chối. Không có đoạn dưới đây thì lời hứa ấy là nói dối: người dùng đọc cảnh báo, tin
            // là mình được bảo vệ, bấm Lưu — và ghi đè êm ru lên việc tab FX vừa lưu vào cùng file.
            if (ConfigDocStore.FileDaDoiTuLucNap(_dir, _file, _dauFileLucNap))
            {
                error = $"KHÔNG ghi '{_file}': từ lúc tab này đọc nó tới giờ, file trên đĩa đã bị SỬA TỪ "
                      + "BÊN NGOÀI (tab FX cũng sửa file này, hoặc server ghi đè, hoặc git checkout). "
                      + "Ghi đè bây giờ là xoá việc của bên kia trong im lặng. Bấm \"Nạp lại từ đĩa\" "
                      + "rồi sửa lại.";
                return false;
            }

            if (!ConfigDocStore.WriteJObject(_dir, _file, _mh.Doc, out error)) return false;

            _mh.MarkSaved();
            // File vừa đổi — do CHÍNH TA. Không cập nhật dấu thì lần biên dịch lại kế tiếp sẽ tưởng
            // người khác vừa sửa file và hỏi một câu xung đột hoàn toàn vô cớ.
            _dauFileLucNap = ConfigDocStore.DauFile(_dir, _file);
            // Id vừa đổi/thêm thì mọi ô "trỏ tới" phải chào danh sách mới ngay.
            _kho = ArtCatalog.Doc(_dir, CtxdWorkbench.KhoNgoaiHinh());
            _loiLuu = "";
            return true;
        }

        /// <summary>Khay soát lỗi trỏ tới một chỗ trong file tướng: mở đúng tướng.
        /// <para>Chuyển TƯỚNG không mất gì (mọi sửa đổi vẫn nằm trong tài liệu), nên ở đây nhảy
        /// thẳng. Chuyển FILE thì mới mất, nên chỉ ghi lại lời nhắn và để người dùng tự bấm.</para>
        /// <para>Việc nhảy để dành tới lần VẼ kế tiếp: người dùng bấm dòng lỗi lúc đang đứng ở tab
        /// khác, mà tab này chỉ đọc file ở lần vẽ đầu tiên của nó — làm ngay tại đây thì chưa có
        /// tướng nào để mà chọn.</para></summary>
        public void Reveal(ConfigIssue issue)
        {
            _choXem = issue;
            _choXemChuaXu = issue != null;
        }

        /// <summary>Còn một lời nhắn của khay soát lỗi chưa kịp đem ra chọn tướng.</summary>
        bool _choXemChuaXu;

        void ThuChiChoXem()
        {
            if (!_choXemChuaXu) return;
            _choXemChuaXu = false;
            if (_choXem == null || _mh == null) return;
            if (!string.Equals(_choXem.File, _file, StringComparison.OrdinalIgnoreCase)) return;

            int i = _mh.ChiSoTheoDuong(_choXem.Path);
            if (i >= 0) _mh.Selected = i;
        }

        // ── (a) Sống qua lần Unity nạp lại miền ứng dụng ─────────────────────────

        public string LuuPhien() => RosterEditSession.Pack(_mh, _loc, _dauFileLucNap);

        public void KhoiPhucPhien(string phien) => _phienCho = phien;

        /// <summary>Áp ảnh chụp phiên trước lên tài liệu VỪA NẠP LẠI — gọi ngay sau khi đọc file.
        /// <para>(b) Trước khi áp, so DẤU FILE: file đã đổi từ bên ngoài thì KHÔNG đè, mà giữ bản
        /// trên đĩa và để người dùng chọn. Đè bản sửa dở lên việc của người khác trong im lặng là
        /// đúng thứ chốt chặn này sinh ra để chặn.</para></summary>
        void ApPhienDaCat()
        {
            var p = RosterEditSession.Unpack(_phienCho);
            _phienCho = null;
            if (p == null) return;

            // Ảnh chụp của MỘT FILE KHÁC: mở lại đúng file đó rồi mới áp, không thì bản sửa dở của
            // roster.json bị đắp lên một file kịch bản — và dấu file đem so cũng là dấu của nhầm file.
            if (!string.Equals(p.File, _file, StringComparison.OrdinalIgnoreCase))
                MoFile(p.File);

            if (p.FileDaDoiTuBenNgoai(_dauFileLucNap))
            {
                _phienXungDot = p;
                return;
            }
            ApPhien(p, false);
        }

        /// <summary><paramref name="deLenBanDia"/> = người dùng CHỦ ĐỘNG chọn đè lên bản trên đĩa
        /// (chỉ khung xung đột mới truyền true) — câu cảnh báo phải nói khác hẳn, vì đó là lúc thao
        /// tác Lưu tiếp theo sẽ xoá việc của người khác.</summary>
        void ApPhien(RosterEditSession p, bool deLenBanDia)
        {
            var m = p.DungLaiMoHinh();
            if (m == null)
            {
                _canhBaoPhien = "Unity vừa biên dịch lại script. Bản sửa dở ĐÃ được giữ lại nhưng "
                              + "không dựng lại nổi (nội dung trong khe phiên đã hỏng) — thứ đang hiện "
                              + "là bản TRÊN ĐĨA. Kiểm lại file trước khi bấm Lưu.";
                return;
            }

            _mh = m;
            _loc = _locVe = p.Loc ?? "";
            FieldDrawer.QuenViecChoLam();      // tài liệu vừa bị thay hẳn
            _canhBaoPhien = deLenBanDia
                ? $"Bạn đã chọn DÙNG LẠI bản sửa dở của \"{_file}\". Bản trên đĩa đang KHÁC — lần bấm "
                + "Lưu tới sẽ ĐÈ LÊN nó (bản cũ vẫn còn ở file .bak cạnh đó). Muốn quay lại bản trên "
                + "đĩa thì bấm \"Nạp lại từ đĩa\" trước khi Lưu."
                : $"Unity vừa biên dịch lại script. Bản sửa dở của \"{_file}\" ({_mh.Tuong.Count} tướng) "
                + "đã được khôi phục và vẫn đang ở trạng thái CHƯA LƯU — bấm Lưu mới ra tới đĩa.";
        }

        // ── Vẽ ───────────────────────────────────────────────────────────────────

        public void Draw(CtxdWorkbench w)
        {
            // Phải gọi TRƯỚC mọi ô nhập: nó chạy nốt những việc đổi cấu trúc đã xin ở frame trước và
            // chốt trạng thái gập/mở cho cả frame này.
            if (FieldDrawer.BatDauFrame() && _mh != null) _mh.DanhDauSua();

            NapNeuCan(w.DataDir);
            ThuChiChoXem();

            // Vẽ TRƯỚC MỌI THỨ, kể cả trước lời báo lỗi nạp: đây là câu duy nhất cho người dùng biết
            // họ vừa đi qua một lần biên dịch lại và đang cầm cái gì trong tay.
            if (!string.IsNullOrEmpty(_canhBaoPhien))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(_canhBaoPhien, MessageType.Warning);
                if (GUILayout.Button("Đã hiểu", GUILayout.Width(90f))) _canhBaoPhien = null;
            }

            if (!string.IsNullOrEmpty(_canhBaoNgoai))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(_canhBaoNgoai, MessageType.Warning);
                if (GUILayout.Button("Đã hiểu", GUILayout.Width(90f))) _canhBaoNgoai = null;
            }

            VeKhungXungDot();
            VeThanhFile();

            if (_mh == null)
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(
                    string.IsNullOrEmpty(_loiNap) ? "chưa mở được file tướng nào." : _loiNap,
                    MessageType.Error);
                // Cố ý KHÔNG mở ra một tài liệu rỗng cho bấm Lưu: một lần Lưu như thế là xoá trắng
                // toàn bộ tướng của dự án.
                if (GUILayout.Button("Thử nạp lại", GUILayout.Width(120f))) _daThuNap = false;
                return;
            }

            EditorGUILayout.BeginHorizontal();
            VeCotDanhSach();
            VeCotForm();
            EditorGUILayout.EndHorizontal();

            VeThanhDuoi();

            if (!string.IsNullOrEmpty(_loiLuu))
                EditorGUILayout.HelpBox(_loiLuu, MessageType.Error);

            // Xử lý ở CUỐI, khi mọi nhóm layout đã đóng.
            if (_xinChon >= 0)
            {
                if (_xinChon < _mh.Tuong.Count) _mh.Selected = _xinChon;
                _xinChon = -1;
            }
            if (_xinLenh != Lenh.Khong)
            {
                var lenh = _xinLenh;
                _xinLenh = Lenh.Khong;      // xoá lệnh TRƯỚC khi làm: hộp thoại hỏng cũng không kẹt lại
                LamLenh(lenh);
            }
        }

        // ── Thanh chọn file nguồn ────────────────────────────────────────────────

        void VeThanhFile()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label(new GUIContent("File nguồn",
                "roster.json là sổ tướng dùng chung; mỗi file kịch bản có danh sách tướng RIÊNG của "
                + "màn đó (sửa roster KHÔNG đổi được quân trong màn, và ngược lại)."),
                GUILayout.Width(70f));

            // Danh sách KHÔNG BAO GIỜ rỗng: chưa dò ra file nào thì vẫn chào chính file đang mở, để
            // ô chọn không thành một hộp trống không nói lên điều gì.
            var ten = _cacFile.Count > 0 ? _cacFile.ToArray() : new[] { _file };
            int i = Array.IndexOf(ten, _file);
            EditorGUI.BeginChangeCheck();
            int moi = EditorGUILayout.Popup(Mathf.Max(i, 0), ten, GUILayout.Width(240f));
            if (EditorGUI.EndChangeCheck() && moi != i && moi >= 0 && moi < ten.Length)
            {
                _xinFile = ten[moi];
                _xinLenh = Lenh.DoiFile;    // (c) đổi file là chỗ THẬT SỰ mất bản sửa dở → hỏi
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button(new GUIContent("Nạp lại từ đĩa",
                    "Vứt bản đang sửa và đọc lại file. Sẽ hỏi nếu còn thay đổi chưa lưu."),
                    GUILayout.Width(120f)))
                _xinLenh = Lenh.NapLai;
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>
        /// (b) Khung XUNG ĐỘT: bản sửa dở giữ được qua lần biên dịch lại, nhưng file trên đĩa đã bị
        /// đổi từ bên ngoài trong lúc đó. Hiện RÕ hai đường và để người dùng chọn — công cụ không
        /// được tự quyết hộ, vì cả hai đường đều xoá việc của một bên.
        /// <para>Đang hiện khung này thì thứ trên màn hình là BẢN TRÊN ĐĨA (đường an toàn), còn bản
        /// sửa dở nằm chờ trong <see cref="_phienXungDot"/> chứ không bị vứt.</para></summary>
        void VeKhungXungDot()
        {
            if (_phienXungDot == null) return;

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(
                $"XUNG ĐỘT: trong lúc Unity biên dịch lại, file {_file} trên đĩa đã bị SỬA TỪ BÊN NGOÀI "
                + "(server ghi đè, git checkout, hay ai đó mở cùng dự án).\n\n"
                + $"• Bản TRÊN ĐĨA: {(_mh == null ? 0 : _mh.Tuong.Count)} tướng — đang hiện trên màn hình.\n"
                + "• Bản SỬA DỞ của bạn: đã giữ lại, CHƯA mất.\n\n"
                + "Công cụ KHÔNG tự chọn hộ: đường nào cũng bỏ đi việc của một bên.",
                MessageType.Warning);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Giữ bản trên đĩa",
                    "Bỏ bản sửa dở, dùng thứ đang có trên đĩa."), GUILayout.Width(150f)))
                _xinLenh = Lenh.GiuBanDia;
            if (GUILayout.Button(new GUIContent("Dùng lại bản sửa dở của tôi",
                    "Khôi phục tài liệu bạn đang sửa. Lần bấm Lưu tới sẽ ĐÈ lên bản trên đĩa."),
                    GUILayout.Width(220f)))
                _xinLenh = Lenh.DungBanSuaDo;
            EditorGUILayout.EndHorizontal();
        }

        // ── Cột trái: danh sách tướng ────────────────────────────────────────────

        void VeCotDanhSach()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(CotTrai));

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Lọc", GUILayout.Width(24f));
            _loc = EditorGUILayout.TextField(_loc ?? "");
            EditorGUILayout.EndHorizontal();

            // Chốt ô lọc ở sự kiện Layout rồi bám theo — xem ghi chú ở `_locVe`.
            if (Event.current.type == EventType.Layout) _locVe = _loc;
            var hien = _mh.Loc(_locVe);
            GUILayout.Label($"{hien.Count}/{_mh.Tuong.Count} tướng", EditorStyles.miniLabel);

            _cuonDS = EditorGUILayout.BeginScrollView(_cuonDS, GUILayout.Height(CaoDanhSach));
            string mangTruoc = null;
            for (int k = 0; k < hien.Count; k++)
            {
                int i = hien[k];
                var muc = _mh.Tuong[i];

                // Đầu mỗi mảng một cái nhãn: ở file kịch bản, đứng nhầm phe là sửa quân địch thành
                // quân mình mà không hay.
                if (!string.Equals(mangTruoc, muc.Mang, StringComparison.Ordinal))
                {
                    mangTruoc = muc.Mang;
                    GUILayout.Label(muc.Mang, EditorStyles.boldLabel);
                }

                bool dangMo = i == _mh.Selected;
                if (GUILayout.Toggle(dangMo, muc.Nhan, EditorStyles.miniButton) && !dangMo)
                    _xinChon = i;
            }
            EditorGUILayout.EndScrollView();

            VeNutDanhSach();

            if (_choXem != null)
                EditorGUILayout.HelpBox(
                    "Khay soát lỗi trỏ tới:\n" + _choXem.File + " : " + _choXem.Path + "\n" + _choXem.Message
                    + (string.Equals(_choXem.File, _file, StringComparison.OrdinalIgnoreCase)
                       ? "" : "\n\n(lỗi nằm ở FILE KHÁC — chọn nó ở ô \"File nguồn\" phía trên)"),
                    MessageType.Info);

            EditorGUILayout.EndVertical();
        }

        void VeNutDanhSach()
        {
            EditorGUILayout.BeginHorizontal();

            // File kịch bản có nhiều mảng tướng (công / thủ / dự bị) nên phải nói rõ thêm vào đâu.
            if (_mh.CacMang.Count > 1)
            {
                var ten = new string[_mh.CacMang.Count];
                for (int i = 0; i < ten.Length; i++) ten[i] = _mh.CacMang[i];
                _mangThem = Mathf.Clamp(_mangThem, 0, ten.Length - 1);
                _mangThem = EditorGUILayout.Popup(_mangThem, ten, GUILayout.Width(120f));
            }

            if (GUILayout.Button(new GUIContent("+ Thêm",
                    "Thêm một tướng mới (chỉ đặt sẵn Id chưa ai dùng — mọi trường khác để trống nghĩa "
                    + "là dùng mặc định của bảng mô tả).")))
                _xinLenh = Lenh.Them;

            using (new EditorGUI.DisabledScope(_mh.DangMo == null))
            {
                if (GUILayout.Button(new GUIContent("Nhân bản",
                        "Chép TOÀN BỘ tướng đang mở sang một bản mới (Id mới, nằm ngay dưới bản gốc).")))
                    _xinLenh = Lenh.NhanBan;

                if (GUILayout.Button(new GUIContent("Xoá",
                        "Xoá tướng đang mở khỏi file. Sẽ hỏi lại.")))
                    _xinLenh = Lenh.Xoa;
            }
            EditorGUILayout.EndHorizontal();

            using (new EditorGUI.DisabledScope(_mh.DangMo == null))
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent("Thứ tự ra trận",
                    "Ở file kịch bản, thứ tự trong mảng CHÍNH LÀ thứ tự tướng xáp trận."),
                    EditorStyles.miniLabel);
                if (GUILayout.Button(new GUIContent("▲", "Đưa lên trước"), GUILayout.Width(30f)))
                    _xinLenh = Lenh.LenTren;
                if (GUILayout.Button(new GUIContent("▼", "Đưa xuống sau"), GUILayout.Width(30f)))
                    _xinLenh = Lenh.XuongDuoi;
                EditorGUILayout.EndHorizontal();
            }
        }

        // ── Cột phải: form sinh từ bảng mô tả ────────────────────────────────────

        void VeCotForm()
        {
            EditorGUILayout.BeginVertical();

            var muc = _mh.DangMo;
            if (muc == null)
            {
                EditorGUILayout.HelpBox("Chưa chọn tướng nào — bấm một dòng ở danh sách bên trái, "
                                      + "hoặc bấm \"+ Thêm\".", MessageType.None);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.LabelField(muc.Duong + "  —  " + muc.Nhan, EditorStyles.boldLabel);

            _cuonForm = EditorGUILayout.BeginScrollView(_cuonForm);
            FieldDrawer.DatToSang(DuongToSang());
            // Khoá gập/mở dùng chung cho MỌI tướng ("tuong.MainTactic" chứ không "guanyu.MainTactic"): mở
            // MainTactic ra rồi lướt qua từng tướng thì nó phải ở nguyên đó, không đóng sập mỗi lần bấm.
            bool doi = FieldDrawer.VeCaBang(ConfigSchema.Get("general"), muc.Obj, _kho, "tuong", 0);
            EditorGUILayout.EndScrollView();

            if (doi) _mh.DanhDauSua();

            EditorGUILayout.EndVertical();
        }

        /// <summary>Đường dẫn của chỗ sai để bộ vẽ ô nhập tô khung vàng đúng một ô — "" = không tô.
        /// <para>Chỉ tô khi lời nhắn đang trỏ vào ĐÚNG file VÀ ĐÚNG tướng đang mở. Người dùng bấm
        /// sang tướng khác là tắt ngay: một khung vàng đứng nguyên chỗ cũ trên một tướng chẳng có
        /// lỗi gì sẽ khiến họ "sửa" một thứ vốn không sai.</para></summary>
        string DuongToSang()
        {
            if (_choXem == null || _mh == null) return "";
            if (!string.Equals(_choXem.File, _file, StringComparison.OrdinalIgnoreCase)) return "";
            int i = _mh.ChiSoTheoDuong(_choXem.Path);
            return i >= 0 && i == _mh.Selected ? _choXem.Path : "";
        }

        // ── Thanh dưới ───────────────────────────────────────────────────────────

        void VeThanhDuoi()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

            using (new EditorGUI.DisabledScope(!Dirty))
                if (GUILayout.Button("Lưu", GUILayout.Width(60f)))
                {
                    string loi;
                    _loiLuu = Save(out loi) ? "" : loi;
                }

            GUILayout.Space(8f);
            GUILayout.Label(new GUIContent(
                "Lần Lưu sẽ XẾP LẠI ĐỊNH DẠNG cả file (nội dung không đổi; bản cũ giữ ở ." + "bak).",
                "Công cụ dựng lại file từ cây JSON nên nó xếp theo lối chung: khối ngắn gộp một dòng, "
                + "khối dài xuống dòng. Không thư viện JSON nào giữ được nguyên từng dòng bạn đã gõ. "
                + "Nội dung thì không suy suyển, và bản trước khi ghi luôn còn ở file .bak cạnh đó."),
                EditorStyles.miniLabel);

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        // ── Việc người dùng vừa bấm ──────────────────────────────────────────────

        void LamLenh(Lenh lenh)
        {
            string loi;
            switch (lenh)
            {
                case Lenh.Them:
                {
                    string mang = _mh.CacMang.Count == 0 ? null
                                : _mh.CacMang[Mathf.Clamp(_mangThem, 0, _mh.CacMang.Count - 1)];
                    int i = _mh.ThemMoi(mang, "tuongmoi", out loi);
                    if (i < 0) _loiLuu = loi; else { _mh.Selected = i; _loiLuu = ""; }
                    return;
                }

                case Lenh.NhanBan:
                {
                    int i = _mh.NhanBan(_mh.Selected, out loi);
                    if (i < 0) _loiLuu = loi; else { _mh.Selected = i; _loiLuu = ""; }
                    return;
                }

                case Lenh.Xoa: XoaTuong(); return;

                case Lenh.LenTren:
                    if (!_mh.DoiCho(_mh.Selected, -1, out loi)) _loiLuu = loi;
                    return;

                case Lenh.XuongDuoi:
                    if (!_mh.DoiCho(_mh.Selected, +1, out loi)) _loiLuu = loi;
                    return;

                case Lenh.DoiFile:
                    // (c) Đổi file là chỗ THẬT SỰ mất bản sửa dở — tài liệu cũ bị vứt khỏi RAM.
                    if (DuocPhepRoiTaiLieu()) MoFile(_xinFile);
                    _xinFile = null;
                    return;

                case Lenh.NapLai:
                    if (DuocPhepRoiTaiLieu()) MoFile(_file);
                    return;

                case Lenh.GiuBanDia:
                    _phienXungDot = null;
                    _canhBaoPhien = "Đã bỏ bản sửa dở và giữ nguyên bản trên đĩa.";
                    return;

                case Lenh.DungBanSuaDo:
                {
                    var p = _phienXungDot;
                    _phienXungDot = null;
                    if (p != null) ApPhien(p, true);
                    return;
                }
            }
        }

        void XoaTuong()
        {
            var muc = _mh.DangMo;
            if (muc == null) return;

            // HỎI kể cả khi tướng chẳng ai dùng: tab này KHÔNG có hoàn tác, nên một cú bấm nhầm là
            // mất cả một tướng đã cân chỉnh — mà cân chỉnh chỉ số là việc tốn hàng giờ.
            string cauHoi = $"Xoá tướng \"{muc.Nhan}\" khỏi {_file} ({muc.Mang})?\n\n";
            if (string.Equals(_file, RosterEditModel.FileRoster, StringComparison.OrdinalIgnoreCase))
                cauHoi += "Đây là SỔ TƯỚNG DÙNG CHUNG: màn chơi nào gọi tướng bằng Id này, và ô chọn "
                        + "tướng của người chơi, sẽ không còn tìm thấy nó nữa.\n\n";
            cauHoi += "Tab này KHÔNG có hoàn tác. Việc xoá chỉ ra tới đĩa khi bạn bấm Lưu, và bản "
                    + "trước khi ghi vẫn còn ở file .bak.";

            if (!EditorUtility.DisplayDialog("Xoá tướng", cauHoi, "Xoá", "Thôi")) return;

            string loi;
            if (!_mh.Xoa(_mh.Selected, out loi)) _loiLuu = loi;
        }

        /// <summary>(c) Hỏi trước khi vứt bản sửa dở. Đây là chỗ DUY NHẤT trong tab mà dữ liệu chưa
        /// lưu thật sự biến mất — chuyển tướng thì không, vì mọi sửa đổi vẫn nằm trong tài liệu.</summary>
        bool DuocPhepRoiTaiLieu()
        {
            if (!Dirty) return true;
            int chon = EditorUtility.DisplayDialogComplex(
                "Còn thay đổi chưa lưu",
                $"\"{_file}\" còn thay đổi chưa ghi ra đĩa. Rời khỏi nó là mất hẳn.",
                "Lưu rồi chuyển", "Ở lại", "Bỏ thay đổi");

            if (chon == 1) return false;
            if (chon != 0) return true;                 // 2 = bỏ thay đổi

            string loi;
            if (Save(out loi)) return true;
            _loiLuu = loi;                              // lưu hỏng thì Ở LẠI, không được nuốt mất thay đổi
            return false;
        }

        // ── Nạp ──────────────────────────────────────────────────────────────────

        /// <summary>Đọc file nếu chưa đọc, hoặc nếu file trên đĩa vừa bị người khác sửa.
        /// <para>Đọc MỘT LẦN rồi thôi là chưa đủ: tab FX sửa đúng những file này, và lệnh dòng lệnh
        /// hay <c>git checkout</c> cũng đụng vào chúng. Đang có sửa đổi chưa lưu thì KHÔNG tự nạp lại
        /// — chỉ kêu lên, vì nạp lại là xoá việc của người dùng để đổi lấy việc của người khác.</para></summary>
        void NapNeuCan(string dir)
        {
            if (_daThuNap && string.Equals(_dir, dir, StringComparison.Ordinal))
            {
                if (_theoDoi.DaDoi(_dir, _file, _dauFileLucNap) == null) return;
                if (Dirty)
                {
                    _canhBaoNgoai = TheoDoiFile.CauCanhBao(_file);
                    return;
                }
            }
            _dir = dir;
            _daThuNap = true;                    // nạp hỏng thì ĐỪNG thử lại mỗi frame
            _canhBaoNgoai = null;
            _phienXungDot = null;

            _kho = ArtCatalog.Doc(dir, CtxdWorkbench.KhoNgoaiHinh());
            DoDanhSachFile();
            if (!_cacFile.Contains(_file) && _cacFile.Count > 0) _file = _cacFile[0];

            MoFile(_file);
            ApPhienDaCat();          // đè lên file mặc định ở trên nếu có việc đang làm dở
        }

        void MoFile(string file)
        {
            if (string.IsNullOrEmpty(file)) return;
            _file = file;
            _loiLuu = "";
            _loc = _locVe = "";
            _mangThem = 0;
            // Vứt tài liệu cũ thì vứt luôn việc còn treo trên nó — xem FieldDrawer.QuenViecChoLam.
            FieldDrawer.QuenViecChoLam();

            string json = ConfigDocStore.Read(_dir, file);
            _mh = json == null ? null : RosterEditModel.Open(file, json, out _loiNap);
            if (json == null) _loiNap = $"không đọc được '{file}' trong '{_dir}'.";
            // Chụp dấu NGAY SAU khi đọc, để lần khôi phục sau còn biết file có bị ai đụng vào không.
            _dauFileLucNap = ConfigDocStore.DauFile(_dir, file);
            _theoDoi.DatLai();
            if (_mh != null && _mh.Tuong.Count > 0) _mh.Selected = 0;
        }

        /// <summary>Những file CÓ chứa tướng. Phần dò nằm ở <see cref="RosterEditModel.FileCoTuong"/>
        /// (thuần C#, có test) và tab FX hỏi đúng hàm ấy — hai bản dò lệch nhau thì một tab sửa được
        /// cái tab kia không thấy.</summary>
        void DoDanhSachFile()
        {
            _cacFile.Clear();

            List<string> hong;
            _cacFile.AddRange(RosterEditModel.FileCoTuong(ConfigDocStore.DocMoiFileJson(_dir, out hong)));
        }
    }
}
